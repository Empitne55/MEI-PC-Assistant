namespace MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

public interface IBackupService
{
    Task<OperationResult> RecordAsync(AppliedChange change, CancellationToken ct = default);
    Task<OperationResult> MarkRevertedAsync(long changeId, CancellationToken ct = default);
    Task<IReadOnlyList<AppliedChange>> GetAppliedAsync(CancellationToken ct = default);
    Task<AppliedChange?> GetLatestForAsync(string changeKey, CancellationToken ct = default);
}
