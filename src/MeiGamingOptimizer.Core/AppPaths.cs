namespace MeiGamingOptimizer.Core;

/// <summary>
/// Единая точка определения каталогов приложения.
/// По умолчанию данные хранятся в %LOCALAPPDATA%\MeiGamingOptimizer, отчёты — в Документах.
/// Для портативного режима (и для тестирования) каталоги можно переопределить
/// аргументами командной строки --data-dir / --reports-dir.
/// </summary>
public static class AppPaths
{
    private static string? _dataOverride;
    private static string? _reportsOverride;

    public static void SetDataDirectory(string path) => _dataOverride = path;

    public static void SetReportsDirectory(string path) => _reportsOverride = path;

    public static string DataDirectory =>
        _dataOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MeiGamingOptimizer");

    public static string ReportsDirectory =>
        _reportsOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "MeiGamingOptimizer");
}
