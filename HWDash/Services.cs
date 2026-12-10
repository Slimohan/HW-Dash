using System.IO;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace HWDash;

public sealed class HardwareService : IDisposable
{
    Computer? _computer;
    public List<IHardware> All { get; } = new();

    public Task OpenAsync() => Task.Run(() =>
    {
        _computer = new Computer
        {
            IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsMotherboardEnabled = true,
            IsControllerEnabled = true, IsNetworkEnabled = true, IsStorageEnabled = true,
            IsBatteryEnabled = true, IsPsuEnabled = true
        };
        _computer.Open();
        foreach (var h in _computer.Hardware) Flatten(h);
        UpdateAll();
    });

    void Flatten(IHardware h)
    {
        All.Add(h);
        foreach (var s in h.SubHardware) Flatten(s);
    }

    public void UpdateAll()
    {
        foreach (var h in All)
        {
            try { h.Update(); } catch { /* a misbehaving driver must not kill the monitor */ }
        }
    }

    public void Dispose() { try { _computer?.Close(); } catch { } }
}

public class Settings
{
    public bool Fahrenheit { get; set; }
    public int IntervalMs { get; set; } = 1000;
    public bool Topmost { get; set; }
    public int Page { get; set; }
    public bool HideSummary { get; set; }
    public List<string> HiddenTiles { get; set; } = new();
    public List<string> Pinned { get; set; } = new();

    static string PathFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HWDash", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathFile)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathFile)!);
            File.WriteAllText(PathFile, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}

public sealed class CsvLogger : IDisposable
{
    readonly StreamWriter _w;
    readonly List<SensorVM> _cols;
    public string FilePath { get; }

    public CsvLogger(IEnumerable<SensorVM> sensors)
    {
        _cols = sensors.ToList();
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HWDash", "logs");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, $"hwdash-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
        _w = new StreamWriter(FilePath, false, new UTF8Encoding(true)) { AutoFlush = true };
        _w.WriteLine("Time," + string.Join(",", _cols.Select(c => Q($"{c.HardwareName} | {c.Name} [{c.Type}]"))));
    }

    static string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

    public void Write()
    {
        var sb = new StringBuilder(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        foreach (var c in _cols)
        {
            sb.Append(',');
            if (c.Current is double d) sb.Append(d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }
        _w.WriteLine(sb.ToString());
    }

    public void Dispose() => _w.Dispose();
}
