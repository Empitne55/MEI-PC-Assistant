using System.Collections.ObjectModel;
using MeiPcAssistant.Core.Localization;

namespace MeiPcAssistant.App.ViewModels.Monitoring;

public sealed class MonitoringCategoryViewModel : ViewModelBase
{
    private readonly string _emptyKey;

    public MonitoringCategoryViewModel(string key, string emptyKey)
    {
        Key = key;
        _emptyKey = emptyKey;
    }

    public string Key { get; }
    public string Title => LocalizationManager.Instance.Get("Monitor_Cat_" + Key);
    public string EmptyText => LocalizationManager.Instance.Get(_emptyKey);
    public ObservableCollection<MonitorMetric> Metrics { get; } = new();
    public ObservableCollection<ChartGroup> Charts { get; } = new();
    public ObservableCollection<SensorRow> Sensors { get; } = new();

    public bool IsEmpty => Metrics.Count == 0 && Sensors.Count == 0 && !Charts.Any(c => c.HasData);
    public bool HasMetrics => Metrics.Count > 0;
    public bool HasCharts => Charts.Count > 0;
    public bool HasAnyCharts => Charts.Any(c => c.HasData);
    public bool HasSensors => Sensors.Count > 0;

    public ChartGroup AddChart(ChartGroup group)
    {
        Charts.Add(group);
        return group;
    }

    public void SetMetrics(IEnumerable<MonitorMetric> metrics)
    {
        Metrics.Clear();
        foreach (var metric in metrics)
            Metrics.Add(metric);
    }

    public void SetSensors(IEnumerable<SensorRow> sensors)
    {
        Sensors.Clear();
        foreach (var sensor in sensors)
            Sensors.Add(sensor);
    }

    public void NotifyContentChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasMetrics));
        OnPropertyChanged(nameof(HasCharts));
        OnPropertyChanged(nameof(HasAnyCharts));
        OnPropertyChanged(nameof(HasSensors));
        OnPropertyChanged(nameof(EmptyText));
    }

    protected override void OnLanguageChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(EmptyText));
    }
}
