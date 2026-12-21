namespace MeiGamingOptimizer.Core.Models;

public sealed class WindowsInfo
{
    public string Caption { get; set; } = "";
    public string Version { get; set; } = "";
    public string BuildNumber { get; set; } = "";
    public string OsArchitecture { get; set; } = "";
    public string SystemManufacturer { get; set; } = "";
    public string SystemModel { get; set; } = "";
    public string ComputerName { get; set; } = "";
    public string UserName { get; set; } = "";
    public string? InstallDate { get; set; }
    public ulong TotalPhysicalMemoryBytes { get; set; }
    public int ProcessCount { get; set; }
    public List<UpdateInfo> RecentUpdates { get; } = new();
    public List<ServiceInfo> Services { get; } = new();

    // null = не удалось определить (честно, без выдумывания)
    public bool? DefenderEnabled { get; set; }
    public bool? VbsEnabled { get; set; }
    public bool? HvciEnabled { get; set; }
    public bool? GameModeEnabled { get; set; }
    public bool? HagsEnabled { get; set; }
    public bool? TrimEnabled { get; set; }
    public string PowerPlanName { get; set; } = "";
    public string PowerPlanGuid { get; set; } = "";
}

public sealed class UpdateInfo
{
    public string HotFixId { get; init; } = "";
    public string Description { get; init; } = "";
    public string? InstalledOn { get; init; }
}

public sealed class ServiceInfo
{
    public string Name { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string State { get; init; } = "";
    public string StartMode { get; init; } = "";
}
