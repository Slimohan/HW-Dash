using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace HWDash;

/// <summary>
/// PawnIO is the kernel driver LibreHardwareMonitor (0.9.5+) uses to read CPU temperatures, power,
/// clocks and motherboard sensors. It is a separate install; without it those sensors stay empty.
/// </summary>
public static class PawnIO
{
    const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";
    const string DownloadPage = "https://pawnio.eu/";
    static readonly Version MinVersion = new(2, 0, 0);

    /// <summary>Installed PawnIO version, or null when it isn't installed.</summary>
    public static Version? InstalledVersion
    {
        get
        {
            try
            {
                using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var key = hklm.OpenSubKey(UninstallKey);
                var text = key?.GetValue("DisplayVersion") as string;
                if (text is null) return null;
                return Version.TryParse(text, out var v) ? v : new Version(0, 0);
            }
            catch { return null; }
        }
    }

    public static bool IsInstalled => InstalledVersion is Version v && v >= MinVersion;
    public static bool IsOutdated => InstalledVersion is Version v && v < MinVersion;

    /// <summary>The PawnIO setup the HW Dash installer puts next to the app.</summary>
    public static string BundledSetup => Path.Combine(AppContext.BaseDirectory, "redist", "PawnIO_setup.exe");

    /// <summary>
    /// Runs the bundled PawnIO setup (asks for admin rights) and restarts HW Dash so the driver is picked up.
    /// Falls back to the PawnIO download page when the setup isn't bundled (e.g. a dev build).
    /// </summary>
    public static async void Install()
    {
        if (!File.Exists(BundledSetup))
        {
            Process.Start(new ProcessStartInfo(DownloadPage) { UseShellExecute = true });
            return;
        }

        try
        {
            using var p = Process.Start(new ProcessStartInfo(BundledSetup, "-install -silent")
            {
                UseShellExecute = true,
                Verb = "runas"
            });
            if (p != null) await Task.Run(() => p.WaitForExit()); // keep the window responsive while it installs
        }
        catch (Win32Exception) { return; /* user declined the UAC prompt */ }

        if (IsInstalled)
        {
            MessageBox.Show("The PawnIO driver is installed. HW Dash will restart to read your CPU sensors.",
                "HW Dash", MessageBoxButton.OK, MessageBoxImage.Information);
            App.Restart();
        }
        else
        {
            MessageBox.Show("The PawnIO driver couldn't be installed. You can install it yourself from pawnio.eu and then restart HW Dash.",
                "HW Dash", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
