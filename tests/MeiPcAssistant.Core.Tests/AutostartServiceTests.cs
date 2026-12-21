using MeiPcAssistant.Core.Autostart;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Autostart;
using Microsoft.Win32;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class AutostartServiceTests
{
    public AutostartServiceTests() => LocalizationManager.Instance.SetLanguage(LocalizationManager.Russian);

    private sealed class FakeElevation : IElevationService
    {
        public Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default)
            => Task.FromResult(true);
    }

    [Fact]
    public async Task SetEnabledAsync_writes_and_verifies_user_startup_approval_record()
    {
        var testPath = @"Software\MeiPcAssistant\Tests\StartupApproval\" + Guid.NewGuid().ToString("N");
        try
        {
            using (Registry.CurrentUser.CreateSubKey(testPath, true)) { }
        }
        catch (Exception ex)
        {
            throw new TestSkippedException("HKCU недоступен для записи: " + ex.Message);
        }

        try
        {
            var service = new AutostartService(new FakeElevation());
            var entry = new AutostartEntry
            {
                Name = "Test startup entry",
                Command = "test.exe",
                Location = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run",
                Source = AutostartSource.Registry,
                ApprovalHive = "HKCU",
                ApprovalPath = testPath,
                ApprovalValueName = "FakeValue",
                IsPerUser = true,
                RequiresElevation = false
            };

            var disabled = await service.SetEnabledAsync(entry, false);

            Assert.True(disabled.Success);
            Assert.True(disabled.Verified);
            using (var key = Registry.CurrentUser.OpenSubKey(testPath, false))
            {
                var raw = key?.GetValue("FakeValue") as byte[];
                Assert.NotNull(raw);
                Assert.False(StartupApproval.IsEnabled(raw));
            }

            var enabled = await service.SetEnabledAsync(entry, true);

            Assert.True(enabled.Success);
            Assert.True(enabled.Verified);
            using (var key = Registry.CurrentUser.OpenSubKey(testPath, false))
            {
                var raw = key?.GetValue("FakeValue") as byte[];
                Assert.NotNull(raw);
                Assert.True(StartupApproval.IsEnabled(raw));
            }

            var testDisabled = await service.SetEnabledAsync(
                new AutostartEntry
                {
                    Name = "Test startup entry",
                    Source = AutostartSource.Registry,
                    ApprovalHive = "HKCU",
                    ApprovalPath = testPath,
                    ApprovalValueName = "FakeValue"
                },
                false);
            Assert.True(testDisabled.Success);
            Assert.True(testDisabled.Verified);
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKeyTree(testPath, false); } catch { }
        }
    }

    [Fact]
    public async Task SetEnabledAsync_rejects_entry_without_approval_metadata()
    {
        var service = new AutostartService(new FakeElevation());
        var result = await service.SetEnabledAsync(new AutostartEntry { Name = "No metadata" }, false);

        Assert.False(result.Success);
        Assert.False(result.Verified);
    }
}
