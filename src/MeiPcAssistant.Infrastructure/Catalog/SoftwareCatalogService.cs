using System.Text;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Catalog;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;
using Serilog;

namespace MeiPcAssistant.Infrastructure.Catalog;

/// <summary>
/// Каталог программ: встроенный снимок + необязательный проверенный манифест из GitHub.
/// При любой ошибке сети/манифеста остаётся последняя валидная версия (кэш или встроенный).
/// </summary>
public sealed class SoftwareCatalogService : ISoftwareCatalogService
{
    public const string DefaultManifestUrl =
        "https://raw.githubusercontent.com/Empitne55/MEI-PC-Assistant/main/catalog/software-catalog.json";

    private const int MaxManifestBytes = 512 * 1024;

    private static readonly HttpClient HttpClient = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private readonly ILogger _logger;
    private readonly string _cacheDirectory;
    private readonly string _cachePath;

    public SoftwareCatalogService(ILogger logger)
    {
        _logger = logger;
        _cacheDirectory = Path.Combine(AppPaths.DataDirectory, "catalog");
        _cachePath = Path.Combine(_cacheDirectory, "software-catalog.json");
    }

    public async Task<SoftwareCatalogSnapshot> LoadAsync(CancellationToken ct = default)
    {
        if (File.Exists(_cachePath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(_cachePath, Encoding.UTF8, ct)
                    .ConfigureAwait(false);
                var parsed = SoftwareManifestValidator.ValidateAndParse(json);
                if (parsed.Succeeded)
                {
                    return new SoftwareCatalogSnapshot
                    {
                        Version = parsed.Version,
                        IsBuiltIn = false,
                        IsFromCache = true,
                        Items = parsed.Items
                    };
                }
                _logger.Warning("Cached software catalog is invalid: {Error}", parsed.Error);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warning(ex, "Failed to read cached software catalog.");
            }
        }

        return new SoftwareCatalogSnapshot
        {
            Version = BuiltInSoftwareCatalog.Version,
            IsBuiltIn = true,
            IsFromCache = false,
            Items = BuiltInSoftwareCatalog.Items
        };
    }

    public async Task<SoftwareCatalogRefreshResult> RefreshAsync(CancellationToken ct = default)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            using var response = await HttpClient
                .GetAsync(DefaultManifestUrl, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var error = $"HTTP {(int)response.StatusCode}";
                _logger.Warning("Software catalog HTTP request failed: {Error}", error);
                return await FailAsync(error, ct).ConfigureAwait(false);
            }

            if (response.Content.Headers.ContentLength is > MaxManifestBytes)
            {
                _logger.Warning("Software catalog manifest is too large.");
                return await FailAsync("manifest is too large", ct).ConfigureAwait(false);
            }

            var json = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
            if (json.Length > MaxManifestBytes)
            {
                _logger.Warning("Software catalog manifest is too large.");
                return await FailAsync("manifest is too large", ct).ConfigureAwait(false);
            }

            var parsed = SoftwareManifestValidator.ValidateAndParse(json);
            if (!parsed.Succeeded)
            {
                _logger.Warning("Software catalog manifest rejected: {Error}", parsed.Error);
                return await FailAsync(parsed.Error, ct).ConfigureAwait(false);
            }

            Directory.CreateDirectory(_cacheDirectory);
            var tempPath = _cachePath + ".tmp";
            await File.WriteAllTextAsync(tempPath, json, new UTF8Encoding(false), ct)
                .ConfigureAwait(false);
            File.Move(tempPath, _cachePath, overwrite: true);

            return new SoftwareCatalogRefreshResult
            {
                Succeeded = true,
                Snapshot = new SoftwareCatalogSnapshot
                {
                    Version = parsed.Version,
                    IsBuiltIn = false,
                    IsFromCache = true,
                    Items = parsed.Items
                }
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.Warning("Software catalog refresh timed out.");
            return await FailAsync("timeout", ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            _logger.Warning(ex, "Software catalog refresh failed.");
            return await FailAsync(ex.Message, ct).ConfigureAwait(false);
        }
    }

    private async Task<SoftwareCatalogRefreshResult> FailAsync(string error, CancellationToken ct)
    {
        var snapshot = await LoadAsync(ct).ConfigureAwait(false);
        return new SoftwareCatalogRefreshResult
        {
            Succeeded = false,
            Error = error,
            Snapshot = snapshot
        };
    }
}
