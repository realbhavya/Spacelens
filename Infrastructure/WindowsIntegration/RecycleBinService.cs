using System;
using System.IO;

namespace SpaceLens.App.Infrastructure.WindowsIntegration;

public class RecycleBinService
{
    // ponytail: stdlib Microsoft.VisualBasic.FileIO is built into .NET Desktop runtime, avoids x64 P/Invoke struct misalignment crashes.
    public bool MoveToRecycleBin(string path, out string errorReason)
    {
        errorReason = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            errorReason = "Invalid or empty path.";
            return false;
        }

        // Hard safety guard check: block system files and active locks
        if (!ScanningEngine.Intelligence.FileSafetyGuard.CanSafelyDelete(path, out var guardReason))
        {
            errorReason = guardReason;
            return false;
        }

        try
        {
            if (File.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                return true;
            }
            if (Directory.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                return true;
            }
            errorReason = "Item not found on disk.";
            return false;
        }
        catch (Exception ex)
        {
            errorReason = ex.Message;
            return false;
        }
    }

    public bool MoveToRecycleBin(string path)
    {
        return MoveToRecycleBin(path, out _);
    }
}

