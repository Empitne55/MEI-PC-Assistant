using MeiPcAssistant.Core.Devices;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

public sealed class DriverUpdateItemViewModel
{
    public DriverUpdateItemViewModel(DriverUpdateInfo update)
    {
        Update = update;
        var L = LocalizationManager.Instance;
        Title = string.IsNullOrWhiteSpace(update.Title) ? "—" : update.Title;

        var category = DeviceClassifier.Classify(update.DriverClass, update.Model);
        var categoryText = L.Get("DeviceCategory_" + category);
        var manufacturer = string.IsNullOrWhiteSpace(update.Manufacturer) ? "—" : update.Manufacturer;
        var model = string.IsNullOrWhiteSpace(update.Model) ? "—" : update.Model;
        var date = update.DriverDate?.ToString("yyyy-MM-dd") ?? L.Get("Drivers_UnknownValue");
        var hwid = string.IsNullOrWhiteSpace(update.HardwareIdText) ? "—" : update.HardwareIdText;

        Summary = L.Format("Drivers_CandidateSummary", categoryText, manufacturer, model, date, hwid);
    }

    public string Title { get; }
    public string Summary { get; }
    public DriverUpdateInfo Update { get; }
    public bool CanInstall => !string.IsNullOrWhiteSpace(Update.UpdateId);
}
