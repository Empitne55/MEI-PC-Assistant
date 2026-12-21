using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Backup;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class BackupServiceTests
{
    public BackupServiceTests() => LocalizationManager.Instance.SetLanguage(LocalizationManager.Russian);

    [Fact]
    public void RecordAsync_db_failure_returns_fail_not_throw()
    {
        var svc = new BackupService(new ThrowingDb());
        var r = svc.RecordAsync(new AppliedChange { ChangeKey = "tweak:x" }).GetAwaiter().GetResult();
        Assert.False(r.Success);
        Assert.Contains("Не удалось сохранить резервную копию", r.Message ?? "");
    }

    [Fact]
    public void MarkRevertedAsync_db_failure_returns_fail_not_throw()
    {
        var svc = new BackupService(new ThrowingDb());
        var r = svc.MarkRevertedAsync(1).GetAwaiter().GetResult();
        Assert.False(r.Success);
        Assert.Contains("Не удалось записать откат", r.Message ?? "");
    }

    /// <summary>Эмулирует отказ БД (фолт-таск, как при реальном сбое SQLite).</summary>
    private sealed class ThrowingDb : IAppDatabase
    {
        public void Initialize() { }
        public void Dispose() { }

        public Task<long> AddHistoryAsync(ScanResult result, CancellationToken ct = default)
            => Task.FromException<long>(new InvalidOperationException("db down"));

        public Task<List<HistoryRecord>> GetHistoryAsync(int limit = 100, CancellationToken ct = default)
            => Task.FromException<List<HistoryRecord>>(new InvalidOperationException("db down"));

        public Task<long> AddAppliedChangeAsync(AppliedChange change, CancellationToken ct = default)
            => Task.FromException<long>(new InvalidOperationException("db down"));

        public Task MarkAppliedChangeRevertedAsync(long id, CancellationToken ct = default)
            => Task.FromException(new InvalidOperationException("db down"));

        public Task<List<AppliedChange>> GetAppliedChangesAsync(CancellationToken ct = default)
            => Task.FromException<List<AppliedChange>>(new InvalidOperationException("db down"));

        public Task<AppliedChange?> GetLatestAppliedChangeAsync(string changeKey, CancellationToken ct = default)
            => Task.FromException<AppliedChange?>(new InvalidOperationException("db down"));
    }
}
