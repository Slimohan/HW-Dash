using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace HWDash;

public partial class App : Application
{
    public static string[] Args = Array.Empty<string>();

    public static bool Has(string flag) => Args.Contains(flag, StringComparer.OrdinalIgnoreCase);
    public static string? ArgValue(string flag)
    {
        int i = Array.FindIndex(Args, a => a.Equals(flag, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
    }

    public static bool IsAdmin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public static void RestartElevated()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Current.Shutdown();
        }
        catch (Win32Exception) { /* user declined the UAC prompt */ }
    }

    /// <summary>Start a fresh copy of HW Dash (keeping the current rights) and close this one.</summary>
    public static void Restart()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, string.Join(" ", Args)) { UseShellExecute = true });
            Current.Shutdown();
        }
        catch (Win32Exception) { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Args = e.Args;
        // Like HWMonitor, ask for admin rights up-front: most sensors (CPU temps, voltages, fans) need the driver.
        if (!IsAdmin && !Has("--no-elevate"))
        {
            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
                Shutdown();
                return;
            }
            catch (Win32Exception) { /* declined: continue with limited sensors */ }
        }
        new MainWindow().Show();
    }
}
