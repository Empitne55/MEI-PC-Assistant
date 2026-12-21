using System.Diagnostics;
using System.Text;
using MeiPcAssistant.Core.Catalog;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Catalog;

/// <summary>
/// Установка программ через WinGet по строго сформированной команде.
/// Ничего не скачивает самостоятельно и не устанавливает без явного вызова пользователя.
/// </summary>
public sealed class SoftwareInstallService : ISoftwareInstallService
{
    private static readonly TimeSpan VersionTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan InstallTimeout = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan VerifyTimeout = TimeSpan.FromSeconds(30);

    private readonly ILogger _logger;

    public SoftwareInstallService(ILogger logger)
    {
        _logger = logger;
    }

    public async Task<WingetAvailability> CheckWingetAsync(CancellationToken ct = default)
    {
        var executable = ResolveWingetPath();
        try
        {
            var result = await RunAsync(executable, new[] { "--version" }, VersionTimeout, ct)
                .ConfigureAwait(false);
            if (result.TimedOut)
                return new WingetAvailability { Error = "timeout" };
            var version = FirstNonEmptyLine(result.StdOut);
            if (result.ExitCode == 0 && version.Length > 0)
                return new WingetAvailability { Available = true, Version = version };
            return new WingetAvailability
            {
                Error = FirstNonEmptyLine(result.StdErr) is { Length: > 0 } err
                    ? err
                    : FirstNonEmptyLine(result.StdOut) is { Length: > 0 } output
                        ? output
                        : $"exit code {result.ExitCode}"
            };
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.Warning(ex, "WinGet is unavailable.");
            return new WingetAvailability { Error = ex.Message };
        }
    }

    public async Task<PackageInstallResult> InstallAsync(
        SoftwareCatalogItem item,
        CancellationToken ct = default)
    {
        if (item.InstallMethod != SoftwareInstallMethod.Winget ||
            !WingetArguments.IsValidPackageId(item.PackageId))
        {
            return new PackageInstallResult
            {
                Error = "This program cannot be installed via WinGet; use the official website."
            };
        }

        var executable = ResolveWingetPath();
        IReadOnlyList<string> args;
        try
        {
            args = WingetArguments.BuildInstall(item.PackageId);
        }
        catch (ArgumentException ex)
        {
            return new PackageInstallResult { Error = ex.Message };
        }

        try
        {
            var result = await RunAsync(executable, args, InstallTimeout, ct).ConfigureAwait(false);
            if (result.TimedOut)
            {
                return new PackageInstallResult
                {
                    Error = "timeout",
                    Output = Trim(result.StdOut)
                };
            }
            if (result.ExitCode != 0)
            {
                return new PackageInstallResult
                {
                    ExitCode = result.ExitCode,
                    Output = Trim(result.StdOut),
                    Error = FirstNonEmptyLine(result.StdErr) is { Length: > 0 } err
                        ? err
                        : $"exit code {result.ExitCode}"
                };
            }

            var verified = await VerifyInstalledAsync(executable, item.PackageId, ct)
                .ConfigureAwait(false);
            return new PackageInstallResult
            {
                Succeeded = verified,
                Verified = verified,
                ExitCode = 0,
                Output = Trim(result.StdOut),
                Error = verified ? "" : "Installed, but verification via WinGet list failed."
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.Warning(ex, "WinGet install failed to start for {PackageId}.", item.PackageId);
            return new PackageInstallResult { Error = ex.Message };
        }
    }

    private async Task<bool> VerifyInstalledAsync(
        string executable,
        string packageId,
        CancellationToken ct)
    {
        try
        {
            var listArgs = WingetArguments.BuildList(packageId);
            var result = await RunAsync(executable, listArgs, VerifyTimeout, ct).ConfigureAwait(false);
            if (result.TimedOut || result.ExitCode != 0)
                return false;
            return result.StdOut.Contains(packageId, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _logger.Warning(ex, "WinGet list verification failed for {PackageId}.", packageId);
            return false;
        }
    }

    private static string ResolveWingetPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidate = Path.Combine(localAppData, "Microsoft", "WindowsApps", "winget.exe");
        return File.Exists(candidate) ? candidate : "winget.exe";
    }

    private static async Task<ProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in arguments)
            startInfo.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
            return new ProcessResult(-1, "", "Process was not started", false);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);
        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();
        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            timedOut = !ct.IsCancellationRequested;
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Process already exited.
            }
            if (ct.IsCancellationRequested)
                throw;
        }

        var stdOut = await stdOutTask.ConfigureAwait(false);
        var stdErr = await stdErrTask.ConfigureAwait(false);
        return new ProcessResult(timedOut ? -1 : process.ExitCode, stdOut, stdErr, timedOut);
    }

    private static string FirstNonEmptyLine(string value)
    {
        foreach (var line in value.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length > 0)
                return trimmed;
        }
        return "";
    }

    private static string Trim(string value)
    {
        var text = value.Trim();
        return text.Length > 4000 ? text[..4000] : text;
    }

    private readonly record struct ProcessResult(
        int ExitCode,
        string StdOut,
        string StdErr,
        bool TimedOut);
}
