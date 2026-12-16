using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using LibreHardwareMonitor.Hardware;

namespace HWDash;

public abstract class Notify : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class Theme
{
    static SolidColorBrush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    public static readonly Brush Ok = B("#3DDC97");
    public static readonly Brush Warn = B("#FFB454");
    public static readonly Brush Hot = B("#FF5C6C");
    public static readonly Brush Neutral = B("#4CC2FF");
    public static Brush ForLevel(int level) => level switch { >= 2 => Hot, 1 => Warn, _ => Ok };
    public static Brush Accent(string hex) => B(hex);
}

/// <summary>Number formatting, units and severity rules for sensor values.</summary>
public static class Fmt
{
    public static bool Fahrenheit;

    public static string Bytes(double v)
    {
        string[] u = { "B/s", "KB/s", "MB/s", "GB/s" };
        int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {u[i]}";
    }

    public static string Value(SensorType t, double v)
    {
        var c = CultureInfo.CurrentCulture;
        switch (t)
        {
            case SensorType.Temperature:
                return Fahrenheit ? string.Format(c, "{0:0.#} °F", v * 9 / 5 + 32) : string.Format(c, "{0:0.#} °C", v);
            case SensorType.Load: case SensorType.Control: case SensorType.Level: case SensorType.Humidity:
                return string.Format(c, "{0:0.#} %", v);
            case SensorType.Voltage: return string.Format(c, "{0:0.000} V", v);
            case SensorType.Current: return string.Format(c, "{0:0.000} A", v);
            case SensorType.Power: return string.Format(c, "{0:0.#} W", v);
            case SensorType.Clock: return v >= 1000 ? string.Format(c, "{0:0.00} GHz", v / 1000) : string.Format(c, "{0:0} MHz", v);
            case SensorType.Frequency: return string.Format(c, "{0:0.#} Hz", v);
            case SensorType.Fan: return string.Format(c, "{0:0} RPM", v);
            case SensorType.Flow: return string.Format(c, "{0:0.#} L/h", v);
            case SensorType.Factor: return string.Format(c, "{0:0.###}", v);
            case SensorType.Data: return string.Format(c, "{0:0.#} GB", v);
            case SensorType.SmallData: return v >= 1024 ? string.Format(c, "{0:0.0} GB", v / 1024) : string.Format(c, "{0:0} MB", v);
            case SensorType.Throughput: return Bytes(v);
            case SensorType.Energy: return v >= 1000 ? string.Format(c, "{0:0.0} Wh", v / 1000) : string.Format(c, "{0:0} mWh", v);
            case SensorType.Noise: return string.Format(c, "{0:0.#} dBA", v);
            case SensorType.Conductivity: return string.Format(c, "{0:0.#} µS/cm", v);
            case SensorType.TimeSpan:
                var ts = TimeSpan.FromSeconds(v);
                return ts.TotalHours >= 1 ? $"{(int)ts.TotalHours}h {ts.Minutes}m" : $"{ts.Minutes}m {ts.Seconds}s";
            default: return v.ToString("0.##", c);
        }
    }

    /// <summary>0 = fine, 1 = warm, 2 = hot.</summary>
    public static int Level(SensorType t, double v) => t switch
    {
        SensorType.Temperature => v >= 85 ? 2 : v >= 70 ? 1 : 0,
        SensorType.Load => v >= 97 ? 2 : v >= 85 ? 1 : 0,
        _ => 0
    };

    public static string TypeTitle(SensorType t) => t switch
    {
        SensorType.Temperature => "Temperatures",
        SensorType.Load => "Utilization",
        SensorType.Power => "Power",
        SensorType.Clock => "Clocks",
        SensorType.Fan => "Fans",
        SensorType.Voltage => "Voltages",
        SensorType.Current => "Currents",
        SensorType.Control => "Fan / Pump Control",
        SensorType.Level => "Levels",
        SensorType.Data => "Data",
        SensorType.SmallData => "Memory Data",
        SensorType.Throughput => "Throughput",
        SensorType.Factor => "Factors",
        SensorType.Energy => "Energy",
        SensorType.Flow => "Flow",
        SensorType.Frequency => "Frequency",
        SensorType.TimeSpan => "Time",
        _ => t.ToString()
    };

    static readonly SensorType[] Order =
    {
        SensorType.Temperature, SensorType.Load, SensorType.Power, SensorType.Clock, SensorType.Fan, SensorType.Control,
        SensorType.Voltage, SensorType.Current, SensorType.Level, SensorType.Data, SensorType.SmallData,
        SensorType.Throughput, SensorType.Energy, SensorType.Factor, SensorType.Flow, SensorType.Frequency, SensorType.TimeSpan
    };
    public static int OrderOf(SensorType t) { int i = Array.IndexOf(Order, t); return i < 0 ? 99 : i; }
}

public class SensorVM : Notify
{
    const int HistoryLen = 90;
    readonly Queue<double> _hist = new();
    string _value = "–", _min = "–", _max = "–";
    double _pct; int _level; double[] _history = Array.Empty<double>(); bool _visible = true;
    double? _minV, _maxV, _cur;

    public SensorVM(ISensor sensor, string hardwareName, string hardwareId)
    {
        Sensor = sensor; HardwareName = hardwareName; HardwareId = hardwareId;
        Name = sensor.Name; Type = sensor.SensorType; Id = sensor.Identifier.ToString();
    }
    public ISensor Sensor { get; }
    public string HardwareName { get; }
    public string HardwareId { get; }
    public string FlatName => $"{HardwareName}  ·  {Name}";
    bool _pinned;
    public Action<SensorVM>? PinChanged { get; set; }
    public bool IsPinned { get => _pinned; set { if (Set(ref _pinned, value)) PinChanged?.Invoke(this); } }
    public void SetPinnedSilently(bool v) { _pinned = v; Raise(nameof(IsPinned)); }
    public string Name { get; }
    public string TypeLabel => Fmt.TypeTitle(Type);
    public string Id { get; }
    public SensorType Type { get; }
    /// <summary>
    /// Drives and DIMMs also publish temperature *limits* (e.g. "Critical Temperature", "Warning Temperature")
    /// and settings such as "Temperature Sensor Resolution" as temperature sensors. They are thresholds,
    /// not live readings, so they must never count as the hottest sensor or raise an alert.
    /// </summary>
    public static bool IsLimitName(string name) =>
        name.Contains("Critical", StringComparison.OrdinalIgnoreCase) || name.Contains("Warning", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Resolution", StringComparison.OrdinalIgnoreCase) || name.Contains("Threshold", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Limit", StringComparison.OrdinalIgnoreCase) || name.Contains("Trip", StringComparison.OrdinalIgnoreCase);
    public bool IsLimit => Type == SensorType.Temperature && IsLimitName(Name);
    public double? Current => _cur;
    public double? MinValue => _minV;
    public double? MaxValue => _maxV;
    public string ValueText { get => _value; private set => Set(ref _value, value); }
    public string MinText { get => _min; private set => Set(ref _min, value); }
    public string MaxText { get => _max; private set => Set(ref _max, value); }
    public double Pct { get => _pct; private set => Set(ref _pct, value); }
    public int Level { get => _level; private set => Set(ref _level, value); }
    public double[] History { get => _history; private set => Set(ref _history, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public bool HasValue => _cur.HasValue;

    static double Floor(SensorType t) => t switch
    {
        SensorType.Voltage => 1.5, SensorType.Current => 1, SensorType.Power => 10, SensorType.Clock => 1000,
        SensorType.Fan => 1000, SensorType.Frequency => 100, SensorType.Flow => 10, SensorType.Data => 1,
        SensorType.SmallData => 100, SensorType.Throughput => 1e6, SensorType.Energy => 1000,
        SensorType.Noise => 40, SensorType.TimeSpan => 3600, _ => 1
    };

    public void ResetMinMax() { _minV = _maxV = _cur; MinText = MaxText = _cur is double d ? Fmt.Value(Type, d) : "–"; }

    public void Refresh()
    {
        var raw = Sensor.Value;
        if (raw is null || float.IsNaN(raw.Value) || float.IsInfinity(raw.Value))
        {
            if (_cur is null) return;
            ValueText = "–"; return;
        }
        double d = raw.Value;
        _cur = d;
        _minV = _minV is null ? d : Math.Min(_minV.Value, d);
        _maxV = _maxV is null ? d : Math.Max(_maxV.Value, d);
        ValueText = Fmt.Value(Type, d);
        MinText = Fmt.Value(Type, _minV.Value);
        MaxText = Fmt.Value(Type, _maxV.Value);
        Level = IsLimit ? 0 : Fmt.Level(Type, d);
        Pct = Math.Clamp(Type switch
        {
            SensorType.Load or SensorType.Control or SensorType.Level or SensorType.Humidity => d / 100,
            SensorType.Temperature => d / 105,
            _ => d / Math.Max(_maxV.Value, Floor(Type))
        }, 0, 1);
        _hist.Enqueue(d);
        while (_hist.Count > HistoryLen) _hist.Dequeue();
        History = _hist.ToArray();
    }

    public bool Matches(string text, string typeFilter)
    {
        if (typeFilter != "All" && Fmt.TypeTitle(Type) != typeFilter) return false;
        if (string.IsNullOrWhiteSpace(text)) return true;
        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (!(Name.Contains(part, StringComparison.OrdinalIgnoreCase) ||
                  HardwareName.Contains(part, StringComparison.OrdinalIgnoreCase) ||
                  Fmt.TypeTitle(Type).Contains(part, StringComparison.OrdinalIgnoreCase))) return false;
        return true;
    }
}

public class GroupVM : Notify
{
    bool _visible = true;
    public string Title { get; init; } = "";
    public SensorType Type { get; init; }
    public ObservableCollection<SensorVM> Sensors { get; } = new();
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
}

public class HardwareVM : Notify
{
    bool _expanded = true, _visible = true;
    string _temp = "", _load = ""; int _tempLevel;
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Badge { get; init; } = "";
    public string Kind { get; init; } = "";
    public Brush Accent { get; init; } = Theme.Neutral;
    public ObservableCollection<GroupVM> Groups { get; } = new();
    public IEnumerable<SensorVM> Sensors => Groups.SelectMany(g => g.Sensors);
    public bool IsExpanded { get => _expanded; set => Set(ref _expanded, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public string TempText { get => _temp; private set => Set(ref _temp, value); }
    public int TempLevel { get => _tempLevel; private set => Set(ref _tempLevel, value); }
    public string LoadText { get => _load; private set => Set(ref _load, value); }
    public int SensorCount => Sensors.Count();

    static readonly string[] LoadNames = { "CPU Total", "GPU Core", "Memory", "Total Activity", "Used Space", "Charge Level" };

    public void RefreshHeadline()
    {
        SensorVM? hot = null;
        foreach (var s in Sensors)
            if (s.Type == SensorType.Temperature && !s.IsLimit && s.Current is double c && (hot is null || c > hot.Current)) hot = s;
        TempText = hot?.ValueText ?? "";
        TempLevel = hot?.Level ?? 0;
        SensorVM? load = null;
        foreach (var n in LoadNames)
        {
            load = Sensors.FirstOrDefault(s => s.Name == n && s.HasValue && (s.Type == SensorType.Load || s.Type == SensorType.Level));
            if (load != null) break;
        }
        LoadText = load is null ? "" : $"{load.ValueText}";
    }

    public void ApplyFilter(string text, string typeFilter, Func<HardwareVM, SensorVM, bool>? allow = null)
    {
        bool any = false;
        foreach (var g in Groups)
        {
            bool gAny = false;
            foreach (var s in g.Sensors) { s.Visible = s.Matches(text, typeFilter) && (allow?.Invoke(this, s) ?? true); gAny |= s.Visible; }
            g.Visible = gAny; any |= gAny;
        }
        Visible = any;
    }
}

public class StatVM : Notify
{
    string _value = "–";
    public StatVM(string label, Func<string?> read) { Label = label; Read = read; }
    public string Label { get; }
    public Func<string?> Read { get; }
    public string Value { get => _value; private set => Set(ref _value, value); }
    public void Refresh() => Value = Read() ?? "–";
}

public class TileVM : Notify
{
    double _ringPct; string _ringText = "–", _headText = "–"; int _ringLevel, _headLevel;
    bool _enabled = true;
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string Badge { get; init; } = "";
    public string Key => Badge + ":" + Title;
    public HashSet<string> HardwareIds { get; } = new();
    public SensorType? FocusType { get; set; }
    public Action<TileVM>? EnabledChanged { get; set; }
    public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) EnabledChanged?.Invoke(this); } }
    public Brush Accent { get; init; } = Theme.Neutral;
    public string RingLabel { get; init; } = "";
    public string HeadLabel { get; init; } = "";
    public Func<double?>? RingRead { get; init; }
    public Func<double, int>? RingLevelFn { get; init; }
    public Func<(string text, int level)?>? HeadRead { get; init; }
    public bool HasRing => RingRead != null;
    public bool HasHeadline => HeadRead != null;
    public ObservableCollection<StatVM> Stats { get; } = new();

    public double RingPct { get => _ringPct; private set => Set(ref _ringPct, value); }
    public string RingText { get => _ringText; private set => Set(ref _ringText, value); }
    public int RingLevel { get => _ringLevel; private set => Set(ref _ringLevel, value); }
    public string HeadText { get => _headText; private set => Set(ref _headText, value); }
    public int HeadLevel { get => _headLevel; private set => Set(ref _headLevel, value); }

    public void Refresh()
    {
        if (RingRead != null)
        {
            var v = RingRead();
            if (v is double d)
            {
                RingPct = Math.Clamp(d / 100, 0, 1);
                RingText = $"{d:0}%";
                RingLevel = RingLevelFn?.Invoke(d) ?? Fmt.Level(SensorType.Load, d);
            }
            else { RingPct = 0; RingText = "–"; RingLevel = 0; }
        }
        if (HeadRead != null)
        {
            var h = HeadRead();
            HeadText = h?.text ?? "–"; HeadLevel = h?.level ?? 0;
        }
        foreach (var s in Stats) s.Refresh();
    }
}
