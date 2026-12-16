using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Input;
using LibreHardwareMonitor.Hardware;

namespace HWDash;

public class RelayCommand : ICommand
{
    readonly Action _run;
    public RelayCommand(Action run) => _run = run;
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? p) => true;
    public void Execute(object? p) => _run();
}

public record IntervalOption(string Label, int Ms);

public class AppVM : Notify
{
    readonly HardwareService _svc = new();
    readonly Settings _settings = Settings.Load();
    CsvLogger? _logger;
    bool _loading = true, _paused, _logging, _topmost, _fahrenheit;
    int _interval, _page;
    string _search = "", _typeFilter = "All", _status = "Starting sensors…";
    string _hottest = "–", _alerts = "All clear", _logPath = "";
    int _hottestLevel, _alertLevel;
    bool _disposed;

    public AppVM()
    {
        _fahrenheit = _settings.Fahrenheit; Fmt.Fahrenheit = _fahrenheit;
        _interval = _settings.IntervalMs; _topmost = _settings.Topmost; _page = _settings.Page;
        IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        MachineName = Environment.MachineName;
        OsName = RuntimeInformation.OSDescription;
        ResetCommand = new RelayCommand(ResetMinMax);
        RestartAdminCommand = new RelayCommand(App.RestartElevated);
        InstallDriverCommand = new RelayCommand(PawnIO.Install);
        DriverOutdated = PawnIO.IsOutdated;
        ShowDriverBanner = !PawnIO.IsInstalled;
        ExpandAllCommand = new RelayCommand(() => { foreach (var h in Hardware) h.IsExpanded = true; });
        CollapseAllCommand = new RelayCommand(() => { foreach (var h in Hardware) h.IsExpanded = false; });
        OpenLogsCommand = new RelayCommand(() =>
        {
            var dir = System.IO.Path.GetDirectoryName(_logPath) ??
                      System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HWDash", "logs");
            System.IO.Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        });
    }

    public bool IsAdmin { get; }
    public string MachineName { get; }
    public string OsName { get; }
    public ObservableCollection<HardwareVM> Hardware { get; } = new();
    public ObservableCollection<TileVM> Tiles { get; } = new();
    public ObservableCollection<string> TypeFilters { get; } = new() { "All" };
    public IntervalOption[] Intervals { get; } =
    {
        new("0.5 s", 500), new("1 s", 1000), new("2 s", 2000), new("5 s", 5000), new("10 s", 10000)
    };

    public ICommand ResetCommand { get; }
    public ICommand RestartAdminCommand { get; }
    public ICommand InstallDriverCommand { get; }
    public ICommand ExpandAllCommand { get; }
    public ICommand CollapseAllCommand { get; }
    public ICommand OpenLogsCommand { get; }
    public ICommand ShowAllCommand => new RelayCommand(ShowAll);
    public ICommand ClearPinsCommand => new RelayCommand(() => { foreach (var s in Pinned.ToList()) s.IsPinned = false; });
    public ICommand ShowAllTilesCommand => new RelayCommand(() => { foreach (var t in Tiles) t.Enabled = true; SummaryVisible = true; });

    public bool Loading { get => _loading; private set { if (Set(ref _loading, value)) Raise(nameof(NotLoading)); } }
    public bool NotLoading => !_loading;
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Hottest { get => _hottest; private set => Set(ref _hottest, value); }
    public int HottestLevel { get => _hottestLevel; private set => Set(ref _hottestLevel, value); }
    public string Alerts { get => _alerts; private set => Set(ref _alerts, value); }
    public int AlertLevel { get => _alertLevel; private set => Set(ref _alertLevel, value); }
    public string Uptime => FormatUptime();
    public int SensorTotal { get; private set; }
    public bool ShowAdminBanner => !IsAdmin;
    public bool ShowDriverBanner { get; }
    public bool DriverOutdated { get; }
    public string DriverBannerText => DriverOutdated
        ? "The PawnIO driver is out of date. CPU temperatures, power, clocks and motherboard sensors can't be read until it's updated."
        : "The PawnIO driver isn't installed. CPU temperatures, power, clocks and motherboard sensors can't be read without it.";
    public string DriverButtonText => DriverOutdated ? "Update driver" : "Install driver";

    public int Page
    {
        get => _page;
        set { if (Set(ref _page, value)) { Raise(nameof(IsOverview)); Raise(nameof(IsSensors)); Raise(nameof(IsSettings)); _settings.Page = value; _settings.Save(); } }
    }
    public bool IsOverview { get => _page == 0; set { if (value) Page = 0; } }
    public bool IsSensors { get => _page == 1; set { if (value) Page = 1; } }
    public bool IsSettings { get => _page == 2; set { if (value) Page = 2; } }

    public bool Fahrenheit
    {
        get => _fahrenheit;
        set { if (Set(ref _fahrenheit, value)) { Fmt.Fahrenheit = value; _settings.Fahrenheit = value; _settings.Save(); RefreshAll(); } }
    }
    public int IntervalMs
    {
        get => _interval;
        set { if (Set(ref _interval, value)) { _settings.IntervalMs = value; _settings.Save(); } }
    }
    public bool Paused { get => _paused; set => Set(ref _paused, value); }
    public bool Topmost
    {
        get => _topmost;
        set { if (Set(ref _topmost, value)) { _settings.Topmost = value; _settings.Save(); } }
    }
    public bool Logging
    {
        get => _logging;
        set
        {
            if (!Set(ref _logging, value)) return;
            if (value)
            {
                try { _logger = new CsvLogger(Hardware.SelectMany(h => h.Sensors)); _logPath = _logger.FilePath; Raise(nameof(LogPath)); }
                catch (Exception ex) { _logging = false; Raise(); Status = "Could not start log: " + ex.Message; }
            }
            else { _logger?.Dispose(); _logger = null; }
        }
    }
    public string LogPath { get => _logPath; }
    public string Search { get => _search; set { if (Set(ref _search, value)) ApplyFilter(); } }
    public string TypeFilter { get => _typeFilter; set { if (Set(ref _typeFilter, value ?? "All")) ApplyFilter(); } }

    void ApplyFilter() { foreach (var h in Hardware) h.ApplyFilter(_search, _typeFilter, FocusAllows); UpdateFlat(); }

    void ResetMinMax() { foreach (var h in Hardware) foreach (var s in h.Sensors) s.ResetMinMax(); }

    static string FormatUptime()
    {
        var t = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return t.TotalDays >= 1 ? $"{(int)t.TotalDays}d {t.Hours}h {t.Minutes}m" : $"{t.Hours}h {t.Minutes}m";
    }

    // ───────────────────────── startup / loop ─────────────────────────

    public async Task StartAsync()
    {
        try
        {
            await _svc.OpenAsync();
            Build();
            Loading = false;
            Status = $"{SensorTotal} sensors on {Hardware.Count} devices";
            RefreshAll();
        }
        catch (Exception ex)
        {
            Loading = false;
            Status = "Sensor initialisation failed: " + ex.Message;
            return;
        }
        while (!_disposed)
        {
            await Task.Delay(Math.Max(200, _interval));
            if (_disposed) break;
            if (_paused) continue;
            await Task.Run(_svc.UpdateAll);
            RefreshAll();
        }
    }

    void RefreshAll()
    {
        if (Loading) return;
        foreach (var h in Hardware)
        {
            foreach (var s in h.Sensors) s.Refresh();
            h.RefreshHeadline();
        }
        foreach (var t in Tiles) t.Refresh();
        UpdateSummary();
        if (IsFlat) UpdateFlat();
        Raise(nameof(Uptime));
        if (_logging && _logger != null) { try { _logger.Write(); } catch { } }
    }

    void UpdateSummary()
    {
        SensorVM? hot = null; int warm = 0, hotCount = 0, active = 0;
        foreach (var h in Hardware)
            foreach (var s in h.Sensors)
            {
                if (s.HasValue) active++;
                if (s.Level == 1) warm++; else if (s.Level >= 2) hotCount++;
                if (s.Type == SensorType.Temperature && !s.IsLimit && s.Current is double c && (hot is null || c > hot.Current)) hot = s;
            }
        Hottest = hot is null ? "–" : hot.ValueText;
        HottestLevel = hot?.Level ?? 0;
        HottestName = hot is null ? "No temperature sensors" : $"{hot.HardwareName} · {hot.Name}";
        Raise(nameof(HottestName));
        if (hotCount > 0) { Alerts = $"{hotCount} critical"; AlertLevel = 2; }
        else if (warm > 0) { Alerts = $"{warm} warm"; AlertLevel = 1; }
        else { Alerts = "All clear"; AlertLevel = 0; }
        ActiveSensors = $"{active} of {SensorTotal} reporting";
        Raise(nameof(ActiveSensors));
    }
    public string HottestName { get; private set; } = "";
    public string ActiveSensors { get; private set; } = "";

    // ───────────────────────── model building ─────────────────────────

    static (string badge, string kind, string color) Describe(IHardware h) => h.HardwareType switch
    {
        HardwareType.Cpu => ("CPU", "Processor", "#4CC2FF"),
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => ("GPU", "Graphics", "#A78BFA"),
        HardwareType.Memory => ("RAM", "Memory", "#34D399"),
        HardwareType.Motherboard => ("MB", "Motherboard", "#FBBF24"),
        HardwareType.SuperIO => ("I/O", "Super I/O chip", "#FBBF24"),
        HardwareType.EmbeddedController => ("EC", "Embedded controller", "#FBBF24"),
        HardwareType.Storage => ("SSD", "Storage", "#F472B6"),
        HardwareType.Network => ("NET", "Network adapter", "#60A5FA"),
        HardwareType.Battery => ("BAT", "Battery", "#A3E635"),
        HardwareType.Cooler => ("FAN", "Cooler", "#22D3EE"),
        HardwareType.Psu => ("PSU", "Power supply", "#FB923C"),
        _ => ("HW", h.HardwareType.ToString(), "#94A3B8")
    };

    void Build()
    {
        var types = new HashSet<string>();
        foreach (var h in _svc.All)
        {
            var sensors = h.Sensors.OrderBy(s => Fmt.OrderOf(s.SensorType)).ThenBy(s => s.Index).ToList();
            if (sensors.Count == 0) continue;
            var (badge, kind, color) = Describe(h);
            var vm = new HardwareVM { Id = h.Identifier.ToString(), Name = h.Name, Badge = badge, Kind = kind, Accent = Theme.Accent(color) };
            foreach (var grp in sensors.GroupBy(s => s.SensorType))
            {
                var g = new GroupVM { Title = Fmt.TypeTitle(grp.Key), Type = grp.Key };
                foreach (var s in grp)
                {
                    var sv = new SensorVM(s, h.Name, h.Identifier.ToString());
                    if (_settings.Pinned.Contains(sv.Id)) sv.SetPinnedSilently(true);
                    g.Sensors.Add(sv);
                }
                vm.Groups.Add(g);
                types.Add(g.Title);
            }
            Hardware.Add(vm);
            SensorTotal += sensors.Count;
        }
        foreach (var t in types.OrderBy(t => t)) TypeFilters.Add(t);
        BuildTiles();
        Raise(nameof(SensorTotal));
        // pinned sensors keep the order they were pinned in
        foreach (var id in _settings.Pinned.ToList())
        {
            var sv = Hardware.SelectMany(h => h.Sensors).FirstOrDefault(s => s.Id == id);
            if (sv != null) { Pinned.Add(sv); } else _settings.Pinned.Remove(id);
        }
        foreach (var sv in Hardware.SelectMany(h => h.Sensors)) sv.PinChanged = OnPinChanged;
        Raise(nameof(HasPinned));
    }

    void AddTile(TileVM t, IHardware h) => AddTile(t, new[] { h });
    void AddTile(TileVM t, IEnumerable<IHardware> hws)
    {
        foreach (var h in hws) t.HardwareIds.Add(h.Identifier.ToString());
        t.Enabled = !_settings.HiddenTiles.Contains(t.Key);
        t.EnabledChanged = x =>
        {
            _settings.HiddenTiles.Remove(x.Key);
            if (!x.Enabled) _settings.HiddenTiles.Add(x.Key);
            _settings.Save();
        };
        Tiles.Add(t);
    }

    void OnPinChanged(SensorVM s)
    {
        if (s.IsPinned) { if (!Pinned.Contains(s)) Pinned.Add(s); if (!_settings.Pinned.Contains(s.Id)) _settings.Pinned.Add(s.Id); }
        else { Pinned.Remove(s); _settings.Pinned.Remove(s.Id); }
        _settings.Save();
        Raise(nameof(HasPinned));
    }

    public ObservableCollection<SensorVM> Pinned { get; } = new();
    public bool HasPinned => Pinned.Count > 0;
    public bool SummaryVisible
    {
        get => !_settings.HideSummary;
        set { _settings.HideSummary = !value; _settings.Save(); Raise(); }
    }

    // ───────────────────────── focus / drill-down ─────────────────────────

    enum FocusKind { None, Devices, Hottest, Alerts, Type }
    FocusKind _focus = FocusKind.None;
    HashSet<string> _focusIds = new();
    SensorType? _focusType;
    string _focusTitle = "";
    public ObservableCollection<SensorVM> FlatList { get; } = new();
    public bool HasFocus => _focus != FocusKind.None;
    public bool IsFlat => _focus is FocusKind.Hottest or FocusKind.Alerts;
    public bool ShowDeviceList => !IsFlat;
    public bool FlatEmpty => IsFlat && FlatList.Count == 0;
    public string FocusTitle { get => _focusTitle; private set => Set(ref _focusTitle, value); }
    public string FlatEmptyText => _focus == FocusKind.Alerts ? "Nothing is in the warning or critical range right now." : "No temperature readings available yet.";

    void SetFocus(FocusKind k, string title, IEnumerable<string>? ids = null, SensorType? type = null)
    {
        _focus = k; _focusIds = ids?.ToHashSet() ?? new(); _focusType = type; FocusTitle = title;
        _search = ""; _typeFilter = "All"; Raise(nameof(Search)); Raise(nameof(TypeFilter));
        foreach (var h in Hardware) h.IsExpanded = true;
        Raise(nameof(HasFocus)); Raise(nameof(IsFlat)); Raise(nameof(ShowDeviceList)); Raise(nameof(FlatEmptyText));
        ApplyFilter(); UpdateFlat();
        Page = 1;
    }

    public void ShowAll() { SetFocus(FocusKind.None, ""); }
    public void OpenTile(TileVM t)
    {
        if (t.FocusType is SensorType ft) SetFocus(FocusKind.Type, t.Title, null, ft);
        else SetFocus(FocusKind.Devices, t.Title, t.HardwareIds);
    }
    public void OpenSensorDevice(SensorVM s) => SetFocus(FocusKind.Devices, s.HardwareName, new[] { s.HardwareId });
    public void OpenSummary(string which)
    {
        switch (which)
        {
            case "hottest": SetFocus(FocusKind.Hottest, "Temperatures, hottest first"); break;
            case "status": SetFocus(FocusKind.Alerts, "Warning and critical sensors"); break;
            default: SetFocus(FocusKind.None, ""); break;
        }
    }

    bool FocusAllows(HardwareVM h, SensorVM s) => _focus switch
    {
        FocusKind.Devices => _focusIds.Contains(h.Id),
        FocusKind.Type => s.Type == _focusType,
        _ => true
    };

    void UpdateFlat()
    {
        if (!IsFlat) { if (FlatList.Count > 0) FlatList.Clear(); Raise(nameof(FlatEmpty)); return; }
        var all = Hardware.SelectMany(h => h.Sensors).Where(s => s.HasValue && s.Matches(_search, _typeFilter));
        var list = (_focus == FocusKind.Hottest
            ? all.Where(s => s.Type == SensorType.Temperature && !s.IsLimit).OrderByDescending(s => s.Current)
            : all.Where(s => s.Level >= 1).OrderByDescending(s => s.Level).ThenByDescending(s => s.Current)).ToList();
        if (!list.SequenceEqual(FlatList))
        {
            FlatList.Clear();
            foreach (var s in list) FlatList.Add(s);
        }
        Raise(nameof(FlatEmpty));
    }

    // ───────────────────────── overview tiles ─────────────────────────

    static ISensor? Pick(IEnumerable<IHardware> hws, SensorType t, params string[] names)
    {
        var list = hws.SelectMany(h => h.Sensors).Where(s => s.SensorType == t && !(t == SensorType.Temperature && SensorVM.IsLimitName(s.Name))).ToList();
        foreach (var n in names)
        {
            var m = list.FirstOrDefault(s => s.Name.Equals(n, StringComparison.OrdinalIgnoreCase))
                    ?? list.FirstOrDefault(s => s.Name.Contains(n, StringComparison.OrdinalIgnoreCase));
            if (m != null) return m;
        }
        return names.Length == 0 ? list.FirstOrDefault() : null;
    }
    static ISensor? Pick(IHardware h, SensorType t, params string[] names) => Pick(new[] { h }, t, names);

    static double? Val(ISensor? s) => s?.Value is float f && !float.IsNaN(f) ? f : null;
    static string? Txt(ISensor? s) => Val(s) is double d ? Fmt.Value(s!.SensorType, d) : null;

    static void Stat(TileVM t, string label, ISensor? s) { if (s != null) t.Stats.Add(new StatVM(label, () => Txt(s))); }
    static void Stat(TileVM t, string label, Func<string?> f) => t.Stats.Add(new StatVM(label, f));

    static (string, int)? Head(ISensor? s) =>
        Val(s) is double d ? (Fmt.Value(s!.SensorType, d), Fmt.Level(s.SensorType, d)) : null;

    void BuildTiles()
    {
        // CPU
        foreach (var h in _svc.All.Where(h => h.HardwareType == HardwareType.Cpu))
        {
            var load = Pick(h, SensorType.Load, "CPU Total");
            var temp = Pick(h, SensorType.Temperature, "CPU Package", "Core Max", "Core Average", "Core") ?? Pick(h, SensorType.Temperature);
            var tile = new TileVM
            {
                Title = h.Name, Subtitle = "Processor", Badge = "CPU", Accent = Theme.Accent("#4CC2FF"),
                RingLabel = "LOAD", HeadLabel = "TEMPERATURE",
                RingRead = () => Val(load),
                HeadRead = temp is null ? null : () => Head(temp)
            };
            Stat(tile, "Package power", Pick(h, SensorType.Power, "CPU Package", "Package"));
            var clocks = h.Sensors.Where(s => s.SensorType == SensorType.Clock && s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)).ToList();
            if (clocks.Count > 0)
            {
                Stat(tile, "Avg core clock", () => { var v = clocks.Select(Val).Where(x => x.HasValue).Select(x => x!.Value).ToList(); return v.Count == 0 ? null : Fmt.Value(SensorType.Clock, v.Average()); });
                Stat(tile, "Max core clock", () => { var v = clocks.Select(Val).Where(x => x.HasValue).Select(x => x!.Value).ToList(); return v.Count == 0 ? null : Fmt.Value(SensorType.Clock, v.Max()); });
            }
            var coreLoads = h.Sensors.Where(s => s.SensorType == SensorType.Load && s.Name.StartsWith("CPU Core", StringComparison.OrdinalIgnoreCase)).ToList();
            if (coreLoads.Count > 0)
                Stat(tile, "Busiest core", () => { var v = coreLoads.Select(Val).Where(x => x.HasValue).Select(x => x!.Value).ToList(); return v.Count == 0 ? null : Fmt.Value(SensorType.Load, v.Max()); });
            Stat(tile, "Core voltage", Pick(h, SensorType.Voltage, "Core (SVI2 TFN)", "CPU Core", "Core"));
            AddTile(tile, h);
        }

        // GPUs
        foreach (var h in _svc.All.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel))
        {
            var load = Pick(h, SensorType.Load, "GPU Core", "D3D 3D");
            var temp = Pick(h, SensorType.Temperature, "GPU Core", "GPU Temperature", "GPU");
            var vramUsed = Pick(h, SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used");
            var vramTotal = Pick(h, SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total");
            var tile = new TileVM
            {
                Title = h.Name, Subtitle = h.HardwareType == HardwareType.GpuIntel ? "Integrated graphics" : "Graphics card",
                Badge = "GPU", Accent = Theme.Accent("#A78BFA"),
                RingLabel = "LOAD", HeadLabel = "TEMPERATURE",
                RingRead = load is null ? null : () => Val(load),
                HeadRead = temp is null ? null : () => Head(temp)
            };
            Stat(tile, "Power", Pick(h, SensorType.Power, "GPU Package", "GPU Power", "Package"));
            Stat(tile, "Hot spot", Pick(h, SensorType.Temperature, "Hot Spot"));
            Stat(tile, "Core clock", Pick(h, SensorType.Clock, "GPU Core"));
            Stat(tile, "Memory clock", Pick(h, SensorType.Clock, "GPU Memory"));
            if (vramUsed != null)
                Stat(tile, "VRAM", () =>
                {
                    var u = Val(vramUsed); if (u is null) return null;
                    var tot = Val(vramTotal);
                    return tot is double tt ? $"{Fmt.Value(SensorType.SmallData, u.Value)} / {Fmt.Value(SensorType.SmallData, tt)}" : Fmt.Value(SensorType.SmallData, u.Value);
                });
            Stat(tile, "Fan", Pick(h, SensorType.Fan));
            if (tile.HasRing || tile.HasHeadline || tile.Stats.Count > 0) AddTile(tile, h);
        }

        // Memory
        var mem = _svc.All.Where(h => h.HardwareType == HardwareType.Memory).ToList();
        if (mem.Count > 0)
        {
            // LibreHardwareMonitor exposes physical RAM ("Total Memory") and the virtual/commit limit
            // ("Virtual Memory", RAM + page file) as separate devices whose sensors share the same names.
            // Keep them apart, otherwise virtual figures (e.g. 83 GB on a 32 GB PC) leak into the RAM card.
            var physical = mem.Where(h => !h.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)).ToList();
            var virt = mem.Where(h => h.Name.Contains("Virtual", StringComparison.OrdinalIgnoreCase)).ToList();
            if (physical.Count == 0) physical = mem;
            var load = Pick(physical, SensorType.Load, "Memory");
            var used = Pick(physical, SensorType.Data, "Memory Used");
            var avail = Pick(physical, SensorType.Data, "Memory Available");
            var tile = new TileVM
            {
                Title = "System Memory", Subtitle = "RAM", Badge = "RAM", Accent = Theme.Accent("#34D399"),
                RingLabel = "IN USE", HeadLabel = "USED",
                RingRead = () => Val(load),
                HeadRead = used is null ? null : () => Head(used)
            };
            Stat(tile, "Available", avail);
            if (used != null && avail != null)
                Stat(tile, "Installed (usable)", () =>
                    Val(used) is double u && Val(avail) is double a ? Fmt.Value(SensorType.Data, u + a) : null);
            if (virt.Count > 0)
            {
                var vUsed = Pick(virt, SensorType.Data, "Memory Used", "Virtual Memory Used");
                var vAvail = Pick(virt, SensorType.Data, "Memory Available", "Virtual Memory Available");
                if (vUsed != null && vAvail != null)
                    Stat(tile, "Virtual (RAM + page file)", () =>
                        Val(vUsed) is double u && Val(vAvail) is double a
                            ? $"{Fmt.Value(SensorType.Data, u)} / {Fmt.Value(SensorType.Data, u + a)}" : null);
            }
            foreach (var t in physical.SelectMany(m => m.Sensors).Where(s => s.SensorType == SensorType.Temperature && !SensorVM.IsLimitName(s.Name)).Take(2))
                Stat(tile, t.Name, t);
            AddTile(tile, mem);
        }

        // Storage
        foreach (var h in _svc.All.Where(h => h.HardwareType == HardwareType.Storage))
        {
            var used = Pick(h, SensorType.Load, "Used Space");
            var temp = Pick(h, SensorType.Temperature, "Temperature") ?? Pick(h, SensorType.Temperature);
            var tile = new TileVM
            {
                Title = h.Name, Subtitle = "Drive", Badge = "SSD", Accent = Theme.Accent("#F472B6"),
                RingLabel = "USED", HeadLabel = "TEMPERATURE",
                RingRead = used is null ? null : () => Val(used),
                RingLevelFn = d => d >= 95 ? 2 : d >= 85 ? 1 : 0,
                HeadRead = temp is null ? null : () => Head(temp)
            };
            Stat(tile, "Activity", Pick(h, SensorType.Load, "Total Activity"));
            Stat(tile, "Read speed", Pick(h, SensorType.Throughput, "Read Rate"));
            Stat(tile, "Write speed", Pick(h, SensorType.Throughput, "Write Rate"));
            Stat(tile, "Health / life left", Pick(h, SensorType.Level, "Remaining Life", "Available Spare", "Life"));
            Stat(tile, "Data written", Pick(h, SensorType.Data, "Data Written"));
            AddTile(tile, h);
        }

        // Network (aggregate)
        var nets = _svc.All.Where(h => h.HardwareType == HardwareType.Network).ToList();
        if (nets.Count > 0)
        {
            double? Sum(string n) { double s = 0; bool any = false; foreach (var x in nets.SelectMany(h => h.Sensors).Where(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) if (Val(x) is double d) { s += d; any = true; } return any ? s : null; }
            double? Max(string n) { double? m = null; foreach (var x in nets.SelectMany(h => h.Sensors).Where(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) if (Val(x) is double d) m = Math.Max(m ?? 0, d); return m; }
            var tile = new TileVM
            {
                Title = "Network", Subtitle = $"{nets.Count} adapters", Badge = "NET", Accent = Theme.Accent("#60A5FA"),
                RingLabel = "BUSIEST LINK", HeadLabel = "DOWNLOAD",
                RingRead = () => Max("Network Utilization"),
                RingLevelFn = _ => 0,
                HeadRead = () => Sum("Download Speed") is double d ? (Fmt.Bytes(d), 0) : null
            };
            Stat(tile, "Upload", () => Sum("Upload Speed") is double d ? Fmt.Bytes(d) : null);
            Stat(tile, "Downloaded", () => Sum("Data Downloaded") is double d ? Fmt.Value(SensorType.Data, d) : null);
            Stat(tile, "Uploaded", () => Sum("Data Uploaded") is double d ? Fmt.Value(SensorType.Data, d) : null);
            AddTile(tile, nets);
        }

        // Battery
        foreach (var h in _svc.All.Where(h => h.HardwareType == HardwareType.Battery))
        {
            var charge = Pick(h, SensorType.Level, "Charge Level");
            var remaining = Pick(h, SensorType.TimeSpan, "Remaining Time");
            var tile = new TileVM
            {
                Title = h.Name, Subtitle = "Battery", Badge = "BAT", Accent = Theme.Accent("#A3E635"),
                RingLabel = "CHARGE", HeadLabel = "TIME LEFT",
                RingRead = charge is null ? null : () => Val(charge),
                RingLevelFn = d => d < 10 ? 2 : d < 20 ? 1 : 0,
                HeadRead = remaining is null ? null : () => Val(remaining) is double d ? (Fmt.Value(SensorType.TimeSpan, d), 0) : ("on AC / n.a.", 0)
            };
            foreach (var s in h.Sensors.Where(s => s != charge && s != remaining).Take(6)) Stat(tile, s.Name, s);
            AddTile(tile, h);
        }

        // Cooling
        var fans = _svc.All.SelectMany(h => h.Sensors.Where(s => s.SensorType == SensorType.Fan).Select(s => (h, s))).ToList();
        if (fans.Count > 0)
        {
            var tile = new TileVM
            {
                Title = "Cooling", Subtitle = $"{fans.Count} fan sensors", Badge = "FAN", Accent = Theme.Accent("#22D3EE"),
                HeadLabel = "FASTEST FAN",
                HeadRead = () =>
                {
                    double? m = null; foreach (var (_, s) in fans) if (Val(s) is double d) m = Math.Max(m ?? 0, d);
                    return m is double v ? (Fmt.Value(SensorType.Fan, v), 0) : null;
                }
            };
            foreach (var (h, s) in fans.Take(8)) Stat(tile, fans.Count(f => f.h == h) > 1 || h.HardwareType.ToString().StartsWith("Gpu") ? $"{h.Name.Split(' ')[0]} {s.Name}" : s.Name, s);
            tile.FocusType = SensorType.Fan; AddTile(tile, Enumerable.Empty<IHardware>());
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Logging = false;
        _settings.Save();
        _svc.Dispose();
    }
}
