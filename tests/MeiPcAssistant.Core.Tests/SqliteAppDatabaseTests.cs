using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Data;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class SqliteAppDatabaseTests
{
    [Fact]
    public async Task History_and_changes_round_trip()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "test-data", "db-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var db = new SqliteAppDatabase(dir);
            db.Initialize();
            var timestamp = new DateTime(2026, 12, 21, 10, 30, 15, DateTimeKind.Utc);
            var scanId = await db.AddHistoryAsync(new ScanResult { ScannedAt = timestamp });
            Assert.True(scanId > 0);

            var history = await db.GetHistoryAsync();
            Assert.Single(history);
            Assert.Equal(timestamp, history[0].ScannedAt);

            var changeId = await db.AddAppliedChangeAsync(new AppliedChange
            {
                ChangeKey = "tweak:test",
                Description = "Test",
                TargetKind = "Registry",
                TargetKey = @"HKCU\Software\MeiPcAssistant\Tests",
                ValueName = "value",
                ValueKind = "DWord",
                OriginalValue = "i:0",
                NewValue = "i:1",
                AppliedAt = timestamp
            });
            var latest = await db.GetLatestAppliedChangeAsync("tweak:test");
            Assert.NotNull(latest);
            Assert.Equal(timestamp, latest!.AppliedAt);
            Assert.False(latest.Reverted);

            await db.MarkAppliedChangeRevertedAsync(changeId);
            var reverted = await db.GetLatestAppliedChangeAsync("tweak:test");
            Assert.NotNull(reverted);
            Assert.True(reverted!.Reverted);
            Assert.NotNull(reverted.RevertedAt);
            Assert.Single(await db.GetAppliedChangesAsync());
        }
        finally
        {
            try { Directory.Delete(dir, true); }
            catch { /* временная папка */ }
        }
    }

    [Fact]
    public async Task Mark_reverted_unknown_id_throws()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "test-data", "db-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var db = new SqliteAppDatabase(dir);
            db.Initialize();
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => db.MarkAppliedChangeRevertedAsync(999));
        }
        finally
        {
            try { Directory.Delete(dir, true); }
            catch { /* временная папка */ }
        }
    }
}
