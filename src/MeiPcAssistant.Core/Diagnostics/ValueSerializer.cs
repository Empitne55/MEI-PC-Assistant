using System.Globalization;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.Core.Diagnostics;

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
            LocalizationManager.Instance.Format("ValueSerializer_UnsupportedType", v.GetType().Name))
    };

    public static object? Deserialize(string? s)
    {
        if (s == null) return null;
        if (s.StartsWith("s:", StringComparison.Ordinal)) return s[2..];
        if (s.StartsWith("i:", StringComparison.Ordinal)) return int.Parse(s[2..], CultureInfo.InvariantCulture);
        if (s.StartsWith("l:", StringComparison.Ordinal)) return long.Parse(s[2..], CultureInfo.InvariantCulture);
        if (s.StartsWith("ul:", StringComparison.Ordinal)) return ulong.Parse(s[3..], CultureInfo.InvariantCulture);
        throw new FormatException(
            LocalizationManager.Instance.Format("ValueSerializer_Corrupted", s));
    }
}
