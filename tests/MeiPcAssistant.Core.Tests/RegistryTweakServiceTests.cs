using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Optimization;
using Microsoft.Win32;
using Serilog;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class RegistryTweakServiceTests
{
    public RegistryTweakServiceTests() => LocalizationManager.Instance.SetLanguage(LocalizationManager.Russian);

    // Изолированный ключ HKCU — не трогает реальные настройки пользователя.
    private static readonly string TestPath = @"Software\MeiPcAssistant\Tests\" + Guid.NewGuid().ToString("N");
    private static readonly ILogger Log = new LoggerConfiguration().CreateLogger();

    [Fact]
    public async Task Apply_records_backup_and_writes_value()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            var backup = new FakeBackupService();
            var svc = NewService(backup, 1);

            var r = await svc.ApplyAsync("value");

            Assert.True(r.Success);
            Assert.Equal(1, backup.Count);
            Assert.Equal("tweak:value", backup.LastRecord!.ChangeKey);
            Assert.Equal(1, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);
        }
        finally
        {
            CleanKey();
        }
    }

    [Fact]
    public async Task Apply_backup_failure_prevents_write()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            var backup = new FakeBackupService { FailRecord = true };
            var svc = NewService(backup, 1);

            var r = await svc.ApplyAsync("value");

            Assert.False(r.Success);
            Assert.Contains("Не удалось сохранить резервную копию", r.Message ?? "");
            Assert.Equal(0, backup.Count);
            Assert.Null(Registry.GetValue("HKCU\\" + TestPath, "value", null));
        }
        finally
        {
            CleanKey();
        }
    }

    [Fact]
    public async Task Revert_restores_original_value()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            using (var k = Registry.CurrentUser.CreateSubKey(TestPath, true))
                k.SetValue("value", 5, RegistryValueKind.DWord);

            var backup = new FakeBackupService();
            var svc = NewService(backup, 1);

            Assert.True((await svc.ApplyAsync("value")).Success);
            Assert.Equal(1, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);

            var r = await svc.RevertAsync("value");
            Assert.True(r.Success);
            Assert.Equal(5, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);
        }
        finally
        {
            CleanKey();
        }
    }

    [Fact]
    public async Task Revert_deletes_value_when_it_did_not_exist()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            var backup = new FakeBackupService();
            var svc = NewService(backup, 1);

            Assert.True((await svc.ApplyAsync("value")).Success);
            Assert.Equal(1, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);

            var r = await svc.RevertAsync("value");
            Assert.True(r.Success);
            Assert.Null(Registry.GetValue("HKCU\\" + TestPath, "value", null));
        }
        finally
        {
            CleanKey();
        }
    }

    [Fact]
    public async Task Revert_without_backup_fails()
    {
        var svc = NewService(new FakeBackupService(), 1);
        var r = await svc.RevertAsync("value");
        Assert.False(r.Success);
        Assert.Contains("Нет сохранённой резервной копии", r.Message ?? "");
    }

    [Fact]
    public async Task Apply_unknown_id_fails()
    {
        var svc = NewService(new FakeBackupService(), 1);
        var r = await svc.ApplyAsync("nope");
        Assert.False(r.Success);
        Assert.Contains("не найдена", r.Message ?? "");
    }

    [Fact]
    public async Task ApplyGroup_reports_partial_failure()
    {
        var backup = new FakeBackupService { FailRecord = true };
        var svc = NewService(backup, 1);

        var r = await svc.ApplyGroupAsync(new[] { "value" });

        Assert.False(r.Success);
        Assert.False(r.Verified);
        Assert.Contains("ошибок: 1", r.Message ?? "");
    }

    [Fact]
    public async Task RevertGroup_reports_partial_failure()
    {
        var backup = new FakeBackupService();
        backup.Seed(new AppliedChange
        {
            ChangeKey = "tweak:value",
            Description = "Test",
            TargetKind = "Registry",
            TargetKey = @"UNKNOWN\Path",
            ValueName = "value",
            ValueKind = "DWord",
            OriginalValue = "i:0",
            AppliedAt = DateTime.Now
        });
        var svc = NewService(backup, 1);

        var r = await svc.RevertGroupAsync(new[] { "value" });

        Assert.False(r.Success);
        Assert.Contains("ошибок: 1", r.Message ?? "");
    }

    [Fact]
    public async Task Revert_reports_history_failure_after_restore()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            using (var k = Registry.CurrentUser.CreateSubKey(TestPath, true))
                k.SetValue("value", 5, RegistryValueKind.DWord);
            var backup = new FakeBackupService();
            var svc = NewService(backup, 1);
            Assert.True((await svc.ApplyAsync("value")).Success);

            backup.FailMarkReverted = true;
            var r = await svc.RevertAsync("value");

            Assert.False(r.Success);
            Assert.Contains("запись в историю", r.Message ?? "");
            Assert.Equal(5, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);
        }
        finally
        {
            CleanKey();
        }
    }

    [Fact]
    public async Task Unknown_hive_is_rejected_without_write()
    {
        var svc = NewService(new FakeBackupService(), 1, "UNKNOWN");

        var r = await svc.ApplyAsync("value");
        var states = await svc.GetStatesAsync();

        Assert.False(r.Success);
        Assert.Contains("Неизвестный корень реестра", r.Message ?? "");
        Assert.False(states.Single().IsRecommended);
    }

    [Fact]
    public async Task Revert_rejects_corrupted_backup_before_writing()
    {
        if (RegistryWriteError() is { } err) throw new TestSkippedException("HKCU недоступен для записи: " + err);
        try
        {
            CleanKey();
            var backup = new FakeBackupService();
            var svc = NewService(backup, 1);
            Assert.True((await svc.ApplyAsync("value")).Success);
            backup.OverrideOriginalValue = "garbage";

            var r = await svc.RevertAsync("value");

            Assert.False(r.Success);
            Assert.Contains("резервное значение повреждено", r.Message ?? "");
            Assert.Equal(1, (int)Registry.GetValue("HKCU\\" + TestPath, "value", null)!);
        }
        finally
        {
            CleanKey();
        }
    }

    private static RegistryTweakService NewService(FakeBackupService backup, object recommendedValue, string root = "HKCU")
    {
        var def = new TweakDefinition
        {
            Id = "value",
            Title = "Test value",
            Description = "test",
            Category = TweakCategory.Safe,
            RegistryRoot = root,
            RegistryPath = TestPath,
            ValueName = "value",
            ValueKind = "DWord",
            RecommendedValue = recommendedValue
        };
        return new RegistryTweakService(backup, new FakeElevation(), Log, new[] { def });
    }

    private static string? RegistryWriteError()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(TestPath, true);
            return null;
        }
        catch (Exception ex)
        {
            return ex.GetType().Name + ": " + ex.Message;
        }
    }

    private static void CleanKey()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(TestPath, false); }
        catch { /* ключа нет */ }
    }

    private sealed class FakeElevation : IElevationService
    {
        public Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default)
            => Task.FromResult(false);
    }

    /// <summary>In-memory резервная копия с реалистичным назначением Id и флагом Reverted.</summary>
    private sealed class FakeBackupService : IBackupService
    {
        private readonly List<AppliedChange> _records = new();
        private readonly Dictionary<long, bool> _reverted = new();
        private long _nextId = 1;

        public bool FailRecord { get; init; }
        public bool FailMarkReverted { get; set; }
        public string? OverrideOriginalValue { get; set; }
        public int Count => _records.Count;
        public AppliedChange? LastRecord => _records.LastOrDefault();

        public void Seed(AppliedChange change)
        {
            var withId = new AppliedChange
            {
                Id = _nextId++,
                ChangeKey = change.ChangeKey,
                Description = change.Description,
                TargetKind = change.TargetKind,
                TargetKey = change.TargetKey,
                ValueName = change.ValueName,
                ValueKind = change.ValueKind,
                OriginalValue = change.OriginalValue,
                NewValue = change.NewValue,
                GroupId = change.GroupId,
                RequiresElevation = change.RequiresElevation,
                AppliedAt = change.AppliedAt
            };
            _records.Add(withId);
            _reverted[withId.Id] = false;
        }

        public Task<OperationResult> RecordAsync(AppliedChange change, CancellationToken ct = default)
        {
            if (FailRecord)
                return Task.FromResult(OperationResult.Fail("Не удалось сохранить резервную копию: simulated failure"));
            var withId = new AppliedChange
            {
                Id = _nextId++,
                ChangeKey = change.ChangeKey,
                Description = change.Description,
                TargetKind = change.TargetKind,
                TargetKey = change.TargetKey,
                ValueName = change.ValueName,
                ValueKind = change.ValueKind,
                OriginalValue = OverrideOriginalValue ?? change.OriginalValue,
                NewValue = change.NewValue,
                GroupId = change.GroupId,
                RequiresElevation = change.RequiresElevation,
                AppliedAt = change.AppliedAt
            };
            _records.Add(withId);
            _reverted[withId.Id] = false;
            return Task.FromResult(OperationResult.Ok("Резервная копия сохранена.", verified: true));
        }

        public Task<OperationResult> MarkRevertedAsync(long changeId, CancellationToken ct = default)
        {
            if (FailMarkReverted)
                return Task.FromResult(OperationResult.Fail("Не удалось записать откат: simulated failure"));
            if (_reverted.ContainsKey(changeId)) _reverted[changeId] = true;
            return Task.FromResult(OperationResult.Ok("Откат записан в историю.", verified: true));
        }

        public Task<IReadOnlyList<AppliedChange>> GetAppliedAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AppliedChange>>(_records.ToList());

        public Task<AppliedChange?> GetLatestForAsync(string changeKey, CancellationToken ct = default)
        {
            var rec = _records.LastOrDefault(x => x.ChangeKey == changeKey);
            if (rec == null) return Task.FromResult<AppliedChange?>(null);
            var withFlag = new AppliedChange
            {
                Id = rec.Id,
                ChangeKey = rec.ChangeKey,
                Description = rec.Description,
                TargetKind = rec.TargetKind,
                TargetKey = rec.TargetKey,
                ValueName = rec.ValueName,
                ValueKind = rec.ValueKind,
                OriginalValue = rec.OriginalValue,
                NewValue = rec.NewValue,
                GroupId = rec.GroupId,
                RequiresElevation = rec.RequiresElevation,
                AppliedAt = rec.AppliedAt,
                Reverted = _reverted[rec.Id]
            };
            return Task.FromResult<AppliedChange?>(withFlag);
        }
    }
}
