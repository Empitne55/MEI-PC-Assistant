using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Models;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class DriverSourceTests
{
    [Fact]
    public void Resolve_maps_gpu_vendors_to_official_pages()
    {
        var nvidia = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "NVIDIA GeForce RTX 4060",
            HardwareIds = new[] { @"PCI\VEN_10DE&DEV_2882&SUBSYS_F3151569&REV_A1" }
        });
        Assert.Equal("NVIDIA", nvidia.Name);
        Assert.Equal("https://www.nvidia.com/Download/index.aspx", nvidia.Url);

        var amd = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "AMD Radeon RX 7800 XT",
            HardwareIds = new[] { @"PCI\VEN_1002&DEV_747E" }
        });
        Assert.Equal("AMD", amd.Name);
        Assert.Equal("https://www.amd.com/en/support", amd.Url);

        var intel = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "Intel(R) UHD Graphics",
            HardwareIds = new[] { @"PCI\VEN_8086&DEV_46A6" }
        });
        Assert.Equal("Intel", intel.Name);
        Assert.Equal("https://www.intel.com/content/www/us/en/download-center/home.html", intel.Url);
    }

    [Fact]
    public void Resolve_maps_oem_by_manufacturer_or_name()
    {
        var asus = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "ASUS PRIME B650M-K",
            Manufacturer = "ASUSTek COMPUTER INC."
        });
        Assert.Equal("ASUS", asus.Name);
        Assert.Equal("https://www.asus.com/support/", asus.Url);

        var msi = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "MSI B650 Tomahawk",
            Manufacturer = "Micro-Star International Co., Ltd."
        });
        Assert.Equal("MSI", msi.Name);
        Assert.Equal("https://www.msi.com/support", msi.Url);

        var dell = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "Dell Wireless 1560",
            Manufacturer = "Dell Inc."
        });
        Assert.Equal("Dell", dell.Name);
        Assert.Equal("https://www.dell.com/support/home/", dell.Url);
    }

    [Fact]
    public void Resolve_falls_back_to_microsoft_update_catalog_with_escaped_hwid()
    {
        var hwid = @"PCI\VEN_1B21&DEV_1166&SUBSYS_10101B21";
        var source = OfficialDriverSources.Resolve(new DeviceInfo
        {
            Name = "ASMedia USB3.1 eXtensible Host Controller",
            HardwareIds = new[] { hwid }
        });

        Assert.Equal("Microsoft Update Catalog", source.Name);
        Assert.StartsWith("https://www.catalog.update.microsoft.com/Search.aspx?q=", source.Url);
        Assert.Contains("PCI%5CVEN_1B21%26DEV_1166%26SUBSYS_10101B21", source.Url);
    }

    [Fact]
    public void BuildUpdateCatalogUrl_handles_empty_hardware_id()
    {
        Assert.Equal(
            "https://www.catalog.update.microsoft.com/Search.aspx?q=",
            OfficialDriverSources.BuildUpdateCatalogUrl("   "));
    }
}
