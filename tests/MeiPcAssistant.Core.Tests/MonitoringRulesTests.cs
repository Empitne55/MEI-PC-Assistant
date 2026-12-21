using System.Globalization;
using MeiPcAssistant.Core.Monitoring;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class MonitoringRulesTests
{
    [Theory]
    [InlineData("Cpu", SensorCategory.Cpu)]
    [InlineData("GpuNvidia", SensorCategory.Gpu)]
    [InlineData("GpuAmd", SensorCategory.Gpu)]
    [InlineData("Memory", SensorCategory.Memory)]
    [InlineData("Storage", SensorCategory.Storage)]
    [InlineData("Network", SensorCategory.Network)]
    [InlineData("Motherboard", SensorCategory.Other)]
    [InlineData("", SensorCategory.Other)]
    [InlineData(null, SensorCategory.Other)]
    public void Hardware_type_is_classified_without_guessing(string? hardwareType, SensorCategory expected)
    {
        Assert.Equal(expected, MonitoringRules.Classify(hardwareType));
    }

    [Theory]
    [InlineData("CPU QoS", true)]
    [InlineData("WFP LightWeight Filter", true)]
    [InlineData("Bluetooth Device", true)]
    [InlineData("Ethernet", false)]
    [InlineData("Wi-Fi", false)]
    [InlineData(null, false)]
    public void Network_noise_detection_matches_virtual_adapters(string? name, bool expected)
    {
        Assert.Equal(expected, MonitoringRules.IsNetworkNoise(name));
    }

    [Fact]
    public void Missing_number_is_reported_as_dash_not_as_zero()
    {
        Assert.Equal(MonitoringRules.MissingValue, MonitoringRules.FormatNumber(null, "0.0", CultureInfo.InvariantCulture, "°C"));
        Assert.Equal("42.0 °C", MonitoringRules.FormatNumber(42f, "0.0", CultureInfo.InvariantCulture, "°C"));
    }

    [Fact]
    public void Throughput_uses_kilobytes_until_one_mebibyte()
    {
        var culture = CultureInfo.InvariantCulture;

        Assert.Equal("0.5 KB/s", MonitoringRules.FormatThroughput(512, culture, "KB/s", "MB/s"));
        Assert.Equal("1024.0 KB/s", MonitoringRules.FormatThroughput(1024 * 1024 - 1, culture, "KB/s", "MB/s"));
        Assert.Equal("1.00 MB/s", MonitoringRules.FormatThroughput(1024 * 1024, culture, "KB/s", "MB/s"));
        Assert.Equal("2.50 MB/s", MonitoringRules.FormatThroughput(2.5 * 1024 * 1024, culture, "KB/s", "MB/s"));
    }

    [Fact]
    public void Throughput_never_reports_negative_values()
    {
        var text = MonitoringRules.FormatThroughput(-50, CultureInfo.InvariantCulture, "KB/s", "MB/s");

        Assert.Equal("0.0 KB/s", text);
        Assert.DoesNotContain("-", text);
    }
}
