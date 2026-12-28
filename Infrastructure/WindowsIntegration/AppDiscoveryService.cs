using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace SpaceLens.App.Infrastructure.WindowsIntegration;

public class InstalledApp
{
    public string DisplayName { get; set; } = string.Empty;
    public string DisplayVersion { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string InstallLocation { get; set; } = string.Empty;
    public string UninstallString { get; set; } = string.Empty;
    public string QuietUninstallString { get; set; } = string.Empty;
    public long EstimatedSize { get; set; }
    public string FormattedSize => EstimatedSize > 0 
        ? (EstimatedSize >= 1024 * 1024 * 1024 
            ? $"{(double)EstimatedSize / (1024 * 1024 * 1024):F1} GB" 
            : $"{(double)EstimatedSize / (1024 * 1024):F0} MB") 
        : "< 1 MB";

    public bool CanOpenLocation => !string.IsNullOrWhiteSpace(InstallLocation) && Directory.Exists(InstallLocation);
    public bool CanUninstall => !string.IsNullOrWhiteSpace(UninstallString) || !string.IsNullOrWhiteSpace(QuietUninstallString);
}

public class AppDiscoveryService
{
    public List<InstalledApp> GetInstalledApps()
    {
        var apps = new List<InstalledApp>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var keyLocations = new (RegistryHive hive, string subKeyPath, RegistryView view)[]
        {
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", RegistryView.Registry64),
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", RegistryView.Registry32),
            (RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", RegistryView.Default)
        };

        foreach (var (hive, subKeyPath, view) in keyLocations)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var uninstallKey = baseKey.OpenSubKey(subKeyPath);
                if (uninstallKey == null) continue;

                foreach (var subKeyName in uninstallKey.GetSubKeyNames())
                {
                    try
                    {
                        using var subKey = uninstallKey.OpenSubKey(subKeyName);
                        if (subKey == null) continue;

                        if (subKey.GetValue("DisplayName") is string name && !string.IsNullOrWhiteSpace(name))
                        {
                            if (subKey.GetValue("SystemComponent") is int sys && sys == 1) continue;
                            if (subKey.GetValue("ParentKeyName") is string) continue;

                            if (!seenNames.Add(name)) continue;

                            long estimatedSize = 0;
                            var rawSize = subKey.GetValue("EstimatedSize");
                            if (rawSize is int intVal) estimatedSize = intVal * 1024L;
                            else if (rawSize is long longVal) estimatedSize = longVal * 1024L;
                            else if (rawSize is string strVal && long.TryParse(strVal, out var parsedVal)) estimatedSize = parsedVal * 1024L;

                            var installLoc = subKey.GetValue("InstallLocation") as string ?? string.Empty;
                            var uninstallCmd = subKey.GetValue("UninstallString") as string ?? string.Empty;
                            var quietUninstallCmd = subKey.GetValue("QuietUninstallString") as string ?? string.Empty;

                            apps.Add(new InstalledApp
                            {
                                DisplayName = name,
                                DisplayVersion = subKey.GetValue("DisplayVersion") as string ?? string.Empty,
                                Publisher = subKey.GetValue("Publisher") as string ?? string.Empty,
                                InstallLocation = installLoc,
                                UninstallString = uninstallCmd,
                                QuietUninstallString = quietUninstallCmd,
                                EstimatedSize = estimatedSize
                            });
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        apps.Sort((a, b) => b.EstimatedSize.CompareTo(a.EstimatedSize));
        return apps;
    }

    public static bool OpenApplicationLocation(InstalledApp app)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(app.InstallLocation) && Directory.Exists(app.InstallLocation))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = app.InstallLocation,
                    UseShellExecute = true
                });
                return true;
            }
        }
        catch { }
        return false;
    }

    public static bool LaunchUninstaller(InstalledApp app)
    {
        try
        {
            var cmd = !string.IsNullOrWhiteSpace(app.UninstallString) ? app.UninstallString : app.QuietUninstallString;
            if (!string.IsNullOrWhiteSpace(cmd))
            {
                cmd = cmd.Trim();
                string exeName;
                string args = string.Empty;

                if (cmd.StartsWith("\""))
                {
                    int closingQuote = cmd.IndexOf('"', 1);
                    if (closingQuote > 0)
                    {
                        exeName = cmd.Substring(1, closingQuote - 1);
                        args = cmd.Substring(closingQuote + 1).Trim();
                    }
                    else
                    {
                        exeName = cmd.Trim('"');
                    }
                }
                else
                {
                    int firstSpace = cmd.IndexOf(' ');
                    if (firstSpace > 0 && !File.Exists(cmd))
                    {
                        exeName = cmd.Substring(0, firstSpace);
                        args = cmd.Substring(firstSpace + 1);
                    }
                    else
                    {
                        exeName = cmd;
                    }
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = exeName,
                    Arguments = args,
                    UseShellExecute = true
                });
                return true;
            }

            // Fallback: Open Windows Apps & Features Settings
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:appsfeatures",
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "ms-settings:appsfeatures",
                    UseShellExecute = true
                });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
