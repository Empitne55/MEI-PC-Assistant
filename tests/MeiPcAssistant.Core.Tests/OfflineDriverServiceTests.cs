using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MeiPcAssistant.Core;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Infrastructure.Drivers;
using Xunit;

namespace MeiPcAssistant.Core.Tests;

public class OfflineDriverServiceTests
{
    private static readonly JsonSerializerOptions ManifestJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private const string RealtekId = @"PCI\VEN_10EC&DEV_8125&SUBSYS_87071043&REV_05";
    private const string MissingId = @"PCI\VEN_8086&DEV_15E4";

    [Fact]
    public async Task Status_and_scan_match_missing_package_and_current_device()
    {
        var temp = NewTempDir();
        var oldData = AppPaths.DataDirectory;
        AppPaths.SetDataDirectory(Path.Combine(temp, "data"));
        try
        {
            var manifest = BuildManifest(temp, "");
            await WriteManifestAsync(temp, manifest);
            var inventory = new FakeInventory(new[]
            {
                Device("missing", RealtekId, "", 28, DeviceCategory.Ethernet),
                Device("current", RealtekId, "1125.31.50.603", 0, DeviceCategory.Ethernet),
                Device("problem", RealtekId, "1125.31.50.100", 10, DeviceCategory.Ethernet),
                Device("unmatched", MissingId, "", 0, DeviceCategory.Ethernet)
            });
            var center = new FakeCenter();
            var service = new OfflineDriverService(inventory, center, Serilog.Log.Logger, temp);

            var status = await service.GetStatusAsync();
            Assert.True(status.IsAvailable);
            Assert.Equal(1, status.PackageCount);
            Assert.True(status.TotalBytes > 0);
            Assert.Equal(1, status.ExclusionCount);

            var matches = await service.ScanAsync();
            Assert.Equal(3, matches.Count);
            var missing = Assert.Single(matches, m => m.Device.InstanceId == "missing");
            Assert.Equal(OfflineDriverState.Missing, missing.State);
            Assert.True(missing.IsInstallable);
            Assert.Equal("net", missing.Package?.Id);
            Assert.Equal(RealtekId, missing.MatchingHardwareId);

            var current = Assert.Single(matches, m => m.Device.InstanceId == "current");
            Assert.Equal(OfflineDriverState.Current, current.State);
            Assert.False(current.IsInstallable);

            var problem = Assert.Single(matches, m => m.Device.InstanceId == "problem");
            Assert.Equal(OfflineDriverState.ProblemDevice, problem.State);
            Assert.True(problem.IsInstallable);
        }
        finally
        {
            AppPaths.SetDataDirectory(oldData);
            DeleteTemp(temp);
        }
    }

    [Fact]
    public async Task Install_rejects_checksum_mismatch_and_passes_verified_package_to_center()
    {
        var temp = NewTempDir();
        var oldData = AppPaths.DataDirectory;
        var data = Path.Combine(temp, "data");
        AppPaths.SetDataDirectory(data);
        try
        {
            var manifest = BuildManifest(temp, "");
            await WriteManifestAsync(temp, manifest);
            var inventory = new FakeInventory(new[]
            {
                Device("missing", RealtekId, "", 28, DeviceCategory.Ethernet)
            });
            var center = new FakeCenter();
            var service = new OfflineDriverService(inventory, center, Serilog.Log.Logger, temp);
            var match = Assert.Single(await service.ScanAsync());

            var bad = await service.InstallAsync(new OfflineDriverMatch
            {
                Device = match.Device,
                Package = CopyWithHash(match.Package!, new string('0', 64)),
                State = match.State,
                MatchingHardwareId = match.MatchingHardwareId,
                IsInstallable = match.IsInstallable
            });
            Assert.False(bad.Succeeded);
            Assert.Equal(0, center.InstallCalls);

            var good = await service.InstallAsync(match);
            Assert.True(good.Succeeded);
            Assert.Equal(1, center.InstallCalls);
            var candidate = Assert.IsType<DriverCandidate>(center.LastCandidate);
            Assert.Equal("offline", candidate.SourceId);
            Assert.True(candidate.IsInstallable);
            Assert.Contains(RealtekId, candidate.HardwareIds);
            Assert.EndsWith("net.zip", center.LastPackagePath, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(center.LastPackagePath));
            Assert.StartsWith(data, center.LastPackagePath, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            AppPaths.SetDataDirectory(oldData);
            DeleteTemp(temp);
        }
    }

    [Fact]
    public async Task Invalid_manifest_is_reported_without_throwing()
    {
        var temp = NewTempDir();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(temp, "manifest.json"), "{ broken json");
            var service = new OfflineDriverService(new FakeInventory(Array.Empty<DeviceInfo>()), new FakeCenter(),
                Serilog.Log.Logger, temp);
            var status = await service.GetStatusAsync();
            Assert.False(status.IsAvailable);
            Assert.NotEqual("", status.Error);
        }
        finally
        {
            DeleteTemp(temp);
        }
    }

    [Fact]
    public async Task Manifest_rejects_absolute_and_parent_paths()
    {
        var temp = NewTempDir();
        try
        {
            var package = OutOfRootPackage();
            var manifest = new OfflineDriverManifest
            {
                GeneratedAt = DateTimeOffset.Now,
                Packages = new[] { package },
                Excluded = Array.Empty<OfflineDriverExclusion>()
            };
            await WriteManifestAsync(temp, manifest);
            var service = new OfflineDriverService(new FakeInventory(Array.Empty<DeviceInfo>()), new FakeCenter(),
                Serilog.Log.Logger, temp);
            var status = await service.GetStatusAsync();
            Assert.True(status.IsAvailable);
            Assert.Equal(0, status.PackageCount);
        }
        finally
        {
            DeleteTemp(temp);
        }
    }

    private static OfflineDriverManifest BuildManifest(string root, string hashOverride)
    {
        var package = Package(root, "net", Path.Combine("packages", "net.zip"), hashOverride);
        return new OfflineDriverManifest
        {
            SchemaVersion = 1,
            GeneratedAt = DateTimeOffset.Now,
            Description = "test offline bundle",
            Packages = new[] { package },
            Excluded = new[]
            {
                new OfflineDriverExclusion
                {
                    Vendor = "Example",
                    Package = "Restricted Driver",
                    Reason = "License does not allow redistribution.",
                    LicenseUrl = "https://example.com/license",
                    SourceUrl = "https://example.com"
                }
            }
        };
    }

    private static OfflineDriverPackage OutOfRootPackage()
        => new()
        {
            Id = "outside",
            Name = "Path traversal fixture",
            FileName = Path.Combine("..", "outside.zip"),
            PackageKind = DriverPackageKind.ZipInf,
            Sha256 = new string('0', 64)
        };

    private static OfflineDriverPackage Package(string root, string id, string relativePath, string hashOverride = "")
    {
        var path = Path.GetFullPath(Path.Combine(root, relativePath));
        var bytes = Encoding.UTF8.GetBytes("offline-driver-fixture");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        var hash = string.IsNullOrEmpty(hashOverride)
            ? Convert.ToHexString(SHA256.HashData(bytes))
            : hashOverride;
        return new OfflineDriverPackage
        {
            Id = id,
            Name = "Realtek PCIe GbE Family Controller",
            Vendor = "Realtek",
            Version = "1125.31.50.603",
            DriverVersion = "1125.31.50.603",
            Category = "Network",
            PackageKind = DriverPackageKind.ZipInf,
            FileName = relativePath,
            SizeBytes = bytes.Length,
            Sha256 = hash,
            ExpectedPublisher = "Realtek",
            HardwareIds = new[] { RealtekId },
            DeviceCategories = new[] { "Network" },
            License = "Test fixture only",
            SourceUrl = "https://example.com",
            Notes = "Only for automated tests."
        };
    }

    private static OfflineDriverPackage CopyWithHash(OfflineDriverPackage source, string hash)
        => new()
        {
            Id = source.Id,
            Name = source.Name,
            Vendor = source.Vendor,
            Version = source.Version,
            DriverVersion = source.DriverVersion,
            Category = source.Category,
            PackageKind = source.PackageKind,
            FileName = source.FileName,
            SizeBytes = source.SizeBytes,
            Sha256 = hash,
            ExpectedPublisher = source.ExpectedPublisher,
            HardwareIds = source.HardwareIds,
            DeviceCategories = source.DeviceCategories,
            License = source.License,
            SourceUrl = source.SourceUrl,
            Notes = source.Notes
        };

    private static DeviceInfo Device(string id, string hardwareId, string driverVersion, uint problem, DeviceCategory category)
        => new()
        {
            Name = "Test device " + id,
            InstanceId = id,
            Category = category,
            Manufacturer = "Realtek",
            HardwareIds = new[] { hardwareId },
            DriverVersion = driverVersion,
            ProblemCode = problem
        };

    private static Task WriteManifestAsync(string root, OfflineDriverManifest manifest)
        => File.WriteAllTextAsync(Path.Combine(root, "manifest.json"),
            JsonSerializer.Serialize(manifest, ManifestJson));

    private static string NewTempDir()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-temp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteTemp(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, true);
    }

    private sealed class FakeInventory : IDeviceInventoryService
    {
        private readonly IReadOnlyList<DeviceInfo> _devices;

        public FakeInventory(IReadOnlyList<DeviceInfo> devices) => _devices = devices;

        public Task<IReadOnlyList<DeviceInfo>> GetDevicesAsync(CancellationToken ct = default)
            => Task.FromResult(_devices);
    }

    private sealed class FakeCenter : IDriverCenterService
    {
        public int InstallCalls { get; private set; }
        public DriverCandidate? LastCandidate { get; private set; }
        public string LastPackagePath { get; private set; } = "";

        public Task<DriverInstallResult> InstallLocalAsync(
            DriverCandidate candidate,
            string packagePath,
            IProgress<DriverDownloadProgress>? progress = null,
            CancellationToken ct = default,
            Func<DriverInstallResult, CancellationToken, Task<DriverInstallResult>>? verifyAsync = null)
        {
            InstallCalls++;
            LastCandidate = candidate;
            LastPackagePath = packagePath;
            return Task.FromResult(new DriverInstallResult { Succeeded = true });
        }

        public Task<DriverSearchResult> SearchAllAsync(DriverSearchContext context, IProgress<DriverSourceSearchResult>? progress = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<DriverDownloadResult> DownloadAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<DriverInstallResult> InstallAsync(DriverCandidate candidate, IProgress<DriverDownloadProgress>? progress = null, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<IReadOnlyList<DriverOperationRecord>> GetHistoryAsync(int limit = 200, CancellationToken ct = default)
            => throw new NotImplementedException();

        public Task<string> ExportReportAsync(DriverSearchResult result, CancellationToken ct = default)
            => throw new NotImplementedException();
    }
}
