using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace HWDash;

public partial class MainWindow : Window
{
    readonly AppVM _vm = new();

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        if (App.ArgValue("--size") is string sz && sz.Split('x') is [var sw, var sh]) { Width = double.Parse(sw); Height = double.Parse(sh); }
        if (App.ArgValue("--page") is string p && int.TryParse(p, out var page)) _vm.Page = page;
        Loaded += async (_, _) =>
        {
            var shot = App.ArgValue("--screenshot");
            if (shot != null) _ = Screenshot(shot);
            await _vm.StartAsync();
        };
        Closed += (_, _) => _vm.Dispose();
    }

    void Card_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe) return;
        switch (fe.DataContext)
        {
            case TileVM t: _vm.OpenTile(t); break;
            case SensorVM s: _vm.OpenSensorDevice(s); break;
            case AppVM: _vm.OpenSummary(fe.Tag as string ?? "all"); break;
        }
        SensorScroll.ScrollToHome();
    }

    void NavSensors_Click(object sender, RoutedEventArgs e) { _vm.ShowAll(); SensorScroll.ScrollToHome(); }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        int dark = 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int));
    }

    // Developer helper: `HWDash.exe --no-elevate --screenshot out.png [--page 1]` renders the window to a PNG and exits.
    async Task Screenshot(string path)
    {
        await Task.Delay(4500);
        if (App.ArgValue("--open") is string o)
        {
            if (o.StartsWith("tile")) _vm.OpenTile(_vm.Tiles[int.Parse(o[4..])]); else _vm.OpenSummary(o);
            if (App.ArgValue("--pin") is string pin) foreach (var s in _vm.Hardware.SelectMany(h => h.Sensors).Where(s => s.Name == pin)) s.IsPinned = true;
        }
        await Task.Delay(2500);
        UpdateLayout();
        var src = (FrameworkElement)Content;
        int w = (int)src.ActualWidth, h = (int)src.ActualHeight;
        var rtb = new RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(src);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using (var f = File.Create(path)) enc.Save(f);
        Application.Current.Shutdown();
    }
}
