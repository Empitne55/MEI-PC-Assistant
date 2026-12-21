using LibreHardwareMonitor.Hardware;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Models;

namespace MeiPcAssistant.Infrastructure.Monitoring;

/// <summary>Мониторинг датчиков через LibreHardwareMonitor (библиотека).</summary>
public sealed class LibreHardwareMonitorService : IMonitoringService
{
    private readonly Computer _computer;
    private readonly object _gate = new();
    private readonly List<SensorReading> _snapshot = new();
    private readonly UpdateVisitor _visitor = new();
    private Timer? _timer;
    private bool _started;

    public LibreHardwareMonitorService()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
            IsNetworkEnabled = true
        };
    }

    public void Start()
    {
        if (_started) return;
        _computer.Open();
        _started = true;
        UpdateNow();
        _timer = new Timer(_ => UpdateNow(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        try { _computer.Close(); } catch { }
        _started = false;
    }

    private void UpdateNow()
    {
        try
        {
            lock (_gate)
            {
                _computer.Accept(_visitor);
                _snapshot.Clear();
                foreach (var hw in _computer.Hardware)
                {
                    foreach (var s in hw.Sensors)
                    {
                        if (!s.Value.HasValue) continue;
                        // 0 физически невозможен для температуры и частоты: без драйвера LHM отдаёт 0,
                        // показывать его как реальное значение нельзя (см. ТЗ — «Недоступно», а не нули).
                        if (s.Value.Value == 0f &&
                            (s.SensorType == SensorType.Temperature || s.SensorType == SensorType.Clock))
                            continue;
                        _snapshot.Add(new SensorReading
                        {
                            HardwareType = hw.HardwareType.ToString(),
                            HardwareName = hw.Name,
                            SensorName = s.Name,
                            SensorType = s.SensorType.ToString(),
                            Value = s.Value,
                            Min = s.Min,
                            Max = s.Max,
                            Identifier = s.Identifier.ToString()
                        });
                    }
                }
            }
        }
        catch
        {
            // Один сбой чтения датчиков не должен ронять мониторинг.
        }
    }

    public IReadOnlyList<SensorReading> GetSnapshot()
    {
        lock (_gate) return _snapshot.ToList();
    }

    public void Dispose() => Stop();
}
