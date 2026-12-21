using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Diagnostics;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Backup;

/// <summary>Сервис резервирования изменений поверх локальной БД.</summary>
public sealed class BackupService : IBackupService
{
    private readonly IAppDatabase _db;

    public BackupService(IAppDatabase db) => _db = db;

    public async Task<OperationResult> RecordAsync(AppliedChange change, CancellationToken ct = default)
    {
        try
        {
            await _db.AddAppliedChangeAsync(change, ct).ConfigureAwait(false);
            return OperationResult.Ok("Резервная копия сохранена.", verified: true);
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("Не удалось сохранить резервную копию: " + ex.Message);
        }
    }

    public async Task<OperationResult> MarkRevertedAsync(long changeId, CancellationToken ct = default)
    {
        try
        {
            await _db.MarkAppliedChangeRevertedAsync(changeId, ct).ConfigureAwait(false);
            return OperationResult.Ok("Откат записан в историю.", verified: true);
        }
        catch (Exception ex)
        {
            return OperationResult.Fail("Не удалось записать откат: " + ex.Message);
        }
    }

    public async Task<IReadOnlyList<AppliedChange>> GetAppliedAsync(CancellationToken ct = default)
        => await _db.GetAppliedChangesAsync(ct).ConfigureAwait(false);

    public Task<AppliedChange?> GetLatestForAsync(string changeKey, CancellationToken ct = default)
        => _db.GetLatestAppliedChangeAsync(changeKey, ct);
}
