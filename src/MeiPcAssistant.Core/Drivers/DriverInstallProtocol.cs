namespace MeiPcAssistant.Core.Drivers;

/// <summary>Общий путь для результата привилегированной установки драйверов.</summary>
public static class DriverInstallProtocol
{
    public static string NewNonce() => Guid.NewGuid().ToString("N");

    // ProgramData доступен и обычному пользователю (на чтение), и привилегированному
    // помощнику, даже если UAC выполняет вход под другой учётной записью администратора.
    public static string ResultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "MeiPcAssistant",
        "driver-install-result.json");
}
