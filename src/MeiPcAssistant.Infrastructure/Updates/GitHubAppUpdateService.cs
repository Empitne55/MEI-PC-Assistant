using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Updates;
using MeiPcAssistant.Infrastructure.Windows;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Updates;

public sealed class GitHubAppUpdateService : IAppUpdateService
{
    private const long MaxInstallerBytes = 512L * 1024 * 1024;
    private readonly ILogger _logger;
    private readonly HttpClient _http;

    public GitHubAppUpdateService(ILogger logger, HttpClient? httpClient = null)
    {
        _logger = logger;
        if (httpClient is not null)
        {
            _http = httpClient;
        }
        else
        {
            _http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MeiPcAssistant/0.1");
            _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        }
    }

    public async Task<AppUpdateCheckResult> CheckAsync(string currentVersion, CancellationToken ct = default)
    {
        var L = LocalizationManager.Instance;
        var current = GitHubReleaseParser.NormalizeVersion(currentVersion);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var response = await _http.GetAsync(
                ApplicationLinks.ReleasesApi,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new AppUpdateCheckResult
                {
                    Succeeded = true,
                    NoReleasePublished = true,
                    CurrentVersion = current,
                    LatestVersion = current,
                    IsUpdateAvailable = false,
                    ReleasePageUrl = ApplicationLinks.ReleasesPage
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                return new AppUpdateCheckResult
                {
                    Succeeded = false,
                    CurrentVersion = current,
                    Error = L.Format("Update_ErrorHttp", (int)response.StatusCode)
                };
            }

            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            return GitHubReleaseParser.ParseReleaseJson(json, current);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new AppUpdateCheckResult
            {
                Succeeded = false,
                CurrentVersion = current,
                Error = L.Get("Update_ErrorTimeout")
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "App update check failed");
            return new AppUpdateCheckResult
            {
                Succeeded = false,
                CurrentVersion = current,
                Error = L.Format("Update_ErrorHttp", ex.Message)
            };
        }
    }

    public async Task<AppUpdateDownloadResult> DownloadAndVerifyAsync(
        AppUpdateCheckResult update,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var L = LocalizationManager.Instance;
        string? temp = null;
        try
        {
            if (update is null || !update.Succeeded || !update.IsUpdateAvailable)
                return Fail(L.Get("Update_ErrorDownload"), "");

            if (string.IsNullOrWhiteSpace(update.InstallerDownloadUrl)
                || !Uri.TryCreate(update.InstallerDownloadUrl, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                || !uri.AbsolutePath.StartsWith(
                    "/Empitne55/MEI-PC-Assistant/releases/download/",
                    StringComparison.OrdinalIgnoreCase))
            {
                return Fail(L.Get("Update_ErrorBadUrl"), "");
            }

            var expected = update.ExpectedSha256?.Trim().ToLowerInvariant() ?? "";
            if (expected.Length != 64 || !expected.All(Uri.IsHexDigit))
                return Fail(L.Get("Update_ErrorNoChecksum"), "");

            var requestedName = string.IsNullOrWhiteSpace(update.InstallerName)
                ? Path.GetFileName(uri.LocalPath)
                : update.InstallerName;
            var fileName = string.Concat(requestedName.Select(
                c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            if (string.IsNullOrWhiteSpace(fileName)) fileName = "MEI-PC-Assistant-Setup.exe";
            var lower = fileName.ToLowerInvariant();
            if (!lower.EndsWith(".exe") && !lower.EndsWith(".msi"))
                return Fail(L.Get("Update_ErrorBadUrl"), "");

            var dir = Path.Combine(AppPaths.DataDirectory, "updates");
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, fileName);
            temp = target + ".download";
            using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            downloadCts.CancelAfter(TimeSpan.FromMinutes(30));
            var downloadToken = downloadCts.Token;

            using var response = await _http.GetAsync(
                uri, HttpCompletionOption.ResponseHeadersRead, downloadToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return Fail(L.Format("Update_ErrorHttp", (int)response.StatusCode), "");

            var total = response.Content.Headers.ContentLength ?? update.InstallerSizeBytes;
            if (total > MaxInstallerBytes)
                return Fail(L.Get("Update_ErrorDownload"), "");

            using var input = await response.Content.ReadAsStreamAsync(downloadToken).ConfigureAwait(false);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var output = new FileStream(
                temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, downloadToken).ConfigureAwait(false)) > 0)
                {
                    readTotal += read;
                    if (readTotal > MaxInstallerBytes)
                    {
                        output.Close();
                        TryDelete(temp);
                        return Fail(L.Get("Update_ErrorDownload"), "");
                    }
                    hash.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), downloadToken).ConfigureAwait(false);
                    if (total > 0) progress?.Report((double)readTotal / total);
                }
            }

            var actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(temp);
                return Fail(L.Get("Update_ErrorChecksum"), "");
            }

            File.Move(temp, target, overwrite: true);
            progress?.Report(1.0);
            var (signature, signer) = AuthenticodeVerifier.Verify(target);
            if (signature == UpdateSignatureStatus.Invalid)
            {
                TryDelete(target);
                return Fail(L.Get("Update_ErrorSignature"), "");
            }

            return new AppUpdateDownloadResult
            {
                Succeeded = true,
                InstallerPath = target,
                Sha256 = actual,
                ChecksumVerified = true,
                SignatureStatus = signature,
                SignerSubject = signer
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            if (temp is not null) TryDelete(temp);
            return Fail(L.Get("Update_ErrorTimeout"), "");
        }
        catch (OperationCanceledException)
        {
            if (temp is not null) TryDelete(temp);
            throw;
        }
        catch (Exception ex)
        {
            if (temp is not null) TryDelete(temp);
            _logger.Warning(ex, "App update download failed");
            return Fail(L.Format("Update_ErrorDownloadDetail", ex.Message), "");
        }
    }

    public bool LaunchInstaller(string installerPath, out string error)
    {
        var L = LocalizationManager.Instance;
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
            {
                error = L.Get("Update_ErrorInstallerMissing");
                return false;
            }

            ProcessStartInfo psi;
            if (installerPath.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            {
                psi = new ProcessStartInfo("msiexec.exe", $"/i \"{installerPath}\" /qb /norestart")
                {
                    UseShellExecute = true
                };
            }
            else
            {
                psi = new ProcessStartInfo(installerPath, "/SILENT /NORESTART")
                {
                    UseShellExecute = true
                };
            }

            var process = Process.Start(psi);
            if (process is null)
            {
                error = L.Get("Update_ErrorLaunch");
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Could not launch app installer");
            error = L.Format("Update_ErrorLaunchDetail", ex.Message);
            return false;
        }
    }

    private static AppUpdateDownloadResult Fail(string error, string path) => new()
    {
        Succeeded = false,
        Error = error,
        InstallerPath = path
    };

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Временный файл не должен ронять сценарий обновления.
        }
    }
}
