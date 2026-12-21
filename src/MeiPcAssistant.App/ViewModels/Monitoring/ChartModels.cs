using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MeiPcAssistant.App.ViewModels.Monitoring;

public enum ChartColor
{
    Primary,
    Secondary,
    Success,
    Warning,
    Error,
    Info
}

public sealed class ChartSeries : INotifyPropertyChanged
{
    private string _name = "";

    public ChartSeries(string name, ChartColor color)
    {
        _name = name;
        Color = color;
    }

    public ChartColor Color { get; }
    public ObservableCollection<double?> Values { get; } = new();
    public string Name
    {
        get => _name;
        set
        {
            if (_name == value) return;
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Push(double? value)
    {
        Values.Add(value);
        while (Values.Count > 60)
            Values.RemoveAt(0);
    }

    public void Clear() => Values.Clear();
}

public sealed class ChartGroup : INotifyPropertyChanged
{
    private string _title = "";
    private string _caption = "";
    private bool _hasData;

    public ObservableCollection<ChartSeries> Series { get; } = new();
    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        }
    }

    public string Caption
    {
        get => _caption;
        set
        {
            if (_caption == value) return;
            _caption = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
        }
    }

    public bool HasData
    {
        get => _hasData;
        private set
        {
            if (_hasData == value) return;
            _hasData = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasData)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ChartSeries AddSeries(string name, ChartColor color)
    {
        var series = new ChartSeries(name, color);
        Series.Add(series);
        return series;
    }

    public void RefreshHasData()
        => HasData = Series.Any(s => s.Values.Any(v => v.HasValue));

    public void Clear()
    {
        foreach (var series in Series)
            series.Clear();
        HasData = false;
    }
}
