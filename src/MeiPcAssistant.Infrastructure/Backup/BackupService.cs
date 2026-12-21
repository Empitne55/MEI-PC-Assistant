using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Backup;

/// <summary>Сервис резервирования изменений поверх локальной БД.</summary>
public sealed class BackupService : IBackupService
{
    private static LocalizationManager L => LocalizationManager.Instance;

    private readonly IAppDatabase _db;

    public BackupService(IAppDatabase db) => _db = db;

    public async Task<OperationResult> RecordAsync(AppliedChange change, CancellationToken ct = default)
    {
        try
        {
            await _db.AddAppliedChangeAsync(change, ct).ConfigureAwait(false);
            return OperationResult.Ok(L.Get("Backup_Saved"), verified: true);
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(L.Format("Backup_RecordFailed", ex.Message));
        }
    }

    public async Task<OperationResult> MarkRevertedAsync(long changeId, CancellationToken ct = default)
    {
        try
        {
            await _db.MarkAppliedChangeRevertedAsync(changeId, ct).ConfigureAwait(false);
            return OperationResult.Ok(L.Get("Backup_Reverted"), verified: true);
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(L.Format("Backup_RevertFailed", ex.Message));
        }
    }

    public async Task<IReadOnlyList<AppliedChange>> GetAppliedAsync(CancellationToken ct = default)
        => await _db.GetAppliedChangesAsync(ct).ConfigureAwait(false);

    public Task<AppliedChange?> GetLatestForAsync(string changeKey, CancellationToken ct = default)
        => _db.GetLatestAppliedChangeAsync(changeKey, ct);
}
