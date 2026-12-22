using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Contracts;

public interface IOfflineDriverService
{
    Task<OfflineDriverLibraryStatus> GetStatusAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OfflineDriverMatch>> ScanAsync(CancellationToken ct = default);
    Task<DriverInstallResult> InstallAsync(OfflineDriverMatch match, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default);
}
