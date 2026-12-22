using System.Text.RegularExpressions;

namespace MeiPcAssistant.Core.Drivers;

/// <summary>
/// Общие правила безопасной передачи Hardware ID привилегированному помощнику
/// и разбора локализованного вывода pnputil.
/// </summary>
public static class DriverInstallRules
{
    private static readonly Regex HardwareIdPattern = new(
        @"^[A-Za-z0-9_&\\\.\-\*\?]+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex AlreadyUpToDatePattern = new(
        @"(?:up-to-date|already installed|already up to date|Установлена актуальная версия|уже установлен|уже существует|(?:Added driver packages|Добавленные пакеты драйверов):\s*0\b)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static IReadOnlyList<string> NormalizeHardwareIds(string? hardwareIdsCsv)
    {
        if (string.IsNullOrWhiteSpace(hardwareIdsCsv)) return Array.Empty<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in hardwareIdsCsv.Split(','))
        {
            var id = part.Trim();
            if (id.Length > 0) seen.Add(id);
        }
        return seen.ToList();
    }

    public static bool IsValidHardwareIdList(IReadOnlyCollection<string> ids)
        => ids.Count is > 0 and <= 64 && ids.All(id => HardwareIdPattern.IsMatch(id));

    /// <summary>
    /// pnputil возвращает 259, когда пакет уже находится в системе и обновлять нечего.
    /// Вывод pnputil локализован, поэтому проверяем как английские, так и русские признаки.
    /// </summary>
    public static bool IsPnputilAlreadyUpToDate(int exitCode, string? output)
        => exitCode == 259
           && !string.IsNullOrWhiteSpace(output)
           && AlreadyUpToDatePattern.IsMatch(output);
}
