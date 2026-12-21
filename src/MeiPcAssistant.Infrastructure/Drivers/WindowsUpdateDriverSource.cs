using System.Net;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Drivers;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>Адаптер штатного Windows Update. Поиск и установка выполняются существующим сервисом WUA.</summary>
public sealed class WindowsUpdateDriverSource : IDriverSource
{
    private readonly IDriverUpdateService _updateService;

    public WindowsUpdateDriverSource(IDriverUpdateService updateService) => _updateService = updateService;

    public string Id => "windows-update";
    public string DisplayName => "Windows Update";

    public async Task<DriverSourceSearchResult> SearchAsync(DriverSearchContext context, CancellationToken ct = default)
    {
        var scan = await _updateService.CheckWindowsUpdateAsync(ct).ConfigureAwait(false);
        if (!scan.Succeeded)
        {
            return new DriverSourceSearchResult
            {
                SourceId = Id,
                SourceName = DisplayName,
                State = DriverSourceState.Error,
                Message = scan.Error
            };
        }

        var candidates = new List<DriverCandidate>();
        foreach (var update in scan.Updates)
        {
            var matchedDevice = context.Devices.FirstOrDefault(d => DriverMatcher.IsCompatibleUpdate(d, update));
            var exact = matchedDevice is not null && update.HardwareIds.Any(id =>
                matchedDevice.HardwareIds.Any(h => string.Equals(h, id, StringComparison.OrdinalIgnoreCase)));

            candidates.Add(new DriverCandidate
            {
                Id = "wua:" + update.UpdateId,
                SourceId = Id,
                SourceName = DisplayName,
                Title = update.Title,
                DeviceName = matchedDevice?.Name ?? update.Model,
                DeviceInstanceId = matchedDevice?.InstanceId ?? "",
                DeviceCategory = matchedDevice?.Category.ToString() ?? update.DriverClass,
                DeviceManufacturer = matchedDevice?.Manufacturer ?? update.Manufacturer,
                CurrentVersion = matchedDevice?.DriverVersion ?? "",
                AvailableVersion = update.DriverDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                ReleaseDate = update.DriverDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                Manufacturer = update.Provider,
                Model = update.Model,
                PackageKind = DriverPackageKind.WindowsUpdate,
                UpdateId = update.UpdateId,
                InfoUrl = "ms-settings:windowsupdate",
                SizeBytes = update.SizeBytes,
                Compatibility = exact ? DriverCompatibility.ExactHardwareId : DriverCompatibility.Unverified,
                CompatibilityReason = exact
                    ? LocalizationManager.Instance.Get("Drivers_Compat_ExactHardwareId")
                    : LocalizationManager.Instance.Get("Drivers_Compat_NoHardwareMatch"),
                IsInstallable = exact,
                HardwareIds = matchedDevice?.HardwareIds ?? Array.Empty<string>()
            });
        }

        return new DriverSourceSearchResult
        {
            SourceId = Id,
            SourceName = DisplayName,
            State = candidates.Count == 0 ? DriverSourceState.NoResults : DriverSourceState.Ok,
            Message = candidates.Count == 0
                ? LocalizationManager.Instance.Get("Drivers_NoUpdatesFound")
                : LocalizationManager.Instance.Format("Drivers_UpdatesFound", candidates.Count),
            Candidates = candidates
        };
    }
}
