using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Diagnostics;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Optimization;
using Serilog;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class OptimizationCatalogTests
{
    private static readonly ILogger Log = new LoggerConfiguration().CreateLogger();

    public OptimizationCatalogTests()
        => LocalizationManager.Instance.SetLanguage(LocalizationManager.English);

    [Fact]
    public void Catalog_has_grouped_tweaks_and_applicability_flags()
    {
        var catalog = RegistryTweakCatalog.All;

        Assert.True(catalog.Count >= 17);
        Assert.Contains(catalog, t => t.Group == TweakGroup.AdsAndRecommendations);
        Assert.Contains(catalog, t => t.Group == TweakGroup.Privacy);
        Assert.Contains(catalog, t => t.Group == TweakGroup.Copilot);
        Assert.Contains(catalog, t => t.Group == TweakGroup.BackgroundApps);
        Assert.All(catalog, t => Assert.False(string.IsNullOrWhiteSpace(t.Title)));
        Assert.Contains(catalog, t => t.Id == "disable_copilot_button" && t.Windows11Only);
        Assert.Contains(catalog, t => t.Id == "disable_start_recommendations" && t.Windows11Only);
        Assert.Contains(catalog, t =>
            t.Id == "disable_background_apps" && t.Category == TweakCategory.Individual);
        Assert.DoesNotContain(catalog, t => t.Category == TweakCategory.Dangerous);
    }

    [Fact]
    public void Catalog_does_not_touch_protected_security_or_network_keys()
    {
        var protectedTerms = new[]
        {
            "defender", "firewall", "windowsupdate", "dnscache", "dhcp", "wuauserv", "sysmain"
        };

        foreach (var tweak in RegistryTweakCatalog.All)
        {
            var combined = $"{tweak.RegistryPath}\\{tweak.ValueName}".ToLowerInvariant();
            foreach (var term in protectedTerms)
                Assert.DoesNotContain(term, combined);
        }
    }

    [Fact]
    public void Windows11_only_tweak_is_not_applicable_on_windows10()
    {
        var backup = new FakeBackupService();
        var svc = NewService(backup, 19045);

        var state = Assert.Single(svc.GetStatesAsync().GetAwaiter().GetResult());
        Assert.False(state.IsApplicable);
        Assert.True(state.IsNotApplicable);

        var apply = svc.ApplyAsync("win11").GetAwaiter().GetResult();
        Assert.False(apply.Success);
        Assert.Equal(
            LocalizationManager.Instance.Get("Opt_NotApplicableOnThisWindows"),
            apply.Message);
        Assert.Equal(0, backup.Records);

        var group = svc.ApplyGroupAsync(new[] { "win11" }).GetAwaiter().GetResult();
        Assert.True(group.Success);
        Assert.Equal(
            LocalizationManager.Instance.Format("Tweak_GroupAppliedWithSkippedTotal", 0, 1, 1),
            group.Message);
        Assert.Equal(0, backup.Records);
    }

    [Fact]
    public void Windows11_only_tweak_is_applicable_on_windows11()
    {
        var svc = NewService(new FakeBackupService(), 22631);
        var state = Assert.Single(svc.GetStatesAsync().GetAwaiter().GetResult());
        Assert.True(state.IsApplicable);
        Assert.False(state.IsNotApplicable);
    }

    private static RegistryTweakService NewService(FakeBackupService backup, int build)
    {
        var def = new TweakDefinition
        {
            Id = "win11",
            Title = "Win11 test",
            Description = "test",
            Category = TweakCategory.Safe,
            Group = TweakGroup.Copilot,
            Windows11Only = true,
            RegistryRoot = "HKCU",
            RegistryPath = @"Software\MeiPcAssistant\Tests\Noop",
            ValueName = "value",
            ValueKind = "DWord",
            RecommendedValue = 0
        };
        return new RegistryTweakService(
            backup, new FakeElevationService(), Log, new[] { def }, windowsBuild: () => build);
    }

    private sealed class FakeElevationService : IElevationService
    {
        public Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default)
            => Task.FromResult(false);
    }

    private sealed class FakeBackupService : IBackupService
    {
        public int Records { get; private set; }

        public Task<OperationResult> RecordAsync(AppliedChange change, CancellationToken ct = default)
        {
            Records++;
            return Task.FromResult(OperationResult.Ok("saved", verified: true));
        }

        public Task<OperationResult> MarkRevertedAsync(long changeId, CancellationToken ct = default)
            => Task.FromResult(OperationResult.Ok("reverted", verified: true));

        public Task<IReadOnlyList<AppliedChange>> GetAppliedAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AppliedChange>>(Array.Empty<AppliedChange>());

        public Task<AppliedChange?> GetLatestForAsync(string changeKey, CancellationToken ct = default)
            => Task.FromResult<AppliedChange?>(null);
    }
}
