using System.Globalization;
using Microsoft.Win32;
using MeiPcAssistant.Core.Diagnostics;

namespace MeiPcAssistant.Elevated;

/// <summary>
/// Минимальный привилегированный модуль: выполняет только явно переданную операцию записи/удаления
/// значения реестра. Не содержит бизнес-логики и не выполняет сетевых действий.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("MEI PC Assistant — privileged helper.");
            Console.Error.WriteLine("Usage: set <root> <path> <valueName> <kind> <serializedValue>");
            Console.Error.WriteLine("       del <root> <path> <valueName>");
            return 2;
        }

        Log("command: " + string.Join(' ', args));
        try
        {
            var exit = args[0] switch
            {
                "set" when args.Length == 6 => Set(args[1], args[2], args[3], args[4], args[5]),
                "del" when args.Length == 4 => Delete(args[1], args[2], args[3]),
                _ => 2
            };
            Log($"exit: {exit}");
            return exit;
        }
        catch (Exception ex)
        {
            Log("error: " + ex.Message);
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int Set(string root, string path, string valueName, string kind, string serialized)
    {
        using var key = OpenWritable(root, path);
        var value = string.Equals(kind, "Binary", StringComparison.OrdinalIgnoreCase)
            ? (object)Convert.FromBase64String(serialized)
            : ValueSerializer.Deserialize(serialized)
              ?? throw new InvalidOperationException("set: сериализованное значение пустое.");
        key.SetValue(valueName, value, ParseKind(kind));
        return 0;
    }

    private static int Delete(string root, string path, string valueName)
    {
        using var key = OpenWritable(root, path);
        try
        {
            key.DeleteValue(valueName, false);
        }
        catch (ArgumentException)
        {
            // Значения не было — откат и так корректен.
        }
        return 0;
    }

    /// <summary>Журнал операций привилегированного модуля (рядом с exe; если каталог не доступен для записи — пропускается).</summary>
    private static void Log(string message)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "elevated.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.UserName}] {message}{Environment.NewLine}");
        }
        catch
        {
            // Логирование не должно мешать самой операции.
        }
    }

    private static RegistryKey OpenWritable(string root, string path)
    {
        var idx = path.IndexOf('\\');
        var sub = idx < 0 ? "" : path[(idx + 1)..];
        return RegistryKey.OpenBaseKey(ParseHive(root), RegistryView.Registry64).CreateSubKey(sub, true);
    }

    private static RegistryHive ParseHive(string root) => root.ToUpperInvariant() switch
    {
        "HKLM" => RegistryHive.LocalMachine,
        "HKCU" => RegistryHive.CurrentUser,
        "HKCR" => RegistryHive.ClassesRoot,
        "HKU" => RegistryHive.Users,
        "HKCC" => RegistryHive.CurrentConfig,
        _ => RegistryHive.CurrentUser
    };

    private static RegistryValueKind ParseKind(string kind) => kind switch
    {
        "QWord" => RegistryValueKind.QWord,
        "String" => RegistryValueKind.String,
        "ExpandString" => RegistryValueKind.ExpandString,
        "Binary" => RegistryValueKind.Binary,
        _ => RegistryValueKind.DWord
    };
}
