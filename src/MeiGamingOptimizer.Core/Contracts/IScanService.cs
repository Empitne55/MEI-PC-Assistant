namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

public interface IScanService
{
    Task<ScanResult> ScanAsync(IProgress<ScanProgress>? progress = null, CancellationToken ct = default);
}
