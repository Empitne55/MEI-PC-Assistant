using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

public interface IDriverCenterService
{
    Task<DriverSearchResult> SearchAllAsync(DriverSearchContext context, IProgress<DriverSourceSearchResult>? progress = null, CancellationToken ct = default);
    Task<DriverDownloadResult> DownloadAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default);
    Task<DriverInstallResult> InstallAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default);
    /// <summary>Установка уже проверенного локального пакета (например, из автономного набора).</summary>
    Task<DriverInstallResult> InstallLocalAsync(
        DriverCandidate candidate,
        string packagePath,
        IProgress<DriverDownloadProgress>? progress = null,
        CancellationToken ct = default,
        Func<DriverInstallResult, CancellationToken, Task<DriverInstallResult>>? verifyAsync = null);
    Task<IReadOnlyList<DriverOperationRecord>> GetHistoryAsync(int limit = 200, CancellationToken ct = default);
    Task<string> ExportReportAsync(DriverSearchResult result, CancellationToken ct = default);
}
