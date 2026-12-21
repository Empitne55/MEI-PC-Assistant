using System.Globalization;

namespace MeiGamingOptimizer.Core.Diagnostics;

/// <summary>Сериализация значений реестра для резервного копирования и безопасного отката.</summary>
public static class ValueSerializer
{
    public static string? Serialize(object? v) => v switch
    {
        null => null,
        int i => "i:" + i.ToString(CultureInfo.InvariantCulture),
        long l => "l:" + l.ToString(CultureInfo.InvariantCulture),
        ulong ul => "ul:" + ul.ToString(CultureInfo.InvariantCulture),
        string s => "s:" + s,
        _ => throw new ArgumentException(
            $"Неподдерживаемый тип значения для резервного копирования: {v.GetType().Name}. " +
            "Поддерживаются int, long, ulong, string и null.")
    };

    public static object? Deserialize(string? s)
    {
        if (s == null) return null;
        if (s.StartsWith("s:", StringComparison.Ordinal)) return s[2..];
        if (s.StartsWith("i:", StringComparison.Ordinal)) return int.Parse(s[2..], CultureInfo.InvariantCulture);
        if (s.StartsWith("l:", StringComparison.Ordinal)) return long.Parse(s[2..], CultureInfo.InvariantCulture);
        if (s.StartsWith("ul:", StringComparison.Ordinal)) return ulong.Parse(s[3..], CultureInfo.InvariantCulture);
        throw new FormatException($"Повреждённая резервная копия значения: '{s}'.");
    }
}
