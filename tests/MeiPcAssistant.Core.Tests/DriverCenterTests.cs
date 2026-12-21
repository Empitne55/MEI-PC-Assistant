using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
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

    private const string AmdPage = "https://www.amd.com/en/support/downloads/drivers.html/chipsets/am5/b650.html";

    [Fact]
    public void Download_referer_is_sent_only_for_official_amd_page()
    {
        var amd = new DriverCandidate { SourceId = "amd", InfoUrl = AmdPage };
        Assert.Equal(new Uri(AmdPage), DriverCenterService.ResolveDownloadReferer(amd));

        Assert.Null(DriverCenterService.ResolveDownloadReferer(new DriverCandidate
        {
            SourceId = "amd",
            InfoUrl = "https://example.com/amd-driver.html"
        }));
        Assert.Null(DriverCenterService.ResolveDownloadReferer(new DriverCandidate
        {
            SourceId = "amd",
            InfoUrl = "http://www.amd.com/en/support/downloads/drivers.html"
        }));
        Assert.Null(DriverCenterService.ResolveDownloadReferer(new DriverCandidate
        {
            SourceId = "nvidia",
            InfoUrl = AmdPage
        }));
    }

    [Fact]
    public async Task Amd_download_request_contains_referer()
    {
        var handler = new StubHandler(() => BinaryResponse("fake-amd-driver"));
        var service = CreateDownloadService(handler);
        var candidate = new DriverCandidate
        {
            Id = "amd:test",
            SourceId = "amd",
            Title = "AMD chipset test",
            PackageKind = DriverPackageKind.Inf,
            DownloadUrl = "https://drivers.amd.com/drivers/amd_chipset_software_test.exe",
            InfoUrl = AmdPage
        };
        var oldData = AppPaths.DataDirectory;
        var temp = Path.Combine(AppContext.BaseDirectory, "test-temp", Guid.NewGuid().ToString("N"));
        AppPaths.SetDataDirectory(temp);
        try
        {
            var result = await service.DownloadAsync(candidate);
            Assert.True(result.Success, result.Error);
            Assert.Equal(new Uri(AmdPage), Assert.Single(handler.Referrers));
        }
        finally
        {
            AppPaths.SetDataDirectory(oldData);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    [Fact]
    public async Task Html_response_is_rejected_instead_of_saved_as_driver()
    {
        var handler = new StubHandler(() =>
        {
            var content = new StringContent("<html>blocked</html>", Encoding.UTF8, "text/html");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        var service = CreateDownloadService(handler);
        var candidate = new DriverCandidate
        {
            Id = "amd:html-test",
            SourceId = "amd",
            Title = "HTML guard test",
            PackageKind = DriverPackageKind.Inf,
            DownloadUrl = "https://drivers.amd.com/drivers/package.exe",
            InfoUrl = AmdPage
        };
        var oldData = AppPaths.DataDirectory;
        var temp = Path.Combine(AppContext.BaseDirectory, "test-temp", Guid.NewGuid().ToString("N"));
        AppPaths.SetDataDirectory(temp);
        try
        {
            var result = await service.DownloadAsync(candidate);
            Assert.False(result.Success);
            Assert.NotEqual("", result.Error);
        }
        finally
        {
            AppPaths.SetDataDirectory(oldData);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    private static DriverCenterService CreateDownloadService(HttpMessageHandler handler)
        => new(
            Array.Empty<IDriverSource>(),
            new UnusedDriverUpdates(),
            new UnusedElevation(),
            new UnusedDatabase(),
            Serilog.Log.Logger,
            new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan });

    private static HttpResponseMessage BinaryResponse(string text)
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> _response;

        public StubHandler(Func<HttpResponseMessage> response) => _response = response;

        public List<Uri?> Referrers { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Referrers.Add(request.Headers.Referrer);
            return Task.FromResult(_response());
        }
    }

    private sealed class UnusedDriverUpdates : IDriverUpdateService
    {
        public Task<DriverUpdateScanResult> CheckWindowsUpdateAsync(CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<DriverInstallResult> InstallDriversAsync(IReadOnlyCollection<string> updateIds, CancellationToken ct = default)
            => throw new NotImplementedException();
    }

    private sealed class UnusedElevation : IElevationService
    {
        public Task<bool> RunElevatedAsync(string[] arguments, CancellationToken ct = default)
            => throw new NotImplementedException();
    }

    private sealed class UnusedDatabase : IAppDatabase
    {
        public void Dispose() { }
        public void Initialize() { }
        public Task<long> AddHistoryAsync(ScanResult result, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<HistoryRecord>> GetHistoryAsync(int limit = 100, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<long> AddAppliedChangeAsync(AppliedChange change, CancellationToken ct = default) => throw new NotImplementedException();
        public Task MarkAppliedChangeRevertedAsync(long id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<AppliedChange>> GetAppliedChangesAsync(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<AppliedChange?> GetLatestAppliedChangeAsync(string changeKey, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<long> AddDriverOperationAsync(DriverOperationRecord record, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<DriverOperationRecord>> GetDriverOperationsAsync(int limit = 200, CancellationToken ct = default) => throw new NotImplementedException();
    }
}
