using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Windows;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>Единая точка поиска, загрузки, проверки и установки драйверов из официальных источников.</summary>
public sealed class DriverCenterService : IDriverCenterService
{
    private const long MaxDownloadBytes = 2L * 1024 * 1024 * 1024;
    private readonly IReadOnlyList<IDriverSource> _sources;
    private readonly IDriverUpdateService _wua;
    private readonly IElevationService _elevation;
    private readonly IAppDatabase _database;
    private readonly ILogger _logger;
    private readonly HttpClient _downloadHttp;

    public DriverCenterService(
        IEnumerable<IDriverSource> sources,
        IDriverUpdateService wua,
        IElevationService elevation,
        IAppDatabase database,
        ILogger logger)
    {
        _sources = sources.ToList();
        _wua = wua;
        _elevation = elevation;
        _database = database;
        _logger = logger;
        _downloadHttp = DriverHttp.CreateDownloadClient();
    }

    internal DriverCenterService(
        IEnumerable<IDriverSource> sources,
        IDriverUpdateService wua,
        IElevationService elevation,
        IAppDatabase database,
        ILogger logger,
        HttpClient downloadHttp)
        : this(sources, wua, elevation, database, logger)
    {
        _downloadHttp = downloadHttp;
    }

    public async Task<DriverSearchResult> SearchAllAsync(
        DriverSearchContext context,
        IProgress<DriverSourceSearchResult>? progress = null,
        CancellationToken ct = default)
    {
        var allCandidates = new List<DriverCandidate>();
        var results = new List<DriverSourceSearchResult>();
        foreach (var source in _sources)
        {
            ct.ThrowIfCancellationRequested();
            DriverSourceSearchResult result;
            try
            {
                result = await source.SearchAsync(context, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Ошибка источника драйверов {Source}", source.Id);
                result = new DriverSourceSearchResult
                {
                    SourceId = source.Id,
                    SourceName = source.DisplayName,
                    State = DriverSourceState.Error,
                    Message = ex.Message
                };
            }
            results.Add(result);
            allCandidates.AddRange(result.Candidates);
            progress?.Report(result);
        }

        return new DriverSearchResult
        {
            CheckedAt = DateTimeOffset.Now,
            Sources = results,
            Candidates = allCandidates
        };
    }

    public async Task<DriverDownloadResult> DownloadAsync(
        DriverCandidate candidate,
        IProgress<DriverDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        if (candidate.PackageKind == DriverPackageKind.WindowsUpdate)
            return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_NotNeeded"));
        if (string.IsNullOrWhiteSpace(candidate.DownloadUrl))
            return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_NoUrl"));

        string path;
        try
        {
            var fileName = Path.GetFileName(Uri.UnescapeDataString(new Uri(candidate.DownloadUrl).AbsolutePath));
            if (string.IsNullOrWhiteSpace(fileName)) fileName = "driver-package.bin";
            foreach (var c in Path.GetInvalidFileNameChars()) fileName = fileName.Replace(c, '_');
            var dir = Path.Combine(AppPaths.DataDirectory, "driver-cache", SafeName(candidate.Id));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, fileName);
        }
        catch (Exception ex) when (ex is UriFormatException or IOException)
        {
            return FailDownload(ex.Message);
        }

        var result = await DownloadToFileAsync(candidate, path, progress, ct).ConfigureAwait(false);
        if (!result.Success) return result;

        if (candidate.PackageKind is DriverPackageKind.Executable or DriverPackageKind.Msi)
        {
            var (status, _) = AuthenticodeVerifier.Verify(path);
            if (status != UpdateSignatureStatus.Valid)
                return FailDownload(LocalizationManager.Instance.Format("Drivers_Download_SignatureInvalid", status));
            var signer = AuthenticodeInspector.GetSignerSubject(path);
            if (!AuthenticodeInspector.PublisherMatches(candidate.ExpectedPublisher, signer))
                return FailDownload(LocalizationManager.Instance.Format("Drivers_Download_PublisherMismatch",
                    candidate.ExpectedPublisher, signer ?? LocalizationManager.Instance.Get("Drivers_UnknownValue")));
            return new DriverDownloadResult
            {
                Success = true,
                FilePath = path,
                Sha256 = result.Sha256,
                SignatureStatus = "Valid",
                SignerSubject = signer ?? "",
                PublisherStatus = "Verified"
            };
        }

        if (candidate.PackageKind == DriverPackageKind.ZipInf)
        {
            var inspection = await InspectZipAsync(candidate, path, ct).ConfigureAwait(false);
            if (!inspection.Success)
                return FailDownload(inspection.Error);
            return new DriverDownloadResult
            {
                Success = true,
                FilePath = path,
                Sha256 = result.Sha256,
                SignatureStatus = inspection.SignatureStatus,
                SignerSubject = inspection.SignerSubject,
                PublisherStatus = inspection.PublisherStatus,
                PackageInspected = true,
                PackageNote = inspection.Note
            };
        }

        return result;
    }

    public async Task<DriverInstallResult> InstallAsync(
        DriverCandidate candidate,
        IProgress<DriverDownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var result = new DriverInstallResult();
        var record = new DriverOperationRecord
        {
            DeviceName = candidate.DeviceName,
            DeviceInstanceId = candidate.DeviceInstanceId,
            Manufacturer = candidate.Manufacturer ?? candidate.DeviceManufacturer,
            OldVersion = candidate.CurrentVersion,
            NewVersion = candidate.AvailableVersion,
            SourceId = candidate.SourceId,
            PackageTitle = candidate.Title,
            SourceUrl = candidate.InfoUrl ?? candidate.DownloadUrl ?? "",
            CompatibilityResult = candidate.Compatibility.ToString()
        };

        try
        {
            if (candidate.PackageKind == DriverPackageKind.WindowsUpdate)
            {
                if (string.IsNullOrWhiteSpace(candidate.UpdateId))
                {
                    result.Error = LocalizationManager.Instance.Get("Drivers_Install_NoUpdateId");
                    return result;
                }
                result = await _wua.InstallDriversAsync(new[] { candidate.UpdateId }, ct).ConfigureAwait(false);
                record.InstallResult = result.Succeeded ? "success" : "failed";
                record.RebootRequired = result.RebootRequired;
                record.Error = result.Error;
                if (result.InstalledTitles.Count == 0) result.InstalledTitles.Add(candidate.Title);
            }
            else
            {
                var download = await DownloadAsync(candidate, progress, ct).ConfigureAwait(false);
                record.PackageSha256 = download.Sha256;
                record.SignatureStatus = download.SignatureStatus;
                record.SignerPublisher = download.SignerSubject;
                if (!download.Success)
                {
                    result.Error = download.Error;
                    record.DownloadResult = "failed";
                    record.InstallResult = "download-failed";
                    record.Error = download.Error;
                    return await SaveRecordAsync(record, result).ConfigureAwait(false);
                }
                record.DownloadResult = "success";
                if (progress is not null)
                    progress.Report(new DriverDownloadProgress { Stage = LocalizationManager.Instance.Get("Drivers_Progress_WaitingUac") });

                var nonce = DriverInstallProtocol.NewNonce();
                var kind = candidate.PackageKind switch
                {
                    DriverPackageKind.Executable => "exe",
                    DriverPackageKind.Msi => "msi",
                    DriverPackageKind.ZipInf => "zip",
                    DriverPackageKind.Inf => "inf",
                    _ => ""
                };
                var ids = string.Join(",", candidate.HardwareIds);
                var started = await _elevation.RunElevatedAsync(
                    new[] { "installpackage", nonce, kind, download.FilePath, ids, candidate.ExpectedPublisher }, ct).ConfigureAwait(false);
                if (!started && !File.Exists(DriverInstallProtocol.ResultFilePath))
                {
                    result.Error = LocalizationManager.Instance.Get("Drivers_Install_UacCanceled");
                    record.InstallResult = "uac-canceled";
                    record.Error = result.Error;
                    return await SaveRecordAsync(record, result).ConfigureAwait(false);
                }
                result = await ReadInstallResultAsync(nonce, candidate, ct).ConfigureAwait(false);
                record.InstallResult = result.Succeeded ? "success" : "failed";
                record.RebootRequired = result.RebootRequired;
                record.Error = result.Error;
            }
        }
        catch (OperationCanceledException)
        {
            result.Succeeded = false;
            result.Error = LocalizationManager.Instance.Get("Drivers_Install_Canceled");
            record.InstallResult = "canceled";
            record.Error = result.Error;
            await SaveRecordAsync(record, result).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Ошибка установки драйвера {Candidate}", candidate.Id);
            result.Succeeded = false;
            result.Error = ex.Message;
            record.InstallResult = "failed";
            record.Error = ex.Message;
        }
        return await SaveRecordAsync(record, result).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DriverOperationRecord>> GetHistoryAsync(int limit = 200, CancellationToken ct = default)
        => await _database.GetDriverOperationsAsync(limit, ct).ConfigureAwait(false);

    public async Task<DriverInstallResult> InstallLocalAsync(
        DriverCandidate candidate,
        string packagePath,
        IProgress<DriverDownloadProgress>? progress = null,
        CancellationToken ct = default,
        Func<DriverInstallResult, CancellationToken, Task<DriverInstallResult>>? verifyAsync = null)
    {
        var result = new DriverInstallResult();
        var record = new DriverOperationRecord
        {
            DeviceName = candidate.DeviceName,
            DeviceInstanceId = candidate.DeviceInstanceId,
            Manufacturer = candidate.Manufacturer ?? candidate.DeviceManufacturer,
            OldVersion = candidate.CurrentVersion,
            NewVersion = candidate.AvailableVersion,
            SourceId = candidate.SourceId,
            PackageTitle = candidate.Title,
            SourceUrl = candidate.InfoUrl ?? "",
            CompatibilityResult = candidate.Compatibility.ToString()
        };

        try
        {
            var fullPath = Path.GetFullPath(packagePath);
            var cacheRoot = Path.GetFullPath(Path.Combine(AppPaths.DataDirectory, "driver-cache")) + Path.DirectorySeparatorChar;
            if (!File.Exists(fullPath) || !fullPath.StartsWith(cacheRoot, StringComparison.OrdinalIgnoreCase))
            {
                result.Error = LocalizationManager.Instance.Get("Drivers_Install_NoResult");
                record.InstallResult = "failed";
                record.Error = result.Error;
                return await SaveRecordAsync(record, result).ConfigureAwait(false);
            }

            await using (var stream = File.OpenRead(fullPath))
            {
                record.PackageSha256 = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
            }
            record.DownloadResult = "local";

            if (progress is not null)
                progress.Report(new DriverDownloadProgress { Stage = LocalizationManager.Instance.Get("Drivers_Progress_WaitingUac") });

            var nonce = DriverInstallProtocol.NewNonce();
            var kind = candidate.PackageKind switch
            {
                DriverPackageKind.Executable => "exe",
                DriverPackageKind.Msi => "msi",
                DriverPackageKind.ZipInf => "zip",
                DriverPackageKind.Inf => "inf",
                _ => ""
            };
            var ids = string.Join(",", candidate.HardwareIds);
            var started = await _elevation.RunElevatedAsync(
                new[] { "installpackage", nonce, kind, fullPath, ids, candidate.ExpectedPublisher }, ct).ConfigureAwait(false);
            if (!started && !File.Exists(DriverInstallProtocol.ResultFilePath))
            {
                result.Error = LocalizationManager.Instance.Get("Drivers_Install_UacCanceled");
                record.InstallResult = "uac-canceled";
                record.Error = result.Error;
                return await SaveRecordAsync(record, result).ConfigureAwait(false);
            }
            result = await ReadInstallResultAsync(nonce, candidate, ct).ConfigureAwait(false);
            if (result.Succeeded && verifyAsync is not null)
                result = await verifyAsync(result, ct).ConfigureAwait(false);
            record.InstallResult = result.Succeeded ? "success" : "failed";
            record.RebootRequired = result.RebootRequired;
            record.Error = result.Error;
        }
        catch (OperationCanceledException)
        {
            result.Succeeded = false;
            result.Error = LocalizationManager.Instance.Get("Drivers_Install_Canceled");
            record.InstallResult = "canceled";
            record.Error = result.Error;
            await SaveRecordAsync(record, result).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Ошибка автономной установки драйвера {Candidate}", candidate.Id);
            result.Succeeded = false;
            result.Error = ex.Message;
            record.InstallResult = "failed";
            record.Error = ex.Message;
        }
        return await SaveRecordAsync(record, result).ConfigureAwait(false);
    }

    public async Task<string> ExportReportAsync(DriverSearchResult result, CancellationToken ct = default)
    {
        Directory.CreateDirectory(AppPaths.ReportsDirectory);
        var path = Path.Combine(AppPaths.ReportsDirectory, "driver-report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md");
        var sb = new StringBuilder();
        sb.AppendLine("# MEI PC Assistant — отчёт о драйверах");
        sb.AppendLine();
        sb.AppendLine("- Дата проверки: " + result.CheckedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        sb.AppendLine("- Источников: " + result.Sources.Count + ", ошибок источников: " + result.FailedSourceCount);
        sb.AppendLine();
        sb.AppendLine("## Источники");
        foreach (var source in result.Sources)
            sb.AppendLine($"- {source.SourceName}: {source.State} — {source.Message}");
        sb.AppendLine();
        sb.AppendLine("## Кандидаты");
        foreach (var c in result.Candidates)
        {
            sb.AppendLine($"### {c.Title}");
            sb.AppendLine($"- Источник: {c.SourceName}; устройство: {c.DeviceName}; категория: {c.DeviceCategory}");
            sb.AppendLine($"- Текущая версия: {Value(c.CurrentVersion)}; доступная: {Value(c.AvailableVersion)}; дата: {Value(c.ReleaseDate)}");
            sb.AppendLine($"- Совместимость: {c.Compatibility} ({c.CompatibilityReason}); установка: {(c.IsInstallable ? "разрешена" : "недоступна")}");
            if (!string.IsNullOrWhiteSpace(c.DownloadUrl)) sb.AppendLine($"- Официальный URL: {c.DownloadUrl}");
            if (!string.IsNullOrWhiteSpace(c.InfoUrl)) sb.AppendLine($"- Страница: {c.InfoUrl}");
            if (!string.IsNullOrWhiteSpace(c.Notes)) sb.AppendLine($"- Примечание: {c.Notes}");
            sb.AppendLine();
        }
        var history = await GetHistoryAsync(50, ct).ConfigureAwait(false);
        if (history.Count > 0)
        {
            sb.AppendLine("## История операций");
            foreach (var h in history)
                sb.AppendLine($"- {h.Timestamp:yyyy-MM-dd HH:mm}: {h.PackageTitle} — {h.InstallResult}; {h.Error}");
        }
        await File.WriteAllTextAsync(path, sb.ToString(), new UTF8Encoding(false), ct).ConfigureAwait(false);
        return path;
    }

    private async Task<DriverInstallResult> ReadInstallResultAsync(string nonce, DriverCandidate candidate, CancellationToken ct)
    {
        var path = DriverInstallProtocol.ResultFilePath;
        if (!File.Exists(path))
            return new DriverInstallResult { Succeeded = false, Error = LocalizationManager.Instance.Get("Drivers_Install_NoResult") };
        try
        {
            var json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var result = new DriverInstallResult
            {
                Succeeded = root.TryGetProperty("succeeded", out var s) && s.ValueKind == JsonValueKind.True,
                RebootRequired = root.TryGetProperty("rebootRequired", out var r) && r.ValueKind == JsonValueKind.True,
                Error = root.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : ""
            };
            if (root.TryGetProperty("installedTitles", out var titles) && titles.ValueKind == JsonValueKind.Array)
                foreach (var title in titles.EnumerateArray())
                    if (title.ValueKind == JsonValueKind.String) result.InstalledTitles.Add(title.GetString() ?? "");
            if (!root.TryGetProperty("nonce", out var n) || n.GetString() != nonce)
            {
                result.Succeeded = false;
                result.Error = LocalizationManager.Instance.Get("Drivers_Install_NonceMismatch");
            }
            if (result.InstalledTitles.Count == 0 && result.Succeeded)
                result.InstalledTitles.Add(candidate.Title);
            return result;
        }
        catch (Exception ex)
        {
            return new DriverInstallResult { Succeeded = false, Error = ex.Message };
        }
        finally
        {
            try { File.Delete(path); } catch { }
        }
    }

    private async Task<DriverInstallResult> SaveRecordAsync(DriverOperationRecord record, DriverInstallResult result)
    {
        try
        {
            await _database.AddDriverOperationAsync(record).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Не удалось сохранить историю операции с драйвером");
        }
        return result;
    }

    private async Task<DriverDownloadResult> DownloadToFileAsync(
        DriverCandidate candidate,
        string path,
        IProgress<DriverDownloadProgress>? progress,
        CancellationToken ct)
    {
        var part = path + ".download";
        try
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                if (File.Exists(part)) File.Delete(part);
                try
                {
                    using var response = await SendWithRedirectsAsync(candidate, ct).ConfigureAwait(false);
                    var total = response.Content.Headers.ContentLength;
                    if (total is > MaxDownloadBytes)
                        return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_TooLarge"));
                    long received = 0;
                    await using (var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                    await using (var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        var buffer = new byte[81920];
                        var lastReport = Environment.TickCount64;
                        int read;
                        while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                        {
                            received += read;
                            if (received > MaxDownloadBytes)
                                return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_TooLarge"));
                            await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                            var now = Environment.TickCount64;
                            if (now - lastReport > 250 || total is > 0 && received == total)
                            {
                                progress?.Report(new DriverDownloadProgress
                                {
                                    Stage = LocalizationManager.Instance.Get("Drivers_Progress_Downloading"),
                                    BytesReceived = received,
                                    TotalBytes = total
                                });
                                lastReport = now;
                            }
                        }
                    }
                    progress?.Report(new DriverDownloadProgress
                    {
                        Stage = LocalizationManager.Instance.Get("Drivers_Progress_Verifying"),
                        BytesReceived = received,
                        TotalBytes = total
                    });
                    string hash;
                    await using (var stream = File.OpenRead(part))
                        hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false));
                    if (!string.IsNullOrWhiteSpace(candidate.Sha256)
                        && !string.Equals(hash, candidate.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(part);
                        return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_HashMismatch"));
                    }
                    File.Move(part, path, overwrite: true);
                    return new DriverDownloadResult { Success = true, FilePath = path, Sha256 = hash };
                }
                catch (OperationCanceledException)
                {
                    if (File.Exists(part)) File.Delete(part);
                    throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException && attempt < 3)
                {
                    if (File.Exists(part)) File.Delete(part);
                    await Task.Delay(500 * attempt, ct).ConfigureAwait(false);
                }
            }
            return FailDownload(LocalizationManager.Instance.Get("Drivers_Download_RetryFailed"));
        }
        catch (OperationCanceledException)
        {
            if (File.Exists(part)) File.Delete(part);
            throw;
        }
        catch (Exception ex)
        {
            if (File.Exists(part)) File.Delete(part);
            return FailDownload(ex.Message);
        }
    }

    private async Task<HttpResponseMessage> SendWithRedirectsAsync(DriverCandidate candidate, CancellationToken ct)
    {
        var current = new Uri(candidate.DownloadUrl!);
        var referer = ResolveDownloadReferer(candidate);
        for (var hop = 0; hop < 5; hop++)
        {
            if (current.Scheme != Uri.UriSchemeHttps || !IsAllowedHost(candidate.SourceId, current.Host))
                throw new InvalidOperationException("Недопустимый адрес загрузки: " + current);
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.UserAgent.ParseAdd("MEI-PC-Assistant/1.0");
            if (referer is not null)
                request.Headers.Referrer = referer;
            var response = await _downloadHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location is null) throw new HttpRequestException("Redirect без Location");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }
            response.EnsureSuccessStatusCode();
            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (!string.IsNullOrEmpty(mediaType)
                && mediaType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
            {
                response.Dispose();
                throw new InvalidOperationException(LocalizationManager.Instance.Get("Drivers_Download_HtmlResponse"));
            }
            return response;
        }
        throw new HttpRequestException("Слишком много перенаправлений");
    }

    /// <summary>
    /// Официальный сервер загрузки AMD (Akamai) требует Referer с официальной страницы
    /// поддержки AMD, иначе отвечает 302 на страницу Download-Incomplete.
    /// </summary>
    internal static Uri? ResolveDownloadReferer(DriverCandidate candidate)
    {
        if (!string.Equals(candidate.SourceId, "amd", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(candidate.InfoUrl)
            || !Uri.TryCreate(candidate.InfoUrl, UriKind.Absolute, out var info)
            || info.Scheme != Uri.UriSchemeHttps)
            return null;

        var host = info.Host.ToLowerInvariant();
        return host is "www.amd.com" or "amd.com" ? info : null;
    }

    private static bool IsAllowedHost(string sourceId, string host)
    {
        host = host.ToLowerInvariant();
        return sourceId switch
        {
            "nvidia" => host is "us.download.nvidia.com" or "international.download.nvidia.com" or "download.nvidia.com",
            "amd" => host is "drivers.amd.com",
            "asus" => host is "dlcdnets.asus.com" or "dlcdnet.asus.com",
            _ => false
        };
    }

    private async Task<(bool Success, string Error, string SignatureStatus, string SignerSubject, string PublisherStatus, string Note)> InspectZipAsync(
        DriverCandidate candidate, string zipPath, CancellationToken ct)
    {
        var dir = zipPath + ".extracted";
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            long total = 0;
            var count = 0;
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                if (archive.Entries.Count > 5000)
                    return (false, LocalizationManager.Instance.Get("Drivers_Zip_TooManyEntries"), "", "", "", "");
                foreach (var entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    var relative = entry.FullName.Replace('\\', '/');
                    if (string.IsNullOrWhiteSpace(relative) || relative.EndsWith('/')) continue;
                    if (relative.StartsWith('/') || relative.Split('/').Any(p => p == "..")
                        || Path.IsPathRooted(relative))
                        return (false, LocalizationManager.Instance.Get("Drivers_Zip_UnsafePath"), "", "", "", "");
                    var dest = Path.GetFullPath(Path.Combine(dir, relative));
                    var root = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        return (false, LocalizationManager.Instance.Get("Drivers_Zip_UnsafePath"), "", "", "", "");
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    await using var input = entry.Open();
                    await using var output = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                    {
                        total += read;
                        count++;
                        if (total > MaxDownloadBytes || count > 2000000)
                            return (false, LocalizationManager.Instance.Get("Drivers_Download_TooLarge"), "", "", "", "");
                        await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    }
                }
            }

            var infFiles = Directory.GetFiles(dir, "*.inf", SearchOption.AllDirectories);
            var expectedIds = candidate.HardwareIds.Where(id => !string.IsNullOrWhiteSpace(id)).ToList();
            var infText = string.Join("\n", infFiles.Select(File.ReadAllText));
            var hasHardwareMatch = infFiles.Length > 0 && expectedIds.Count > 0 &&
                                   expectedIds.Any(id => infText.Contains(id, StringComparison.OrdinalIgnoreCase));
            if (!hasHardwareMatch)
            {
                // Официальные пакеты ASUS (например, AMD Chipset) могут содержать
                // не INF-файлы драйвера, а вложенный подписанный установщик с silentinstall.cmd.
                var installer = InspectPackagedInstaller(dir, candidate.ExpectedPublisher);
                if (installer.Found)
                {
                    if (!installer.Success)
                        return (false, installer.Error, "", "", "", "");
                    return (true, "", "Installer", installer.Signer, "Verified", installer.Note);
                }
                if (infFiles.Length == 0)
                    return (false, LocalizationManager.Instance.Get("Drivers_Zip_NoInf"), "", "", "", "");
                return (false, LocalizationManager.Instance.Get("Drivers_Zip_NoHardwareMatch"), "", "", "", "");
            }

            var catFiles = Directory.GetFiles(dir, "*.cat", SearchOption.AllDirectories);
            if (catFiles.Length == 0)
                return (false, LocalizationManager.Instance.Get("Drivers_Zip_NoCatalog"), "", "", "", "");
            var signers = new List<string>();
            foreach (var cat in catFiles)
            {
                var (status, _) = AuthenticodeVerifier.Verify(cat);
                if (status != UpdateSignatureStatus.Valid)
                    return (false, LocalizationManager.Instance.Format("Drivers_Zip_CatalogInvalid", Path.GetFileName(cat)), "", "", "", "");
                var catSigner = AuthenticodeInspector.GetSignerSubject(cat);
                if (!string.IsNullOrWhiteSpace(catSigner)) signers.Add(catSigner);
            }
            if (!string.IsNullOrWhiteSpace(candidate.ExpectedPublisher)
                && !signers.Any(s => AuthenticodeInspector.PublisherMatches(candidate.ExpectedPublisher, s, allowWhqlPublisher: true)))
                return (false, LocalizationManager.Instance.Get("Drivers_Zip_PublisherMismatch"), "", "", "", "");
            var signer = signers.FirstOrDefault();
            return (true, "", "Catalog", signer ?? "", "Verified", infFiles.Length + " INF / " + catFiles.Length + " CAT");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (false, ex.Message, "", "", "", "");
        }
        finally
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }

    private static DriverDownloadResult FailDownload(string error) => new() { Success = false, Error = error };

    private static (bool Found, bool Success, string Error, string Signer, string Note) InspectPackagedInstaller(
        string directory, string expectedPublisher)
    {
        foreach (var script in Directory.GetFiles(directory, "silentinstall.cmd", SearchOption.AllDirectories))
        {
            var scriptDirectory = Path.GetDirectoryName(script)!;
            string text;
            try { text = File.ReadAllText(script); }
            catch { continue; }
            var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
            foreach (Match match in Regex.Matches(
                         text,
                         @"(?im)(?<![\w.-])(?<exe>[A-Za-z0-9_.\-]+\.exe)""?\s*(?<args>(?:/[A-Za-z]+(?:\s+|$))*)",
                         RegexOptions.CultureInvariant))
            {
                var executable = match.Groups["exe"].Value;
                var installerPath = Path.GetFullPath(Path.Combine(scriptDirectory, executable));
                if (!installerPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(installerPath))
                    continue;

                var args = Regex.Matches(match.Groups["args"].Value, @"/[A-Za-z]+", RegexOptions.CultureInvariant)
                    .Select(m => m.Value).ToList();
                if (args.Any(a => a is not ("/S" or "/s" or "/silent" or "/quiet" or "/qn" or "/norestart")))
                    return (true, false, LocalizationManager.Instance.Get("Drivers_Zip_UnsupportedInstaller"),
                        "", "");

                var (status, _) = AuthenticodeVerifier.Verify(installerPath);
                var signer = AuthenticodeInspector.GetSignerSubject(installerPath);
                if (status != UpdateSignatureStatus.Valid)
                    return (true, false, LocalizationManager.Instance.Get("Drivers_Zip_InstallerSignatureInvalid"),
                        "", "");
                if (!string.IsNullOrWhiteSpace(expectedPublisher) &&
                    !AuthenticodeInspector.PublisherMatches(expectedPublisher, signer))
                    return (true, false, LocalizationManager.Instance.Get("Drivers_Zip_PublisherMismatch"),
                        "", "");
                return (true, true, "", signer ?? "",
                    LocalizationManager.Instance.Format("Drivers_Zip_PackagedInstallerNote", executable));
            }
        }
        return (false, false, "", "", "");
    }

    private static string SafeName(string value)
    {
        var sb = new StringBuilder();
        foreach (var c in value)
            sb.Append(char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_');
        var result = sb.ToString();
        return result.Length > 80 ? result[..80] : result;
    }

    private static string Value(string? value)
        => string.IsNullOrWhiteSpace(value) ? "—" : value;
}
