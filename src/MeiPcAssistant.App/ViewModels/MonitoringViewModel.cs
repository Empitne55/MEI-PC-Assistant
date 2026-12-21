using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using System.Windows.Threading;
using MeiPcAssistant.App.ViewModels.Monitoring;
using MeiPcAssistant.Core.Contracts;
using MeiPcAssistant.Core.Localization;
using MeiPcAssistant.Core.Models;
using MeiPcAssistant.Core.Monitoring;

namespace MeiPcAssistant.App.ViewModels;

/// <summary>
/// Мониторинг оборудования: 7 внутренних разделов (обзор, CPU, GPU, RAM,
/// накопители, сеть, дополнительные датчики), история за 60 секунд и графики.
/// Показываются только реальные датчики; отсутствующие значения не подменяются нулями.
/// </summary>
public sealed class MonitoringViewModel : ViewModelBase, IDisposable
{
    private readonly IMonitoringService _monitor;
    private readonly Dictionary<string, ChartGroup> _groups = new();
    private readonly Dictionary<string, ChartSeries> _series = new();
    private DispatcherTimer? _timer;
    private bool _running;
    private IReadOnlyList<SensorReading> _last = Array.Empty<SensorReading>();
    private DateTime? _lastUpdatedAt;
    private MonitoringCategoryViewModel _selectedCategory;

    public ObservableCollection<MonitoringCategoryViewModel> Categories { get; } = new();
    public MonitoringCategoryViewModel SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public bool IsRunning
    {
        get => _running;
        private set
        {
            if (SetProperty(ref _running, value))
            {
                OnPropertyChanged(nameof(IsStopped));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public bool IsStopped => !_running;
    public string StatusText => LocalizationManager.Instance.Get(IsRunning ? "Monitor_Status_Running" : "Monitor_Status_Stopped");
    public string UpdatedText => _lastUpdatedAt is null
        ? ""
        : $"{LocalizationManager.Instance.Get("Monitor_Updated")}: {_lastUpdatedAt.Value:HH:mm:ss}";

    public RelayCommand StartCommand { get; }
    public RelayCommand StopCommand { get; }

    public MonitoringViewModel(IMonitoringService monitor)
    {
        _monitor = monitor;
        Categories.Add(new MonitoringCategoryViewModel("Overview", "Monitor_NoData"));
        Categories.Add(new MonitoringCategoryViewModel("Cpu", "Monitor_NoData"));
        Categories.Add(new MonitoringCategoryViewModel("Gpu", "Monitor_NoData"));
        Categories.Add(new MonitoringCategoryViewModel("Ram", "Monitor_NoData"));
        Categories.Add(new MonitoringCategoryViewModel("Storage", "Monitor_NoStorage"));
        Categories.Add(new MonitoringCategoryViewModel("Network", "Monitor_NoNetwork"));
        Categories.Add(new MonitoringCategoryViewModel("Sensors", "Monitor_NoSensors"));
        _selectedCategory = Categories[0];
        SetupCharts();
        UpdateChartLocalization();

        StartCommand = new RelayCommand(Start, () => IsStopped);
        StopCommand = new RelayCommand(Stop, () => IsRunning);
    }

    private MonitoringCategoryViewModel Cat(string key) => Categories.First(c => c.Key == key);

    private void SetupCharts()
    {
        var overview = Cat("Overview");
        MakeGroup("ov.load", overview, "Monitor_History_Load", "Monitor_History_Caption",
            ("ov.cpu", "Monitor_Cat_Cpu", ChartColor.Primary),
            ("ov.gpu", "Monitor_Cat_Gpu", ChartColor.Secondary));
        MakeGroup("ov.ram", overview, "Monitor_History_Ram", "Monitor_History_Caption",
            ("ov.ram", "Monitor_Cat_Ram", ChartColor.Primary));

        var cpu = Cat("Cpu");
        MakeGroup("cpu.load", cpu, "Monitor_History_Load", "Monitor_History_Caption",
            ("cpu.load", "Monitor_Cat_Cpu", ChartColor.Primary));
        MakeGroup("cpu.temp", cpu, "Monitor_History_Temp", "Monitor_History_Caption",
            ("cpu.temp", "Monitor_Cat_Cpu", ChartColor.Primary));
        MakeGroup("cpu.clock", cpu, "Monitor_History_Clock", "Monitor_History_Caption",
            ("cpu.clock", "Monitor_Cat_Cpu", ChartColor.Primary));

        var gpu = Cat("Gpu");
        MakeGroup("gpu.load", gpu, "Monitor_History_Load", "Monitor_History_Caption",
            ("gpu.load", "Monitor_Cat_Gpu", ChartColor.Primary));
        MakeGroup("gpu.temp", gpu, "Monitor_History_Temp", "Monitor_History_Caption",
            ("gpu.temp", "Monitor_Cat_Gpu", ChartColor.Primary));
        MakeGroup("gpu.clock", gpu, "Monitor_History_Clock", "Monitor_History_Caption",
            ("gpu.clock", "Monitor_Cat_Gpu", ChartColor.Primary));
        MakeGroup("gpu.vram", gpu, "Monitor_VramUsed", "Monitor_History_Caption",
            ("gpu.vram", "Monitor_Cat_Gpu", ChartColor.Primary));

        var ram = Cat("Ram");
        MakeGroup("ram.usage", ram, "Monitor_History_Ram", "Monitor_History_Caption",
            ("ram.usage", "Monitor_Cat_Ram", ChartColor.Primary));
        MakeGroup("ram.used", ram, "Monitor_RamUsed", "Monitor_History_Caption",
            ("ram.used", "Monitor_Cat_Ram", ChartColor.Primary));

        var storage = Cat("Storage");
        MakeGroup("storage.activity", storage, "Monitor_History_Activity", "Monitor_History_Caption",
            ("storage.activity", "Monitor_Cat_Storage", ChartColor.Primary));
        MakeGroup("storage.temp", storage, "Monitor_History_Temp", "Monitor_History_Caption",
            ("storage.temp", "Monitor_Cat_Storage", ChartColor.Primary));

        var network = Cat("Network");
        MakeGroup("net.speed", network, "Monitor_NetDown", "Monitor_History_Caption",
            ("net.down", "Monitor_NetDown", ChartColor.Primary),
            ("net.up", "Monitor_NetUp", ChartColor.Secondary));
    }

    private void MakeGroup(string groupId, MonitoringCategoryViewModel category, string titleKey,
        string captionKey, params (string SeriesId, string NameKey, ChartColor Color)[] series)
    {
        var group = new ChartGroup { Title = LocalizationManager.Instance.Get(titleKey), Caption = LocalizationManager.Instance.Get(captionKey) };
        category.AddChart(group);
        _groups[groupId] = group;
        foreach (var (seriesId, nameKey, color) in series)
            _series[seriesId] = group.AddSeries(LocalizationManager.Instance.Get(nameKey), color);
    }

    private void UpdateChartLocalization()
    {
        var l = LocalizationManager.Instance;
        SetGroup("ov.load", l.Get("Monitor_History_Load"), l.Get("Monitor_History_Caption"));
        SetGroup("ov.ram", l.Get("Monitor_History_Ram"), l.Get("Monitor_History_Caption"));
        SetGroup("cpu.load", l.Get("Monitor_History_Load"), l.Get("Monitor_History_Caption"));
        SetGroup("cpu.temp", l.Get("Monitor_History_Temp"), l.Get("Monitor_History_Caption"));
        SetGroup("cpu.clock", l.Get("Monitor_History_Clock"), l.Get("Monitor_History_Caption"));
        SetGroup("gpu.load", l.Get("Monitor_History_Load"), l.Get("Monitor_History_Caption"));
        SetGroup("gpu.temp", l.Get("Monitor_History_Temp"), l.Get("Monitor_History_Caption"));
        SetGroup("gpu.clock", l.Get("Monitor_History_Clock"), l.Get("Monitor_History_Caption"));
        SetGroup("gpu.vram", l.Get("Monitor_VramUsed"), l.Get("Monitor_History_Caption"));
        SetGroup("ram.usage", l.Get("Monitor_History_Ram"), l.Get("Monitor_History_Caption"));
        SetGroup("ram.used", $"{l.Get("Monitor_RamUsed")}, {l.Get("Unit_GB")}", l.Get("Monitor_History_Caption"));
        SetGroup("storage.activity", l.Get("Monitor_History_Activity"), l.Get("Monitor_History_Caption"));
        SetGroup("storage.temp", l.Get("Monitor_History_Temp"), l.Get("Monitor_History_Caption"));
        SetGroup("net.speed", $"{l.Get("Monitor_NetDown")} / {l.Get("Monitor_NetUp")}",
            $"{l.Get("Monitor_History_Caption")} · {l.Get("Unit_KBps")}");

        SetSeries("ov.cpu", l.Get("Monitor_Cat_Cpu"));
        SetSeries("ov.gpu", l.Get("Monitor_Cat_Gpu"));
        SetSeries("ov.ram", l.Get("Monitor_Cat_Ram"));
        SetSeries("cpu.load", l.Get("Monitor_Cat_Cpu"));
        SetSeries("cpu.temp", l.Get("Monitor_Cat_Cpu"));
        SetSeries("cpu.clock", l.Get("Monitor_Cat_Cpu"));
        SetSeries("gpu.load", l.Get("Monitor_Cat_Gpu"));
        SetSeries("gpu.temp", l.Get("Monitor_Cat_Gpu"));
        SetSeries("gpu.clock", l.Get("Monitor_Cat_Gpu"));
        SetSeries("gpu.vram", l.Get("Monitor_Cat_Gpu"));
        SetSeries("ram.usage", l.Get("Monitor_Cat_Ram"));
        SetSeries("ram.used", l.Get("Monitor_Cat_Ram"));
        SetSeries("storage.activity", l.Get("Monitor_Cat_Storage"));
        SetSeries("storage.temp", l.Get("Monitor_Cat_Storage"));
        SetSeries("net.down", l.Get("Monitor_NetDown"));
        SetSeries("net.up", l.Get("Monitor_NetUp"));
    }

    private void SetGroup(string id, string title, string caption)
    {
        if (!_groups.TryGetValue(id, out var group)) return;
        group.Title = title;
        group.Caption = caption;
    }

    private void SetSeries(string id, string name)
    {
        if (_series.TryGetValue(id, out var series))
            series.Name = name;
    }

    private static IEnumerable<SensorReading> WithoutNetworkNoise(IEnumerable<SensorReading> readings)
    {
        foreach (var s in readings)
        {
            if (MonitoringRules.Classify(s.HardwareType) == SensorCategory.Network && MonitoringRules.IsNetworkNoise(s.HardwareName)) continue;
            yield return s;
        }
    }

    private static SensorReading? FindByType(IEnumerable<SensorReading> readings, string sensorType, params string[] preferredNames)
    {
        var candidates = readings.Where(s => s.Value.HasValue && s.SensorType.Equals(sensorType, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var preferred in preferredNames)
        {
            var found = candidates.FirstOrDefault(s => s.SensorName.Contains(preferred, StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
        }
        return candidates.FirstOrDefault();
    }

    private static SensorReading? FindExact(IEnumerable<SensorReading> readings, string sensorType, params string[] names)
    {
        var candidates = readings.Where(s => s.Value.HasValue && s.SensorType.Equals(sensorType, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var name in names)
        {
            var found = candidates.FirstOrDefault(s => s.SensorName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
        }
        return null;
    }

    private static SensorReading? MaxClock(IEnumerable<SensorReading> readings)
        => readings.Where(s => s.Value.HasValue && s.Value > 0 && s.SensorType.Equals("Clock", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(s => s.Value)
            .FirstOrDefault();

    private static double? Value(SensorReading? reading) => reading?.Value;

    private static string Percent(double? value)
        => MonitoringRules.FormatNumber(value, "0.0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_Percent"));

    private static string Temperature(double? value)
        => MonitoringRules.FormatNumber(value, "0.0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_C"));

    private static string Mhz(double? value)
        => MonitoringRules.FormatNumber(value, "0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_MHz"));

    private static string Volts(double? value)
        => MonitoringRules.FormatNumber(value, "0.00", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_V"));

    private static string Watts(double? value)
        => MonitoringRules.FormatNumber(value, "0.0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_W"));

    private static string Rpm(double? value)
        => MonitoringRules.FormatNumber(value, "0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_Rpm"));

    private static string Gigabytes(double? value)
        => MonitoringRules.FormatNumber(value, "0.00", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_GB"));

    private static string Megabytes(double? value)
        => MonitoringRules.FormatNumber(value, "0", CultureInfo.CurrentCulture, LocalizationManager.Instance.Get("Unit_MB"));

    private string Combined(string categoryKey, string labelKey)
        => $"{LocalizationManager.Instance.Get(categoryKey)} · {LocalizationManager.Instance.Get(labelKey)}";

    private void UpdateSnapshot(IReadOnlyList<SensorReading> snapshot, bool push)
    {
        _last = snapshot;
        var data = WithoutNetworkNoise(snapshot).ToList();
        var cpu = data.Where(s => MonitoringRules.Classify(s.HardwareType) == SensorCategory.Cpu).ToList();
        var gpu = data.Where(s => MonitoringRules.Classify(s.HardwareType) == SensorCategory.Gpu).ToList();
        var memory = data.Where(s => MonitoringRules.Classify(s.HardwareType) == SensorCategory.Memory).ToList();
        var storage = data.Where(s => MonitoringRules.Classify(s.HardwareType) == SensorCategory.Storage).ToList();
        var network = data.Where(s => MonitoringRules.Classify(s.HardwareType) == SensorCategory.Network).ToList();

        UpdateOverview(cpu, gpu, memory, push);
        UpdateCpu(cpu, push);
        UpdateGpu(gpu, push);
        UpdateMemory(memory, push);
        UpdateStorage(storage, push);
        UpdateNetwork(network, push);
        UpdateSensors(data);

        foreach (var group in _groups.Values)
            group.RefreshHasData();
        foreach (var category in Categories)
            category.NotifyContentChanged();

        OnPropertyChanged(nameof(UpdatedText));
    }

    private void UpdateOverview(List<SensorReading> cpu, List<SensorReading> gpu, List<SensorReading> memory, bool push)
    {
        var metrics = new List<MonitorMetric>();
        var cpuLoad = FindByType(cpu, "Load", "CPU Total", "CPU Core Max");
        var cpuTemp = FindByType(cpu, "Temperature", "Tctl", "Tdie", "Package", "CPU");
        var gpuLoad = FindByType(gpu, "Load", "GPU Core");
        var gpuTemp = FindByType(gpu, "Temperature", "GPU Core");
        var memLoad = FindByType(FilterTotalMemory(memory), "Load", "Memory");
        var memUsed = FindExact(FilterTotalMemory(memory), "Data", "Memory Used");
        var memAvailable = FindExact(FilterTotalMemory(memory), "Data", "Memory Available");

        if (cpuLoad?.Value is float cl) metrics.Add(new MonitorMetric(Combined("Monitor_Cat_Cpu", "Monitor_Load"), Percent(cl)));
        if (cpuTemp?.Value is float ct) metrics.Add(new MonitorMetric(Combined("Monitor_Cat_Cpu", "Monitor_Temperature"), Temperature(ct)));
        if (gpuLoad?.Value is float gl) metrics.Add(new MonitorMetric(Combined("Monitor_Cat_Gpu", "Monitor_Load"), Percent(gl)));
        if (gpuTemp?.Value is float gt) metrics.Add(new MonitorMetric(Combined("Monitor_Cat_Gpu", "Monitor_Temperature"), Temperature(gt)));
        if (memUsed?.Value is float mu && memAvailable?.Value is float ma)
            metrics.Add(new MonitorMetric(
                LocalizationManager.Instance.Get("Monitor_RamUsage"),
                $"{Gigabytes(mu)} / {Gigabytes(mu + ma)}"));
        else if (memLoad?.Value is float ml)
            metrics.Add(new MonitorMetric(LocalizationManager.Instance.Get("Monitor_RamUsage"), Percent(ml)));

        Cat("Overview").SetMetrics(metrics);
        Cat("Overview").SetSensors(Array.Empty<SensorRow>());
        Push("ov.cpu", cpuLoad?.Value, push);
        Push("ov.gpu", gpuLoad?.Value, push);
        Push("ov.ram", memLoad?.Value, push);
    }

    private static IEnumerable<SensorReading> FilterTotalMemory(IEnumerable<SensorReading> memory)
        => memory.Where(s => s.HardwareName.Contains("Total Memory", StringComparison.OrdinalIgnoreCase)).ToList();

    private void UpdateCpu(List<SensorReading> cpu, bool push)
    {
        var metrics = new List<MonitorMetric>();
        var load = FindByType(cpu, "Load", "CPU Total", "CPU Core Max");
        var temp = FindByType(cpu, "Temperature", "Tctl", "Tdie", "Package", "CPU");
        var clock = MaxClock(cpu);
        var power = FindByType(cpu, "Power", "Package");
        var voltage = FindByType(cpu, "Voltage", "SVI2", "Core");

        if (cpu.Count > 0) metrics.Add(new MonitorMetric(Label("Monitor_Model"), cpu[0].HardwareName));
        if (load?.Value is float l) metrics.Add(new MonitorMetric(Label("Monitor_Load"), Percent(l)));
        if (temp?.Value is float t) metrics.Add(new MonitorMetric(Label("Monitor_Temperature"), Temperature(t)));
        if (clock?.Value is float c) metrics.Add(new MonitorMetric(Label("Monitor_Clock"), Mhz(c)));
        if (power?.Value is > 0.01f and float p) metrics.Add(new MonitorMetric(Label("Monitor_Power"), Watts(p)));
        if (voltage?.Value is float v) metrics.Add(new MonitorMetric(Label("Monitor_Voltage"), Volts(v)));

        Cat("Cpu").SetMetrics(metrics);
        Cat("Cpu").SetSensors(cpu.Select(s => new SensorRow(s)));
        Push("cpu.load", load?.Value, push);
        Push("cpu.temp", temp?.Value, push);
        Push("cpu.clock", clock?.Value, push);
    }

    private void UpdateGpu(List<SensorReading> gpu, bool push)
    {
        var metrics = new List<MonitorMetric>();
        var temp = FindByType(gpu, "Temperature", "GPU Core");
        var hotspot = FindByType(gpu, "Temperature", "Hot Spot", "Hotspot");
        var load = FindByType(gpu, "Load", "GPU Core");
        var clock = FindByType(gpu, "Clock", "GPU Core");
        var memClock = FindByType(gpu, "Clock", "GPU Memory");
        var fan = FindByType(gpu, "Fan", "GPU Fan");
        var voltage = FindByType(gpu, "Voltage", "GPU Core Voltage");
        var power = FindByType(gpu, "Power", "Package");
        var vram = FindByType(gpu, "SmallData", "GPU Memory Total");
        var vramUsed = FindByType(gpu, "SmallData", "GPU Memory Used");

        if (gpu.Count > 0) metrics.Add(new MonitorMetric(Label("Monitor_Model"), gpu[0].HardwareName));
        if (temp?.Value is float t) metrics.Add(new MonitorMetric(Label("Monitor_Temperature"), Temperature(t)));
        if (hotspot?.Value is float h) metrics.Add(new MonitorMetric(Label("Monitor_Hotspot"), Temperature(h)));
        if (load?.Value is float l) metrics.Add(new MonitorMetric(Label("Monitor_Load"), Percent(l)));
        if (clock?.Value is float c) metrics.Add(new MonitorMetric(Label("Monitor_Clock"), Mhz(c)));
        if (memClock?.Value is float mc) metrics.Add(new MonitorMetric(Label("Monitor_MemoryClock"), Mhz(mc)));
        if (fan?.Value is float f) metrics.Add(new MonitorMetric(Label("Monitor_Fan"), Rpm(f)));
        if (voltage?.Value is float v) metrics.Add(new MonitorMetric(Label("Monitor_Voltage"), Volts(v)));
        if (power?.Value is > 0.01f and float p) metrics.Add(new MonitorMetric(Label("Monitor_Power"), Watts(p)));
        if (vram?.Value is float vt && vramUsed?.Value is float vu)
            metrics.Add(new MonitorMetric(Label("Monitor_Vram"), $"{Megabytes(vu)} / {Megabytes(vt)}"));
        else if (vramUsed?.Value is float used)
            metrics.Add(new MonitorMetric(Label("Monitor_VramUsed"), Megabytes(used)));

        Cat("Gpu").SetMetrics(metrics);
        Cat("Gpu").SetSensors(gpu.Select(s => new SensorRow(s)));
        Push("gpu.load", load?.Value, push);
        Push("gpu.temp", temp?.Value, push);
        Push("gpu.clock", clock?.Value, push);
        Push("gpu.vram", vramUsed?.Value, push);
    }

    private void UpdateMemory(List<SensorReading> memory, bool push)
    {
        var total = FilterTotalMemory(memory).ToList();
        var source = total.Count > 0 ? total : memory;
        var used = FindExact(source, "Data", "Memory Used");
        var available = FindExact(source, "Data", "Memory Available");
        var load = FindByType(source, "Load", "Memory");
        var metrics = new List<MonitorMetric>();
        if (used?.Value is float u && available?.Value is float a)
            metrics.Add(new MonitorMetric(Label("Monitor_RamTotal"), Gigabytes(u + a)));
        if (used?.Value is float u2) metrics.Add(new MonitorMetric(Label("Monitor_RamUsed"), Gigabytes(u2)));
        if (available?.Value is float a2) metrics.Add(new MonitorMetric(Label("Monitor_RamAvailable"), Gigabytes(a2)));
        if (load?.Value is float l) metrics.Add(new MonitorMetric(Label("Monitor_RamUsage"), Percent(l)));

        Cat("Ram").SetMetrics(metrics);
        Cat("Ram").SetSensors(memory.Select(s => new SensorRow(s)));
        Push("ram.usage", load?.Value, push);
        Push("ram.used", used?.Value, push);
    }

    private void UpdateStorage(List<SensorReading> storage, bool push)
    {
        var metrics = new List<MonitorMetric>();
        SensorReading? tempForChart = null;
        SensorReading? activityForChart = null;

        foreach (var group in storage.GroupBy(s => s.HardwareName).Take(4))
        {
            var list = group.ToList();
            var hw = group.Key;
            var temp = FindByType(list, "Temperature");
            if (temp is not null)
            {
                metrics.Add(new MonitorMetric($"{hw} · {LocalizationManager.Instance.Get("Monitor_Temperature")}", Temperature(temp.Value)));
                tempForChart ??= temp;
            }

            var usedSpace = FindExact(list, "Load", "Used Space");
            if (usedSpace is not null)
                metrics.Add(new MonitorMetric($"{hw} · {LocalizationManager.Instance.Get("Monitor_DiskUsed")}", Percent(usedSpace.Value)));

            var activity = list.Where(s => s.Value.HasValue && s.SensorType.Equals("Load", StringComparison.OrdinalIgnoreCase) && !s.SensorName.Contains("Used Space", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(s => s.SensorName.Contains("Total", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();
            if (activity is not null)
            {
                metrics.Add(new MonitorMetric($"{hw} · {LocalizationManager.Instance.Get("Monitor_DiskActivity")}", Percent(activity.Value)));
                activityForChart ??= activity;
            }

            var read = FindThroughput(list, "Read");
            if (read?.Value is float r)
                metrics.Add(new MonitorMetric($"{hw} · {LocalizationManager.Instance.Get("Monitor_DiskRead")}", SensorRow.FormatSpeed(r)));
            var write = FindThroughput(list, "Write");
            if (write?.Value is float w)
                metrics.Add(new MonitorMetric($"{hw} · {LocalizationManager.Instance.Get("Monitor_DiskWrite")}", SensorRow.FormatSpeed(w)));
        }

        if (metrics.Count == 0)
        {
            foreach (var reading in storage.Take(4))
                metrics.Add(new MonitorMetric($"{reading.HardwareName} · {reading.SensorName}", SensorRow.FormatReading(reading)));
        }

        Cat("Storage").SetMetrics(metrics);
        Cat("Storage").SetSensors(storage.Select(s => new SensorRow(s)));
        Push("storage.activity", activityForChart?.Value, push);
        Push("storage.temp", tempForChart?.Value, push);
    }

    private static SensorReading? FindThroughput(IEnumerable<SensorReading> readings, string direction)
        => readings.Where(s => s.Value.HasValue &&
                               s.SensorType.Equals("Throughput", StringComparison.OrdinalIgnoreCase) &&
                               s.SensorName.Contains(direction, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();

    private static int NetworkPreference(string name)
    {
        if (name.StartsWith("Ethernet", StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Беспроводная", StringComparison.OrdinalIgnoreCase)) return 1;
        if (name.Contains("singbox", StringComparison.OrdinalIgnoreCase)) return 2;
        return 3;
    }

    private void UpdateNetwork(List<SensorReading> network, bool push)
    {
        var activeGroups = network
            .GroupBy(s => s.HardwareName)
            .Where(g => g.Any(s => s.Value.HasValue && (
                (s.SensorType.Equals("Throughput", StringComparison.OrdinalIgnoreCase) && s.Value > 0) ||
                (s.SensorType.Equals("Data", StringComparison.OrdinalIgnoreCase) && s.Value > 0.01f))))
            .OrderBy(g => NetworkPreference(g.Key))
            .ThenBy(g => g.Key)
            .ToList();

        var metrics = new List<MonitorMetric>();
        SensorReading? down = null;
        SensorReading? up = null;
        SensorReading? downloaded = null;
        SensorReading? uploaded = null;

        if (activeGroups.Count > 0)
        {
            var primary = activeGroups[0].ToList();
            var primaryName = activeGroups[0].Key;
            down = FindExact(primary, "Throughput", "Download Speed");
            up = FindExact(primary, "Throughput", "Upload Speed");
            downloaded = FindExact(primary, "Data", "Data Downloaded");
            uploaded = FindExact(primary, "Data", "Data Uploaded");

            metrics.Add(new MonitorMetric(Label("Monitor_NetInterface"), primaryName));
            if (down?.Value is float d) metrics.Add(new MonitorMetric(Label("Monitor_NetDown"), SensorRow.FormatSpeed(d)));
            if (up?.Value is float u) metrics.Add(new MonitorMetric(Label("Monitor_NetUp"), SensorRow.FormatSpeed(u)));
            if (downloaded?.Value is float rd) metrics.Add(new MonitorMetric(Label("Monitor_NetReceived"), Gigabytes(rd)));
            if (uploaded?.Value is float sd) metrics.Add(new MonitorMetric(Label("Monitor_NetSent"), Gigabytes(sd)));
        }

        Cat("Network").SetMetrics(metrics);
        Cat("Network").SetSensors(activeGroups.SelectMany(g => g).Select(s => new SensorRow(s)));
        Push("net.down", down?.Value / 1024.0, push);
        Push("net.up", up?.Value / 1024.0, push);
    }

    private void UpdateSensors(List<SensorReading> data)
    {
        var sensors = Cat("Sensors");
        sensors.SetMetrics(Array.Empty<MonitorMetric>());
        sensors.SetSensors(data.Select(s => new SensorRow(s)));
    }

    private static string Label(string key) => LocalizationManager.Instance.Get(key);

    private void Push(string seriesId, double? value, bool push)
    {
        if (!push || !_series.TryGetValue(seriesId, out var series)) return;
        series.Push(value);
    }

    private void ClearCharts()
    {
        foreach (var group in _groups.Values)
            group.Clear();
    }

    private void Start()
    {
        if (IsRunning) return;
        ClearCharts();
        _lastUpdatedAt = null;
        _monitor.Start();
        IsRunning = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Refresh();
        CommandManager.InvalidateRequerySuggested();
    }

    private void Stop()
    {
        _timer?.Stop();
        _timer = null;
        _monitor.Stop();
        IsRunning = false;
        CommandManager.InvalidateRequerySuggested();
    }

    private void Refresh()
    {
        _lastUpdatedAt = DateTime.Now;
        UpdateSnapshot(_monitor.GetSnapshot(), push: true);
    }

    protected override void OnLanguageChanged()
    {
        UpdateChartLocalization();
        UpdateSnapshot(_last, push: false);
    }

    public void Dispose() => Stop();
}
