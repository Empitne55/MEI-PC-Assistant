using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>Отображаемая карточка программы (пересоздаётся при смене языка).</summary>
public sealed class SoftwareItemViewModel
{
    public SoftwareItemViewModel(SoftwareCatalogItem item)
    {
        Item = item;
        var L = LocalizationManager.Instance;
        Name = item.GetLocalizedName(L.CurrentLanguage);
        Description = item.GetLocalizedDescription(L.CurrentLanguage);
        Developer = string.IsNullOrWhiteSpace(item.Developer) ? "—" : item.Developer;
        VersionText = string.IsNullOrWhiteSpace(item.Version)
            ? L.Get("Software_VersionUnknown")
            : item.Version;
        SizeText = FormatSize(item.SizeBytes, L);
        CategoryText = L.Get("SoftwareCategory_" + item.Category);
        InstallMethodText = L.Get("Software_Method_" + item.InstallMethod);
        LicenseText = string.IsNullOrWhiteSpace(item.License)
            ? L.Get("Software_LicenseUnknown")
            : item.License;
        CompatibilityText = (item.SupportsWindows10, item.SupportsWindows11) switch
        {
            (true, true) => L.Get("Software_Compat_Win10And11"),
            (true, false) => L.Get("Software_Compat_Win10"),
            (false, true) => L.Get("Software_Compat_Win11"),
            _ => L.Get("Software_Compat_Unsupported")
        };
    }

    public SoftwareCatalogItem Item { get; }
    public string IconGlyph => Item.IconGlyph;
    public string Name { get; }
    public string Description { get; }
    public string Developer { get; }
    public string VersionText { get; }
    public string SizeText { get; }
    public string CategoryText { get; }
    public string InstallMethodText { get; }
    public string LicenseText { get; }
    public string CompatibilityText { get; }
    public string OfficialUrl => Item.OfficialUrl;
    public string RepositoryUrl => Item.RepositoryUrl;
    public string DownloadUrl => Item.DownloadUrl;
    public bool HasRepositoryLinks =>
        !string.IsNullOrWhiteSpace(Item.RepositoryUrl) && !string.IsNullOrWhiteSpace(Item.DownloadUrl);
    public bool ShowStandardOpenSite => !HasRepositoryLinks;
    public string PackageId => Item.PackageId;
    public bool IsWinget => Item.InstallMethod == SoftwareInstallMethod.Winget;
    public bool IsOfficialLink => Item.InstallMethod == SoftwareInstallMethod.OfficialLink;

    private static string FormatSize(long? bytes, LocalizationManager L)
    {
        if (bytes is null || bytes < 0) return L.Get("Software_SizeUnknown");
        const double kb = 1024d;
        const double mb = kb * 1024d;
        const double gb = mb * 1024d;
        if (bytes >= gb) return L.Format("Software_SizeGBFormat", bytes.Value / gb);
        if (bytes >= mb) return L.Format("Software_SizeMBFormat", bytes.Value / mb);
        if (bytes >= kb) return L.Format("Software_SizeKBFormat", bytes.Value / kb);
        return L.Format("Software_SizeBytesFormat", bytes.Value);
    }
}

public sealed class SoftwareCategoryFilter
{
    public SoftwareCategoryFilter(SoftwareCategory? category)
    {
        Category = category;
        Text = category is null
            ? LocalizationManager.Instance.Get("SoftwareCategory_All")
            : LocalizationManager.Instance.Get("SoftwareCategory_" + category.Value);
    }

    public SoftwareCategory? Category { get; }
    public string Text { get; }
}
