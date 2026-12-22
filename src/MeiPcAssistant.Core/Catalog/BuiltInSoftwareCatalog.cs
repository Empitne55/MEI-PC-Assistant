using MeiPcAssistant.Core.Enums;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Catalog;

/// <summary>
/// Встроенный каталог популярных программ. Версии — снимок актуальных данных WinGet
/// на 21.12.2026; каталог можно обновить проверенным JSON-манифестом.
/// Размер установки источник не сообщает, поэтому он не выдумывается.
/// </summary>
public static class BuiltInSoftwareCatalog
{
    public const string Version = "2026-12-21.1";

    public static IReadOnlyList<SoftwareCatalogItem> Items { get; } = new[]
    {
        new SoftwareCatalogItem
        {
            Id = "yandex-browser",
            NameRu = "Яндекс Браузер",
            NameEn = "Yandex Browser",
            DescriptionRu = "Браузер Яндекса с поиском, переводом и встроенными сервисами.",
            DescriptionEn = "Yandex browser with search, translation and built-in services.",
            Developer = "Yandex",
            Version = "26.11.3.960",
            OfficialUrl = "https://browser.yandex.ru/",
            PackageId = "Yandex.Browser",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Browsers,
            IconGlyph = "◎",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "google-chrome",
            NameRu = "Google Chrome",
            NameEn = "Google Chrome",
            DescriptionRu = "Популярный браузер от Google.",
            DescriptionEn = "Popular web browser from Google.",
            Developer = "Google LLC",
            Version = "159.0.8154.113",
            OfficialUrl = "https://www.google.com/chrome/",
            PackageId = "Google.Chrome",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Browsers,
            IconGlyph = "◍",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "opera",
            NameRu = "Opera",
            NameEn = "Opera",
            DescriptionRu = "Браузер Opera с встроенными инструментами.",
            DescriptionEn = "Opera browser with built-in tools.",
            Developer = "Opera Software",
            Version = "142.0.6098.45",
            OfficialUrl = "https://www.opera.com/",
            PackageId = "Opera.Opera",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Browsers,
            IconGlyph = "◐",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "mozilla-firefox",
            NameRu = "Mozilla Firefox",
            NameEn = "Mozilla Firefox",
            DescriptionRu = "Открытый браузер Mozilla.",
            DescriptionEn = "Open-source browser from Mozilla.",
            Developer = "Mozilla Foundation",
            Version = "162.0.1",
            OfficialUrl = "https://www.mozilla.org/firefox/",
            PackageId = "Mozilla.Firefox",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Browsers,
            IconGlyph = "◈",
            License = "MPL-2.0"
        },
        new SoftwareCatalogItem
        {
            Id = "winrar",
            NameRu = "WinRAR",
            NameEn = "WinRAR",
            DescriptionRu = "Архиватор с поддержкой RAR и ZIP. Пробная версия.",
            DescriptionEn = "Archiver with RAR and ZIP support. Trial version.",
            Developer = "RARLAB",
            Version = "7.30.0",
            OfficialUrl = "https://www.win-rar.com/",
            PackageId = "RARLab.WinRAR",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Archives,
            IconGlyph = "▣",
            License = "Trialware"
        },
        new SoftwareCatalogItem
        {
            Id = "7zip",
            NameRu = "7-Zip",
            NameEn = "7-Zip",
            DescriptionRu = "Свободный архиватор с открытым исходным кодом.",
            DescriptionEn = "Free and open-source archiver.",
            Developer = "Igor Pavlov",
            Version = "26.06",
            OfficialUrl = "https://www.7-zip.org/",
            PackageId = "7zip.7zip",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Archives,
            IconGlyph = "▤",
            License = "LGPL-2.1"
        },
        new SoftwareCatalogItem
        {
            Id = "winzip",
            NameRu = "WinZip",
            NameEn = "WinZip",
            DescriptionRu = "Коммерческий архиватор WinZip. Доступен только через официальный сайт.",
            DescriptionEn = "Commercial WinZip archiver. Available via the official website only.",
            Developer = "Corel",
            Version = "",
            OfficialUrl = "https://www.winzip.com/",
            InstallMethod = SoftwareInstallMethod.OfficialLink,
            Category = SoftwareCategory.Archives,
            IconGlyph = "▥",
            License = "Trialware"
        },
        new SoftwareCatalogItem
        {
            Id = "msi-afterburner",
            NameRu = "MSI Afterburner",
            NameEn = "MSI Afterburner",
            DescriptionRu = "Утилита мониторинга и настройки видеокарты. В MEI PC Assistant не используется для автоматического разгона.",
            DescriptionEn = "GPU monitoring and tuning utility. MEI PC Assistant does not use it for automatic overclocking.",
            Developer = "MSI / Guru3D",
            Version = "4.6.6",
            OfficialUrl = "https://www.msi.com/Landing/afterburner/graphics-cards",
            PackageId = "Guru3D.Afterburner",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Gaming,
            IconGlyph = "◮",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "steam",
            NameRu = "Steam",
            NameEn = "Steam",
            DescriptionRu = "Игровая платформа Valve.",
            DescriptionEn = "Valve gaming platform.",
            Developer = "Valve Corporation",
            Version = "2.10.91.91",
            OfficialUrl = "https://store.steampowered.com/about/",
            PackageId = "Valve.Steam",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Gaming,
            IconGlyph = "◉",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "discord",
            NameRu = "Discord",
            NameEn = "Discord",
            DescriptionRu = "Голосовой и текстовый чат для сообществ и игр.",
            DescriptionEn = "Voice and text chat for communities and gaming.",
            Developer = "Discord Inc.",
            Version = "1.0.9275",
            OfficialUrl = "https://discord.com/",
            PackageId = "Discord.Discord",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Communication,
            IconGlyph = "◍",
            License = "Freeware"
        },
        new SoftwareCatalogItem
        {
            Id = "obs-studio",
            NameRu = "OBS Studio",
            NameEn = "OBS Studio",
            DescriptionRu = "Свободная программа для записи экрана и стримов.",
            DescriptionEn = "Free software for screen recording and streaming.",
            Developer = "OBS Project",
            Version = "33.0.3",
            OfficialUrl = "https://obsproject.com/",
            PackageId = "OBSProject.OBSStudio",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Multimedia,
            IconGlyph = "◉",
            License = "GPL-2.0"
        },
        new SoftwareCatalogItem
        {
            Id = "vlc",
            NameRu = "VLC media player",
            NameEn = "VLC media player",
            DescriptionRu = "Медиаплеер с поддержкой большого числа форматов.",
            DescriptionEn = "Media player supporting a wide range of formats.",
            Developer = "VideoLAN",
            Version = "3.0.24",
            OfficialUrl = "https://www.videolan.org/vlc/",
            PackageId = "VideoLAN.VLC",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Multimedia,
            IconGlyph = "▷",
            License = "GPL-2.0"
        },
        new SoftwareCatalogItem
        {
            Id = "telegram-desktop",
            NameRu = "Telegram Desktop",
            NameEn = "Telegram Desktop",
            DescriptionRu = "Мессенджер Telegram для Windows.",
            DescriptionEn = "Telegram messenger for Windows.",
            Developer = "Telegram FZ-LLC",
            Version = "7.5.3",
            OfficialUrl = "https://telegram.org/",
            PackageId = "Telegram.TelegramDesktop",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Communication,
            IconGlyph = "◈",
            License = "GPL-3.0"
        },
        new SoftwareCatalogItem
        {
            Id = "libreoffice",
            NameRu = "LibreOffice",
            NameEn = "LibreOffice",
            DescriptionRu = "Свободный офисный пакет.",
            DescriptionEn = "Free office suite.",
            Developer = "The Document Foundation",
            Version = "26.8.3.1",
            OfficialUrl = "https://www.libreoffice.org/",
            PackageId = "TheDocumentFoundation.LibreOffice",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Office,
            IconGlyph = "▤",
            License = "MPL-2.0"
        },
        new SoftwareCatalogItem
        {
            Id = "powertoys",
            NameRu = "Microsoft PowerToys",
            NameEn = "Microsoft PowerToys",
            DescriptionRu = "Набор системных утилит Microsoft для Windows.",
            DescriptionEn = "Microsoft system utilities for Windows.",
            Developer = "Microsoft",
            Version = "0.102.3290",
            OfficialUrl = "https://github.com/microsoft/PowerToys",
            PackageId = "Microsoft.PowerToys",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Utilities,
            IconGlyph = "⚙",
            License = "MIT"
        },
        new SoftwareCatalogItem
        {
            Id = "vcpp-redist-x64",
            NameRu = "Visual C++ Redistributable (x64)",
            NameEn = "Visual C++ Redistributable (x64)",
            DescriptionRu = "Библиотеки Visual C++ для 64-битных приложений.",
            DescriptionEn = "Visual C++ libraries for 64-bit applications.",
            Developer = "Microsoft",
            Version = "14.52.37029.0",
            OfficialUrl = "https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist",
            PackageId = "Microsoft.VCRedist.2015+.x64",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Runtimes,
            IconGlyph = "◇",
            License = "Microsoft License"
        },
        new SoftwareCatalogItem
        {
            Id = "directx-runtime",
            NameRu = "DirectX End-User Runtime",
            NameEn = "DirectX End-User Runtime",
            DescriptionRu = "Компоненты DirectX для старых и новых игр.",
            DescriptionEn = "DirectX components for older and newer games.",
            Developer = "Microsoft",
            Version = "9.29.1974.0",
            OfficialUrl = "https://www.microsoft.com/download/details.aspx?id=35",
            PackageId = "Microsoft.DirectX",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Runtimes,
            IconGlyph = "◆",
            License = "Microsoft License"
        },
        new SoftwareCatalogItem
        {
            Id = "dotnet-desktop-8",
            NameRu = ".NET Desktop Runtime 8",
            NameEn = ".NET Desktop Runtime 8",
            DescriptionRu = "Среда выполнения .NET 8 для настольных приложений Windows.",
            DescriptionEn = ".NET 8 runtime for Windows desktop applications.",
            Developer = "Microsoft",
            Version = "8.0.34",
            OfficialUrl = "https://dotnet.microsoft.com/download/dotnet/8.0",
            PackageId = "Microsoft.DotNet.DesktopRuntime.8",
            InstallMethod = SoftwareInstallMethod.Winget,
            Category = SoftwareCategory.Runtimes,
            IconGlyph = "⬡",
            License = "MIT"
        },
        new SoftwareCatalogItem
        {
            Id = "vpn-hiddify",
            NameRu = "Hiddify",
            NameEn = "Hiddify",
            DescriptionRu = "Кроссплатформенный прокси-клиент с поддержкой Sing-box, Xray и современных протоколов.",
            DescriptionEn = "Cross-platform proxy client with Sing-box, Xray and modern protocol support.",
            Developer = "Hiddify",
            OfficialUrl = "https://github.com/hiddify/hiddify-app",
            RepositoryUrl = "https://github.com/hiddify/hiddify-app",
            DownloadUrl = "https://github.com/hiddify/hiddify-app/releases",
            InstallMethod = SoftwareInstallMethod.OfficialLink,
            Category = SoftwareCategory.Vpn,
            IconGlyph = "⇄",
            License = "GPL-3.0"
        },
        new SoftwareCatalogItem
        {
            Id = "vpn-karing",
            NameRu = "Karing",
            NameEn = "Karing",
            DescriptionRu = "Прокси-утилита с поддержкой правил маршрутизации Clash/Sing-box.",
            DescriptionEn = "Proxy utility with Clash/Sing-box routing rule support.",
            Developer = "KaringX",
            OfficialUrl = "https://github.com/KaringX/karing",
            RepositoryUrl = "https://github.com/KaringX/karing",
            DownloadUrl = "https://github.com/KaringX/karing/releases",
            InstallMethod = SoftwareInstallMethod.OfficialLink,
            Category = SoftwareCategory.Vpn,
            IconGlyph = "⇄"
        },
        new SoftwareCatalogItem
        {
            Id = "vpn-throne",
            NameRu = "Throne",
            NameEn = "Throne",
            DescriptionRu = "Кроссплатформенная GUI-утилита для прокси на основе Sing-box.",
            DescriptionEn = "Cross-platform GUI proxy utility powered by Sing-box.",
            Developer = "Throne Project",
            OfficialUrl = "https://github.com/throneproj/Throne",
            RepositoryUrl = "https://github.com/throneproj/Throne",
            DownloadUrl = "https://github.com/throneproj/Throne/releases",
            InstallMethod = SoftwareInstallMethod.OfficialLink,
            Category = SoftwareCategory.Vpn,
            IconGlyph = "⇄",
            License = "GPL-3.0"
        },
        new SoftwareCatalogItem
        {
            Id = "vpn-v2rayn",
            NameRu = "v2rayN",
            NameEn = "v2rayN",
            DescriptionRu = "GUI-клиент для Windows с поддержкой Xray, Sing-box и других ядер.",
            DescriptionEn = "Windows GUI client with Xray, Sing-box and other core support.",
            Developer = "2dust",
            OfficialUrl = "https://github.com/2dust/v2rayN",
            RepositoryUrl = "https://github.com/2dust/v2rayN",
            DownloadUrl = "https://github.com/2dust/v2rayN/releases",
            InstallMethod = SoftwareInstallMethod.OfficialLink,
            Category = SoftwareCategory.Vpn,
            IconGlyph = "⇄",
            License = "GPL-3.0"
        }
    };
}
