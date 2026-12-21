using System.Collections.ObjectModel;
using System.Windows.Threading;
using MeiGamingOptimizer.Core.Contracts;
using MeiGamingOptimizer.Core.Models;

namespace MeiGamingOptimizer.App.ViewModels;

public sealed class MonitoringViewModel : ViewModelBase, IDisposable
{
    private readonly IMonitoringService _monitor;
    private DispatcherTimer? _timer;
    private bool _running;

    public ObservableCollection<SensorReading> Sensors { get; } = new();

    public bool IsRunning
    {
        get => _running;
        private set
        {
            if (SetProperty(ref _running, value))
            {
                OnPropertyChanged(nameof(IsStopped));
            }
        }
    }

    public bool IsStopped => !_running;

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }

    public MonitoringViewModel(IMonitoringService monitor)
    {
        _monitor = monitor;
        StartCommand = new RelayCommand(Start, () => IsStopped);
        StopCommand = new RelayCommand(Stop, () => IsRunning);
    }

    private void Start()
    {
        _monitor.Start();
        IsRunning = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
    }

    private void Stop()
    {
        _timer?.Stop();
        _timer = null;
        _monitor.Stop();
        IsRunning = false;
    }

    private void Refresh()
    {
        Sensors.Clear();
        foreach (var s in _monitor.GetSnapshot())
            Sensors.Add(s);
    }

    public void Dispose() => Stop();
}
