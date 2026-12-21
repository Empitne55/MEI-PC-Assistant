using MeiPcAssistant.Core.Devices;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Models;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class DriverMatcherTests
{
    private static DeviceInfo Device(
        uint problem = 0,
        string name = "Realtek High Definition Audio",
        string manufacturer = "Realtek",
        string categoryClass = "MEDIA",
        string driverVersion = "1.0.0",
        params string[] hardwareIds)
        => new()
        {
            Name = name,
            Manufacturer = manufacturer,
            DeviceClass = categoryClass,
            Category = DeviceClassifier.Classify(categoryClass, name),
            DriverVersion = problem == 28 ? "" : driverVersion,
            ProblemCode = problem,
            HardwareIds = hardwareIds
        };

    [Fact]
    public void IsMissingDriver_detects_missing_and_reinstall_codes()
    {
        Assert.True(DriverMatcher.IsMissingDriver(Device(28)));
        Assert.True(DriverMatcher.IsMissingDriver(Device(18)));
        Assert.True(DriverMatcher.IsMissingDriver(Device(10, name: "Audio device", driverVersion: "")));
        Assert.False(DriverMatcher.IsMissingDriver(Device(0)));
        Assert.False(DriverMatcher.IsMissingDriver(new DeviceInfo { ProblemCode = 0 }));
    }

    [Fact]
    public void FindBestUpdate_matches_by_hardware_id()
    {
        var device = Device(28, hardwareIds: @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897");
        var update = new DriverUpdateInfo
        {
            Title = "Realtek - MEDIA - 6.0.9",
            HardwareIds = { @"hdaudio\func_01&ven_10ec&dev_0897" }
        };

        Assert.Same(update, DriverMatcher.FindBestUpdate(device, new[] { update }));
    }

    [Fact]
    public void FindBestUpdate_matches_compatible_id()
    {
        var device = new DeviceInfo
        {
            Name = "PCI Device",
            DeviceClass = "Net",
            Category = DeviceCategory.Ethernet,
            HardwareIds = new[] { @"PCI\VEN_10EC&DEV_8168" },
            CompatibleIds = new[] { @"PCI\VEN_10EC&CC_0200" },
            ProblemCode = 28
        };
        var update = new DriverUpdateInfo
        {
            Title = "Realtek PCIe GbE",
            HardwareIds = { @"PCI\VEN_10EC&CC_0200" }
        };

        Assert.Same(update, DriverMatcher.FindBestUpdate(device, new[] { update }));
    }

    [Fact]
    public void FindBestUpdate_prefers_hardware_id_match_over_text_fallback()
    {
        var device = Device(28, hardwareIds: @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897");
        var textMatch = new DriverUpdateInfo
        {
            Title = "Realtek audio update"
        };
        var hwMatch = new DriverUpdateInfo
        {
            Title = "Realtek - MEDIA - old",
            HardwareIds = { @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897" }
        };

        Assert.Same(hwMatch, DriverMatcher.FindBestUpdate(device, new[] { textMatch, hwMatch }));
    }

    [Fact]
    public void FindBestUpdate_does_not_match_generic_text_only_updates()
    {
        var device = Device(28, name: "USB Composite Device", manufacturer: "Generic");
        var update = new DriverUpdateInfo
        {
            Title = "Generic USB Composite Device update",
            DriverClass = "USB"
        };

        Assert.Null(DriverMatcher.FindBestUpdate(device, new[] { update }));
    }

    [Fact]
    public void FindBestUpdate_text_fallback_requires_same_category_and_vendor()
    {
        var device = Device(28);
        var wrongCategory = new DriverUpdateInfo
        {
            Title = "Realtek - Net - driver",
            DriverClass = "Net"
        };
        var matching = new DriverUpdateInfo
        {
            Title = "Realtek - MEDIA - driver",
            DriverClass = "MEDIA"
        };

        Assert.Null(DriverMatcher.FindBestUpdate(device, new[] { wrongCategory }));
        Assert.Same(matching, DriverMatcher.FindBestUpdate(device, new[] { matching }));
    }
}
