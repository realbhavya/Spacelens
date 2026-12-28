using System;
using System.IO;

namespace SpaceLens.App.ScanningEngine.Intelligence;

public enum FileSafetyTier
{
    UserContentSafe,
    DeveloperDependency,
    ApplicationDependency,
    CriticalSystem
}

public static class FileSafetyGuard
{
    private static readonly string WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
    private static readonly string ProgramFilesDir = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
    private static readonly string ProgramFilesX86Dir = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd('\\');
    private static readonly string CommonAppDataDir = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).TrimEnd('\\');

    // ponytail: heuristic safety check protecting OS stability and installed apps with minimal overhead
    public static FileSafetyTier ClassifySafety(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return FileSafetyTier.UserContentSafe;

        var norm = Path.GetFullPath(path).TrimEnd('\\');
        var name = Path.GetFileName(norm).ToLowerInvariant();

        // 1. Critical Windows OS & Boot Protection (Absolute Block)
        if (norm.StartsWith(WindowsDir, StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\System Volume Information", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\Recovery\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\$Recycle.Bin", StringComparison.OrdinalIgnoreCase))
        {
            return FileSafetyTier.CriticalSystem;
        }

        // Critical root system files
        if (name is "pagefile.sys" or "hiberfil.sys" or "swapfile.sys" or "bootmgr" or "bootnxt" or "ntldr" or "dumpstack.log.tmp")
        {
            return FileSafetyTier.CriticalSystem;
        }

        // Check file attributes for system flag
        try
        {
            if (File.Exists(norm) || Directory.Exists(norm))
            {
                var attrs = File.GetAttributes(norm);
                if (attrs.HasFlag(FileAttributes.System))
                {
                    return FileSafetyTier.CriticalSystem;
                }
            }
        }
        catch { }

        // 2. Application Dependencies
        if (norm.StartsWith(ProgramFilesDir, StringComparison.OrdinalIgnoreCase) ||
            norm.StartsWith(ProgramFilesX86Dir, StringComparison.OrdinalIgnoreCase) ||
            norm.StartsWith(CommonAppDataDir, StringComparison.OrdinalIgnoreCase))
        {
            return FileSafetyTier.ApplicationDependency;
        }

        var ext = Path.GetExtension(norm).ToLowerInvariant();
        if (ext is ".dll" or ".sys" or ".drv" or ".ocx" or ".exe" or ".cpl")
        {
            return FileSafetyTier.ApplicationDependency;
        }

        // 3. Developer Rebuildable Dependencies
        if (norm.Contains(@"\node_modules\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\.git\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\.vs\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\packages\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\.venv\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\target\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\bin\debug\", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains(@"\bin\release\", StringComparison.OrdinalIgnoreCase))
        {
            return FileSafetyTier.DeveloperDependency;
        }

        return FileSafetyTier.UserContentSafe;
    }

    public static bool CanSafelyDelete(string path, out string reason)
    {
        var tier = ClassifySafety(path);
        if (tier == FileSafetyTier.CriticalSystem)
        {
            reason = "Blocked: System-critical file protected by Windows safety guard.";
            return false;
        }

        if (IsFileLocked(path))
        {
            reason = "Warning: File is currently open or locked by a running process.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public static bool IsFileLocked(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }
}
