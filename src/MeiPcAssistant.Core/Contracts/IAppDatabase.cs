namespace MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

public interface IAppDatabase : IDisposable
{
    void Initialize();
    Task<long> AddHistoryAsync(ScanResult result, CancellationToken ct = default);
    Task<List<HistoryRecord>> GetHistoryAsync(int limit = 100, CancellationToken ct = default);
    Task<long> AddAppliedChangeAsync(AppliedChange change, CancellationToken ct = default);
    Task MarkAppliedChangeRevertedAsync(long id, CancellationToken ct = default);
    Task<List<AppliedChange>> GetAppliedChangesAsync(CancellationToken ct = default);
    Task<AppliedChange?> GetLatestAppliedChangeAsync(string changeKey, CancellationToken ct = default);
    Task<long> AddDriverOperationAsync(DriverOperationRecord record, CancellationToken ct = default);
    Task<List<DriverOperationRecord>> GetDriverOperationsAsync(int limit = 200, CancellationToken ct = default);
}
