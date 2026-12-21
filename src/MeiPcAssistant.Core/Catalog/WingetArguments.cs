using System.Text.RegularExpressions;

namespace MeiPcAssistant.Core.Catalog;

/// <summary>
/// Формирует аргументы вызовов WinGet. Идентификатор пакета проверяется строго,
/// чтобы исключить передачу произвольных параметров командной строки.
/// </summary>
public static class WingetArguments
{
    private static readonly Regex PackageIdRegex =
        new("^[A-Za-z0-9][A-Za-z0-9._+-]{0,127}$", RegexOptions.Compiled);

    public static bool IsValidPackageId(string? packageId)
        => !string.IsNullOrWhiteSpace(packageId) && PackageIdRegex.IsMatch(packageId);

    public static IReadOnlyList<string> BuildInstall(string packageId)
    {
        EnsurePackageId(packageId);
        return new[]
        {
            "install",
            "--id", packageId,
            "--exact",
            "--source", "winget",
            "--accept-package-agreements",
            "--accept-source-agreements",
            "--disable-interactivity"
        };
    }

    public static IReadOnlyList<string> BuildList(string packageId)
    {
        EnsurePackageId(packageId);
        return new[]
        {
            "list",
            "--id", packageId,
            "--exact",
            "--source", "winget",
            "--accept-source-agreements",
            "--disable-interactivity"
        };
    }

    private static void EnsurePackageId(string packageId)
    {
        if (!IsValidPackageId(packageId))
            throw new ArgumentException("Invalid WinGet package identifier.", nameof(packageId));
    }
}
