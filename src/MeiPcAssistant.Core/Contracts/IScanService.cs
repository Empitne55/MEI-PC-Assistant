namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Models;

public interface IScanService
{
    Task<ScanResult> ScanAsync(IProgress<ScanProgress>? progress = null, CancellationToken ct = default);
}
