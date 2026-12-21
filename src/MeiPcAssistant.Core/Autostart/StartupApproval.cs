namespace MeiPcAssistant.Core.Autostart;

/// <summary>
/// Формат записи StartupApproved: 12 байт, первый байт — состояние (чётный — включено,
/// нечётный — отключено), остальные байты могут содержать отметку времени Windows.
/// </summary>
public static class StartupApproval
{
    public const int RecordLength = 12;
    public const byte EnabledState = 0x02;
    public const byte DisabledState = 0x03;

    public static bool IsEnabled(byte[]? record)
        => record is not { Length: > 0 } || (record[0] & 1) == 0;

    public static byte[] CreateRecord(byte[]? existing, bool enabled)
    {
        var record = existing is { Length: RecordLength }
            ? (byte[])existing.Clone()
            : new byte[RecordLength];
        record[0] = enabled ? EnabledState : DisabledState;
        return record;
    }
}
