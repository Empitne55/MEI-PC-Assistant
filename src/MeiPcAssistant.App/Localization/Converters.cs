using System.Globalization;
using System.Windows.Data;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.Localization;

/// <summary>
/// Локализация значения enum (Severity). Второй параметр MultiBinding — CurrentLanguage —
/// заставляет привязку пересчитаться при смене языка без перезапуска.
/// </summary>
public sealed class SeverityTextConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length == 0 || values[0] is null) return "";
        var key = "Severity_" + values[0];
        return LocalizationManager.Instance.Get(key);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Локализация типа датчика LibreHardwareMonitor с откатом на исходное имя.</summary>
public sealed class SensorTypeTextConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var raw = values.Length > 0 ? values[0]?.ToString() ?? "" : "";
        var key = "SensorType_" + raw;
        return LocalizationManager.Instance.TryGet(key, out var localized) ? localized : raw;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Локализация источника автозагрузки.</summary>
public sealed class AutostartSourceTextConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var raw = values.Length > 0 ? values[0]?.ToString() ?? "" : "";
        var key = "AutostartSource_" + raw;
        return LocalizationManager.Instance.TryGet(key, out var localized) ? localized : raw;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Форматированная локализованная строка: ConverterParameter = ключ ресурса.</summary>
public sealed class LocalizedFormatConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var key = parameter as string;
        if (string.IsNullOrEmpty(key) || values.Length == 0) return "";
        return LocalizationManager.Instance.Format(key, values[0]);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Текст кнопки автозагрузки в зависимости от текущего состояния записи.</summary>
public sealed class AutostartToggleTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => LocalizationManager.Instance.Get(value is true ? "Auto_Action_Disable" : "Auto_Action_Enable");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Локализованный статус записи автозагрузки.</summary>
public sealed class AutostartStateTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => LocalizationManager.Instance.Get(value is true ? "Auto_State_Enabled" : "Auto_State_Disabled");

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
