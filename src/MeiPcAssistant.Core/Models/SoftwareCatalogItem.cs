using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.Core.Models;

/// <summary>Запись каталога программ. Данные носят справочный характер.</summary>
public sealed class SoftwareCatalogItem
{
    public string Id { get; init; } = "";
    public string NameRu { get; init; } = "";
    public string NameEn { get; init; } = "";
    public string DescriptionRu { get; init; } = "";
    public string DescriptionEn { get; init; } = "";
    public string Developer { get; init; } = "";
    public string Version { get; init; } = "";
    public long? SizeBytes { get; init; }
    public string OfficialUrl { get; init; } = "";
    /// <summary>Ссылка на исходный репозиторий (для карточек с двумя кнопками).</summary>
    public string RepositoryUrl { get; init; } = "";
    /// <summary>Ссылка на страницу официальных релизов/загрузок.</summary>
    public string DownloadUrl { get; init; } = "";
    public string PackageId { get; init; } = "";
    public SoftwareInstallMethod InstallMethod { get; init; } = SoftwareInstallMethod.OfficialLink;
    public bool SupportsWindows10 { get; init; } = true;
    public bool SupportsWindows11 { get; init; } = true;
    public SoftwareCategory Category { get; init; } = SoftwareCategory.Utilities;
    public string IconGlyph { get; init; } = "◆";
    public string License { get; init; } = "";

    public string GetLocalizedName(string? languageCode)
        => LocalizationManager.NormalizeLanguageCode(languageCode) == LocalizationManager.Russian
            ? NameRu
            : NameEn;

    public string GetLocalizedDescription(string? languageCode)
        => LocalizationManager.NormalizeLanguageCode(languageCode) == LocalizationManager.Russian
            ? DescriptionRu
            : DescriptionEn;
}
