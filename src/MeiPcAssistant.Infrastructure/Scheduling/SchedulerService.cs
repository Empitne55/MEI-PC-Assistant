using System.Diagnostics;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Scheduling;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Scheduling;

/// <summary>Управляет задачей Windows Task Scheduler для фоновой проверки.</summary>
public sealed class SchedulerService : ISchedulerService
{
    private readonly ILogger _logger;

    public SchedulerService(ILogger logger) => _logger = logger;

    public async Task<SchedulerApplyResult> ApplyAsync(
        AppSettings settings,
        CancellationToken ct = default)
    {
        try
        {
            if (!SchedulerCommandBuilder.ShouldRegister(settings))
            {
                var query = await RunSchtasksAsync(
                    SchedulerCommandBuilder.BuildQueryArguments(), ct).ConfigureAwait(false);
                if (!query.Succeeded)
                    return new SchedulerApplyResult { Succeeded = true };

                var delete = await RunSchtasksAsync(
                    SchedulerCommandBuilder.BuildDeleteArguments(), ct).ConfigureAwait(false);
                if (!delete.Succeeded)
                    _logger.Warning("Failed to delete background task: {Error}", delete.Error);
                return new SchedulerApplyResult { Succeeded = delete.Succeeded, Error = delete.Error };
            }

            var executable = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(executable))
                return new SchedulerApplyResult
                {
                    Succeeded = false,
                    Error = "Executable path is unavailable."
                };

            var arguments = SchedulerCommandBuilder.BuildCreateArguments(settings, executable);
            var create = await RunSchtasksAsync(arguments, ct).ConfigureAwait(false);
            if (!create.Succeeded)
                _logger.Warning("Failed to register background task: {Error}", create.Error);
            return new SchedulerApplyResult { Succeeded = create.Succeeded, Error = create.Error };
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to apply background schedule");
            return new SchedulerApplyResult { Succeeded = false, Error = ex.Message };
        }
    }

    private static async Task<ProcessResult> RunSchtasksAsync(
        IReadOnlyList<string> arguments,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo("schtasks.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
            psi.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = psi };
        try
        {
            if (!process.Start())
                return new ProcessResult(false, -1, "", "Failed to start schtasks.exe");

            var stdout = process.StandardOutput.ReadToEndAsync(ct);
            var stderr = process.StandardError.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = (await stdout.ConfigureAwait(false)).Trim();
            var errorOutput = (await stderr.ConfigureAwait(false)).Trim();
            return new ProcessResult(process.ExitCode == 0, process.ExitCode, output, errorOutput);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited) process.Kill(true);
            }
            catch
            {
                // ignore cleanup failure
            }
            return new ProcessResult(false, -1, "", "schtasks timed out");
        }
        catch (Exception ex)
        {
            return new ProcessResult(false, -1, "", ex.Message);
        }
    }

    private sealed record ProcessResult(
        bool Succeeded,
        int ExitCode,
        string StdOut,
        string StdErr)
    {
        public string Error =>
            string.IsNullOrWhiteSpace(StdErr)
                ? (string.IsNullOrWhiteSpace(StdOut) ? $"schtasks exited with code {ExitCode}" : StdOut)
                : StdErr;
    }
}
