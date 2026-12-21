using MeiPcAssistant.Core.Devices;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Recommendations;
using MeiPcAssistant.Infrastructure.Reports;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class DeviceTests
{
    [Fact]
    public void Classify_maps_known_device_classes_and_names()
    {
        Assert.Equal(DeviceCategory.Graphics,
            DeviceClassifier.Classify("Display", "NVIDIA GeForce RTX 4060"));
        Assert.Equal(DeviceCategory.Ethernet,
            DeviceClassifier.Classify("Net", "Realtek Gaming 2.5GbE Family Controller"));
        Assert.Equal(DeviceCategory.Wifi,
            DeviceClassifier.Classify("Net", "Intel(R) Wi-Fi 6 AX200 160MHz"));
        Assert.Equal(DeviceCategory.Bluetooth,
            DeviceClassifier.Classify("Bluetooth", "Intel(R) Wireless Bluetooth(R)"));
        Assert.Equal(DeviceCategory.Audio,
            DeviceClassifier.Classify("MEDIA", "Realtek High Definition Audio"));
        Assert.Equal(DeviceCategory.Usb,
            DeviceClassifier.Classify("USB", "USB Composite Device"));
        Assert.Equal(DeviceCategory.Input,
            DeviceClassifier.Classify("HIDClass", "HID-compliant mouse"));
        Assert.Equal(DeviceCategory.Printer,
            DeviceClassifier.Classify("Printer", "Microsoft Print to PDF"));
        Assert.Equal(DeviceCategory.Processor,
            DeviceClassifier.Classify("Processor", "AMD Ryzen 5 8400F"));
        Assert.Equal(DeviceCategory.Storage,
            DeviceClassifier.Classify("DiskDrive", "NVMe SSD"));
        Assert.Equal(DeviceCategory.Chipset,
            DeviceClassifier.Classify("System", "ACPI x64-based PC"));
        Assert.Equal(DeviceCategory.Other,
            DeviceClassifier.Classify("Unknown", "Something"));
    }

    [Fact]
    public void CleanDisplayName_strips_inf_wrapper_and_keeps_plain_text()
    {
        Assert.Equal("NVIDIA GeForce RTX 4060",
            DeviceClassifier.CleanDisplayName("@oem17.inf,%nvidia_dev.2882%;NVIDIA GeForce RTX 4060"));
        Assert.Equal("NVIDIA", DeviceClassifier.CleanDisplayName("@oem17.inf,%nvidia_a%;NVIDIA"));
        Assert.Equal("Realtek High Definition Audio",
            DeviceClassifier.CleanDisplayName("Realtek High Definition Audio"));
        Assert.Equal("", DeviceClassifier.CleanDisplayName(""));
    }

    [Fact]
    public void NormalizeDriverDate_returns_iso_date()
    {
        Assert.Equal("2026-11-28", DeviceClassifier.NormalizeDriverDate("11-28-2026"));
        Assert.Equal("2026-11-28", DeviceClassifier.NormalizeDriverDate("28.11.2026"));
        Assert.Equal("2026-11-28", DeviceClassifier.NormalizeDriverDate("2026-11-28"));
        Assert.Equal("", DeviceClassifier.NormalizeDriverDate(""));
    }

    [Fact]
    public void Report_and_recommendations_include_device_inventory()
    {
        var manager = LocalizationManager.Instance;
        var original = manager.CurrentLanguage;
        manager.Initialize(LocalizationManager.English);
        try
        {
            var result = new ScanResult();
            result.Hardware.Devices.Add(new DeviceInfo
            {
                Name = "Test Device",
                DeviceClass = "Display",
                Category = DeviceCategory.Graphics,
                Manufacturer = "TestCo",
                DriverVersion = "1.2.3",
                DriverDate = "2026-01-01",
                DriverProvider = "TestCo",
                HardwareIds = new[] { "PCI\\TEST" },
                ProblemCode = 28
            });

            var report = new ReportService().BuildMarkdown(result);
            Assert.Contains("Test Device", report);
            Assert.Contains("Graphics adapter", report);
            Assert.Contains("problem code 28", report);

            var findings = new RecommendationService().Analyze(result);
            Assert.Contains(findings, f => f.Category == "Device" && f.Title.Contains("Test Device"));
        }
        finally
        {
            manager.Initialize(original);
        }
    }
}
