using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Drivers;
using MeiPcAssistant.Infrastructure.Windows;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class DriverCenterTests
{
    [Fact]
    public void Download_progress_percent_is_bounded()
    {
        Assert.Equal(50, new DriverDownloadProgress { BytesReceived = 50, TotalBytes = 100 }.Percent);
        Assert.Equal(100, new DriverDownloadProgress { BytesReceived = 120, TotalBytes = 100 }.Percent);
        Assert.Equal(0, new DriverDownloadProgress { BytesReceived = 0, TotalBytes = 100 }.Percent);
        Assert.Null(new DriverDownloadProgress { BytesReceived = 10, TotalBytes = 0 }.Percent);
        Assert.Null(new DriverDownloadProgress { BytesReceived = 10, TotalBytes = null }.Percent);
    }

    [Fact]
    public void Failed_source_count_ignores_empty_and_successful_sources()
    {
        var result = new DriverSearchResult
        {
            Sources = new[]
            {
                new DriverSourceSearchResult { SourceId = "wua", State = DriverSourceState.NoResults },
                new DriverSourceSearchResult { SourceId = "nvidia", State = DriverSourceState.Ok },
                new DriverSourceSearchResult { SourceId = "amd", State = DriverSourceState.Error },
                new DriverSourceSearchResult { SourceId = "asus", State = DriverSourceState.Unsupported }
            }
        };

        Assert.Equal(1, result.FailedSourceCount);
    }

    [Theory]
    [InlineData("NVIDIA", "CN=NVIDIA Corporation, O=NVIDIA Corporation", true)]
    [InlineData("Advanced Micro Devices", "CN=Advanced Micro Devices, Inc.", true)]
    [InlineData("AMD", "CN=Advanced Micro Devices, Inc.", true)]
    [InlineData("ASUS", "CN=ASUSTeK Computer Inc.", true)]
    [InlineData("Realtek", "CN=Realtek Semiconductor Corp.", true)]
    [InlineData("NVIDIA", "CN=Realtek Semiconductor Corp.", false)]
    [InlineData("", "CN=NVIDIA Corporation", false)]
    [InlineData("NVIDIA", null, false)]
    public void Publisher_matching_supports_known_aliases(string expected, string? signer, bool matches)
    {
        Assert.Equal(matches, AuthenticodeInspector.PublisherMatches(expected, signer));
    }

    [Fact]
    public void Whql_catalog_publisher_is_accepted_only_for_catalog_checks()
    {
        const string whql = "CN=Microsoft Windows Hardware Compatibility Publisher, O=Microsoft Corporation";
        Assert.True(AuthenticodeInspector.PublisherMatches("Realtek", whql, allowWhqlPublisher: true));
        Assert.False(AuthenticodeInspector.PublisherMatches("Realtek", whql));
        Assert.False(AuthenticodeInspector.PublisherMatches("NVIDIA", whql));
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4060", "GeForce RTX 4060")]
    [InlineData("AMD Radeon RX 7800 XT", "RX 7800 XT")]
    [InlineData("GeForce RTX 4060 (Laptop GPU)", "GeForce RTX 4060")]
    [InlineData("  NVIDIA GeForce RTX 4060 Ti  ", "GeForce RTX 4060 Ti")]
    public void Gpu_names_are_normalized_for_product_lookup(string input, string expected)
    {
        Assert.Equal(expected, DriverParsing.NormalizeGpuName(input));
    }

    [Fact]
    public void Version_comparison_handles_numeric_and_unknown_versions()
    {
        Assert.False(DriverParsing.IsVersionNewer("621.47", "621.47"));
        Assert.True(DriverParsing.IsVersionNewer("621.46", "621.47"));
        Assert.False(DriverParsing.IsVersionNewer("621.48", "621.47"));
        Assert.True(DriverParsing.IsVersionNewer(null, "621.47"));
        Assert.False(DriverParsing.IsVersionNewer("621.47", ""));
        Assert.False(DriverParsing.IsVersionNewer("32.0.16.2147", "32.0.16.2147"));
    }

    [Fact]
    public void Driver_size_and_release_date_are_parsed()
    {
        var oneGb = DriverParsing.ParseSizeBytes("1.04 GB");
        Assert.InRange(oneGb, 1_100_000_000L, 1_120_000_000L);
        Assert.Equal((long)Math.Round(7.59 * 1024 * 1024), DriverParsing.ParseSizeBytes("7.59 MB"));
        Assert.Equal(0, DriverParsing.ParseSizeBytes("unknown"));
        Assert.True(DriverParsing.TryParseReleaseDate("2026/12/01", out var date));
        Assert.Equal(new DateTime(2026, 12, 1), date);
    }
}
