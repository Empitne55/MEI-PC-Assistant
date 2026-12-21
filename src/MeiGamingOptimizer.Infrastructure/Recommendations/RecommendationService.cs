using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Enums;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.Infrastructure.Recommendations;

/// <summary>Правила классификации проблем на основе РЕАЛЬНЫХ измерений (без выдумывания).</summary>
public sealed class RecommendationService : IRecommendationService
{
    public List<Finding> Analyze(ScanResult result)
    {
        var findings = new List<Finding>();
        AnalyzeCpu(result, findings);
        AnalyzeMemory(result, findings);
        AnalyzeGpu(result, findings);
        AnalyzeStorage(result, findings);
        AnalyzeWindows(result, findings);
        AnalyzeAutostart(result, findings);
        return findings;
    }

    private static void AnalyzeCpu(ScanResult r, List<Finding> f)
    {
        if (r.Hardware.Cpu == null)
            f.Add(new Finding
            {
                Title = "Процессор не определён",
                Severity = Severity.NotSupported,
                Category = "CPU",
                Description = "WMI не вернул данные о процессоре.",
                Recommendation = "Проверьте доступность службы WMI."
            });
    }

    private static void AnalyzeMemory(ScanResult r, List<Finding> f)
    {
        var mem = r.Hardware.Memory;
        if (mem == null || mem.TotalBytes == 0) return;
        var gb = mem.TotalBytes / 1073741824.0;
        if (gb < 8)
            f.Add(new Finding
            {
                Title = "Недостаточно ОЗУ для современных игр",
                Severity = Severity.Important,
                Category = "RAM",
                Description = $"Установлено {gb:F1} ГБ.",
                Recommendation = "Для игровых задач рекомендуется не менее 16 ГБ."
            });
        else if (gb < 16)
            f.Add(new Finding
            {
                Title = "ОЗУ на нижней границе для игр",
                Severity = Severity.Check,
                Category = "RAM",
                Description = $"Установлено {gb:F1} ГБ.",
                Recommendation = "Рассмотрите увеличение до 16 ГБ для комфортных игр."
            });
    }

    private static void AnalyzeGpu(ScanResult r, List<Finding> f)
    {
        var gpu = r.Hardware.PrimaryGpu;
        if (gpu == null)
        {
            f.Add(new Finding
            {
                Title = "Видеокарта не определена",
                Severity = Severity.NotSupported,
                Category = "GPU",
                Description = "WMI не вернул данных о видеокарте.",
                Recommendation = "Проверьте драйверы и службу WMI."
            });
            return;
        }
        if (!gpu.IsDedicated)
            f.Add(new Finding
            {
                Title = "Используется встроенная графика",
                Severity = Severity.Check,
                Category = "GPU",
                Description = $"Определена видеокарта: {gpu.Name}.",
                Recommendation = "Для игр рекомендуется дискретная видеокарта."
            });
    }

    private static void AnalyzeStorage(ScanResult r, List<Finding> f)
    {
        if (r.Windows.TrimEnabled == false)
            f.Add(new Finding
            {
                Title = "TRIM отключён",
                Severity = Severity.Important,
                Category = "Storage",
                Description = "TRIM отключён на уровне системы — со временем это замедляет SSD.",
                Recommendation = "Включите TRIM. Не отключайте его ради сомнительных твиков."
            });
    }

    private static void AnalyzeWindows(ScanResult r, List<Finding> f)
    {
        if (r.Windows.DefenderEnabled == false)
            f.Add(new Finding
            {
                Title = "Windows Defender отключён",
                Severity = Severity.Critical,
                Category = "Security",
                Description = "Обнаружено, что антивирусная защита отключена.",
                Recommendation = "Включите Windows Defender. Не отключайте защиту ради прироста производительности."
            });
        if (r.Windows.GameModeEnabled == false)
            f.Add(new Finding
            {
                Title = "Game Mode выключен",
                Severity = Severity.Check,
                Category = "Windows",
                Description = "Игровой режим Windows отключён.",
                Recommendation = "Включите Game Mode в параметрах Windows."
            });
        if (r.Windows.HagsEnabled == false)
            f.Add(new Finding
            {
                Title = "HAGS выключен",
                Severity = Severity.Check,
                Category = "Windows",
                Description = "Аппаратное планирование GPU (HAGS) отключено.",
                Recommendation = "HAGS можно включить; на части систем даёт прирост, на части — нет. Проверьте индивидуально."
            });
    }

    private static void AnalyzeAutostart(ScanResult r, List<Finding> f)
    {
        if (r.Autostart.Count > 15)
            f.Add(new Finding
            {
                Title = "Много программ в автозагрузке",
                Severity = Severity.Check,
                Category = "Autostart",
                Description = $"Обнаружено {r.Autostart.Count} записей автозагрузки.",
                Recommendation = "Отключите неиспользуемые программы, чтобы ускорить загрузку и снизить фоновую нагрузку."
            });
    }
}
