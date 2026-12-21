using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Drivers;

public sealed record DriverSourceInfo(string Name, string Url);

/// <summary>
/// Подбирает официальную страницу производителя или поиск Microsoft Update Catalog.
/// Возвращаемая ссылка — только страница для ручной проверки, а не подтверждённое обновление.
/// </summary>
public static class OfficialDriverSources
{
    private const string NvidiaUrl = "https://www.nvidia.com/Download/index.aspx";
    private const string AmdUrl = "https://www.amd.com/en/support";
    private const string IntelUrl = "https://www.intel.com/content/www/us/en/download-center/home.html";

    public static DriverSourceInfo Resolve(DeviceInfo device)
    {
        var hwid = device.HardwareId ?? "";
        var probe = (hwid + " " + device.Manufacturer + " " + device.Name).ToUpperInvariant();

        if (probe.Contains("VEN_10DE") || probe.Contains("NVIDIA"))
            return new("NVIDIA", NvidiaUrl);
        if (probe.Contains("VEN_1002") || probe.Contains("VEN_1022") || probe.Contains("AMD") ||
            probe.Contains("ADVANCED MICRO"))
            return new("AMD", AmdUrl);
        if (probe.Contains("VEN_8086") || probe.Contains("INTEL"))
            return new("Intel", IntelUrl);
        if (probe.Contains("ASUS") || probe.Contains("ASUSTEK"))
            return new("ASUS", "https://www.asus.com/support/");
        if (probe.Contains("MSI") || probe.Contains("MICRO-STAR"))
            return new("MSI", "https://www.msi.com/support");
        if (probe.Contains("GIGABYTE"))
            return new("Gigabyte", "https://www.gigabyte.com/Support");
        if (probe.Contains("ASROCK"))
            return new("ASRock", "https://www.asrock.com/support/index.asp");
        if (probe.Contains("LENOVO"))
            return new("Lenovo", "https://support.lenovo.com/");
        if (probe.Contains("HEWLETT-PACKARD") || probe.Contains("HP "))
            return new("HP", "https://support.hp.com/");
        if (probe.Contains("DELL"))
            return new("Dell", "https://www.dell.com/support/home/");
        if (probe.Contains("ACER"))
            return new("Acer", "https://www.acer.com/us-en/support");

        return new("Microsoft Update Catalog", BuildUpdateCatalogUrl(hwid));
    }

    public static string BuildUpdateCatalogUrl(string hardwareId)
    {
        var query = string.IsNullOrWhiteSpace(hardwareId) ? "" : hardwareId.Trim();
        return "https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(query);
    }
}
