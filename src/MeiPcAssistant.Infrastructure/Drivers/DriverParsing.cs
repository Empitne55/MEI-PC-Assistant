using System.Globalization;

namespace MeiPcAssistant.Infrastructure.Drivers;

internal static class DriverParsing
{
    public static long ParseSizeBytes(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !double.TryParse(parts[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return 0;
        var unit = parts[1].ToUpperInvariant();
        var multiplier = unit switch
        {
            "KB" => 1024d,
            "MB" => 1024d * 1024,
            "GB" => 1024d * 1024 * 1024,
            "TB" => 1024d * 1024 * 1024 * 1024,
            _ => 1d
        };
        return (long)Math.Round(number * multiplier);
    }

    public static bool TryParseReleaseDate(string? value, out DateTime date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        string[] formats = { "yyyy/MM/dd", "yyyy-MM-dd", "ddd MMM dd, yyyy", "ddd MMM d, yyyy" };
        return DateTime.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date)
            || DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date);
    }

    public static bool IsVersionNewer(string? installed, string? available)
    {
        if (string.IsNullOrWhiteSpace(available)) return false;
        if (string.IsNullOrWhiteSpace(installed)) return true;
        if (Version.TryParse(installed, out var current) && Version.TryParse(available, out var next))
            return next > current;
        return !string.Equals(installed.Trim(), available.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeGpuName(string? name)
    {
        var result = (name ?? "").Trim();
        foreach (var prefix in new[] { "NVIDIA ", "AMD ", "Radeon " })
        {
            if (result.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                result = result[prefix.Length..].Trim();
                if (result.StartsWith("Radeon ", StringComparison.OrdinalIgnoreCase) && prefix == "AMD ")
                    result = result["Radeon ".Length..].Trim();
            }
        }
        var paren = result.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0) result = result[..paren].Trim();
        return result.Replace(" Super", " SUPER", StringComparison.OrdinalIgnoreCase);
    }
}
