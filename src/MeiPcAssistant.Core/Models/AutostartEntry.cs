namespace MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Enums;

public sealed class AutostartEntry
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Location { get; init; } = "";
    public AutostartSource Source { get; init; }
    public bool Enabled { get; init; } = true;
    public bool IsPerUser { get; init; }
    public string? Publisher { get; init; }
    public string? Description { get; init; }

    /// <summary>Корень реестра, в котором хранится запись StartupApproved (HKCU или HKLM).</summary>
    public string ApprovalHive { get; init; } = "";

    /// <summary>Путь к ключу StartupApproved, управляющему включением записи.</summary>
    public string ApprovalPath { get; init; } = "";

    /// <summary>Имя значения в ключе StartupApproved.</summary>
    public string ApprovalValueName { get; init; } = "";

    /// <summary>Для изменения требуется повышение прав (запись HKLM/общей папки автозагрузки).</summary>
    public bool RequiresElevation { get; init; }
}
