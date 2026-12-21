using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

public interface IDriverCenterService
{
    Task<DriverSearchResult> SearchAllAsync(DriverSearchContext context, IProgress<DriverSourceSearchResult>? progress = null, CancellationToken ct = default);
    Task<DriverDownloadResult> DownloadAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default);
    Task<DriverInstallResult> InstallAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default);
    Task<IReadOnlyList<DriverOperationRecord>> GetHistoryAsync(int limit = 200, CancellationToken ct = default);
    Task<string> ExportReportAsync(DriverSearchResult result, CancellationToken ct = default);
}
