using System.Globalization;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Core.Scheduling;

/// <summary>Сборка аргументов schtasks для фоновой проверки драйверов.</summary>
public static class SchedulerCommandBuilder
{
    public const string TaskName = "MeiPcAssistant-BackgroundCheck";
    public const string BackgroundArgument = "--background-check";

    private static readonly string[] DayOrder = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
    private static readonly Dictionary<string, string> DayToSchtasks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mon"] = "MON",
        ["Tue"] = "TUE",
        ["Wed"] = "WED",
        ["Thu"] = "THU",
        ["Fri"] = "FRI",
        ["Sat"] = "SAT",
        ["Sun"] = "SUN"
    };

    public static string NormalizeMode(string? mode)
    {
        var m = (mode ?? "").Trim().ToLowerInvariant();
        return m switch
        {
            "daily" => "daily",
            "1h" => "1h",
            "3h" => "3h",
            "6h" => "6h",
            "12h" => "12h",
            "custom" => "custom",
            _ => "off"
        };
    }

    public static bool ShouldRegister(AppSettings settings) =>
        settings.AutoMonitoringEnabled
        && !settings.PauseMonitoring
        && NormalizeMode(settings.ScheduleMode) != "off";

    public static bool IsValidTime(string? value) =>
        TimeOnly.TryParseExact(value ?? "", "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static IReadOnlyList<string> NormalizeDays(IEnumerable<string>? days)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var day in days ?? Array.Empty<string>())
        {
            var normalized = DayOrder.FirstOrDefault(d => d.Equals(day?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (normalized is not null) set.Add(normalized);
        }
        return DayOrder.Where(set.Contains).ToList();
    }

    public static IReadOnlyList<string> BuildCreateArguments(
        AppSettings settings,
        string executablePath,
        string taskName = TaskName)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("Executable path is required.", nameof(executablePath));
        if (!IsValidTime(settings.ScheduleStartTime))
            throw new ArgumentException("Schedule start time must be HH:mm.", nameof(settings));

        var mode = NormalizeMode(settings.ScheduleMode);
        if (mode == "off")
            throw new InvalidOperationException("Schedule mode is off.");

        var args = new List<string>
        {
            "/Create",
            "/TN", taskName,
            "/TR", $"\"{executablePath}\" {BackgroundArgument}",
            "/F"
        };

        switch (mode)
        {
            case "daily":
                args.AddRange(new[] { "/SC", "DAILY", "/ST", settings.ScheduleStartTime });
                AddWindow(args, settings);
                break;
            case "custom":
                var days = NormalizeDays(settings.ScheduleDays);
                if (days.Count == 0)
                    throw new ArgumentException("At least one weekday is required for custom schedule.", nameof(settings));
                args.AddRange(new[]
                {
                    "/SC", "WEEKLY",
                    "/D", string.Join(",", days.Select(d => DayToSchtasks[d])),
                    "/ST", settings.ScheduleStartTime
                });
                AddWindow(args, settings);
                break;
            default:
                var hours = int.Parse(mode[..^1], CultureInfo.InvariantCulture);
                args.AddRange(new[]
                {
                    "/SC", "HOURLY",
                    "/MO", hours.ToString(CultureInfo.InvariantCulture),
                    "/ST", settings.ScheduleStartTime
                });
                break;
        }

        return args;
    }

    public static IReadOnlyList<string> BuildQueryArguments(string taskName = TaskName) =>
        new[] { "/Query", "/TN", taskName, "/FO", "LIST" };

    public static IReadOnlyList<string> BuildDeleteArguments(string taskName = TaskName) =>
        new[] { "/Delete", "/TN", taskName, "/F" };

    private static void AddWindow(List<string> args, AppSettings settings)
    {
        if (!IsValidTime(settings.ScheduleEndTime)) return;
        var start = TimeOnly.ParseExact(settings.ScheduleStartTime, "HH:mm", CultureInfo.InvariantCulture);
        var end = TimeOnly.ParseExact(settings.ScheduleEndTime, "HH:mm", CultureInfo.InvariantCulture);
        if (end <= start) return;

        var duration = end - start;
        args.AddRange(new[]
        {
            "/RI", "60",
            "/DU", duration.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
        });
    }
}
