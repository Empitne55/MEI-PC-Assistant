using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Infrastructure.Drivers;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class DriverInstallRulesTests
{
    [Fact]
    public void NormalizeHardwareIds_accepts_wildcard_ids_and_removes_duplicates()
    {
        var ids = DriverInstallRules.NormalizeHardwareIds(
            @" *AMDIF031 ,PCI\VEN_1022&DEV_14E0, *amdif031 ");

        Assert.Equal(2, ids.Count);
        Assert.Contains("*AMDIF031", ids);
        Assert.Contains(@"PCI\VEN_1022&DEV_14E0", ids);
        Assert.True(DriverInstallRules.IsValidHardwareIdList(ids));
    }

    [Fact]
    public void IsValidHardwareIdList_rejects_empty_invalid_and_oversized_lists()
    {
        Assert.False(DriverInstallRules.IsValidHardwareIdList(Array.Empty<string>()));
        Assert.False(DriverInstallRules.IsValidHardwareIdList(new[] { "PCI\\VEN_1022&DEV_14E0;BAD" }));
        Assert.False(DriverInstallRules.IsValidHardwareIdList(
            Enumerable.Range(0, 65).Select(i => $"PCI\\VEN_1022&DEV_{i:X4}").ToList()));
    }

    [Theory]
    [InlineData(259, "Добавленные пакеты драйверов: 0", true)]
    [InlineData(259, "Установлена актуальная версия пакета драйвера на устройстве", true)]
    [InlineData(259, "Added driver packages:  0", true)]
    [InlineData(259, "The driver package is already installed", true)]
    [InlineData(259, "The specified driver is not installed", false)]
    [InlineData(1, "up-to-date", false)]
    public void IsPnputilAlreadyUpToDate_understands_localized_output(int exitCode, string output, bool expected)
    {
        Assert.Equal(expected, DriverInstallRules.IsPnputilAlreadyUpToDate(exitCode, output));
    }

    [Fact]
    public void SelectHighestVersion_uses_matching_amd_chipset_entry()
    {
        var entries = new (string Name, string Version)[]
        {
            ("AMD Chipset Software", "8.11.26.148"),
            ("AMD Chipset Software", "8.09.10.2141"),
            ("Realtek Ethernet Controller Driver", "1125.31.50.603"),
            ("AMD Chipset Software", "not-a-version")
        };

        var selected = InstalledDriverSoftware.SelectHighestVersion(
            entries,
            new[] { "AMD Chipset Software", "AMD Chipset Drivers" });

        Assert.Equal("8.11.26.148", selected);
    }
}
