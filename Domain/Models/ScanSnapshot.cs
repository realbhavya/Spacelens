using System;
using System.Collections.Generic;

namespace SpaceLens.App.Domain.Models;

public class ScanSnapshot
{
    public long Id { get; set; }
    public DateTime ScanDate { get; set; }
    public string RootPath { get; set; } = string.Empty;
    public long TotalLogicalSize { get; set; }
    public int FileCount { get; set; }
    public int FolderCount { get; set; }

    public string FormattedDate => ScanDate.ToLocalTime().ToString("MMM dd, yyyy  hh:mm tt");
    public string FormattedSize => FormatBytes(TotalLogicalSize);

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(double)bytes / 1024:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{(double)bytes / (1024 * 1024):F1} MB";
        return $"{(double)bytes / (1024 * 1024 * 1024):F2} GB";
    }
}

public class SnapshotDiff
{
    public ScanSnapshot PreviousSnapshot { get; set; } = new();
    public ScanSnapshot CurrentSnapshot { get; set; } = new();

    public long SizeDelta => CurrentSnapshot.TotalLogicalSize - PreviousSnapshot.TotalLogicalSize;
    public int FileCountDelta => CurrentSnapshot.FileCount - PreviousSnapshot.FileCount;

    public string FormattedDelta => (SizeDelta >= 0 ? "+" : "-") + FormatBytes(Math.Abs(SizeDelta));
    public string DeltaHexColor => SizeDelta switch
    {
        > 0 => "#B3261E", // Growth (Red/Amber)
        < 0 => "#146C2E", // Reduction (Green)
        _ => "#49454F"
    };

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(double)bytes / 1024:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{(double)bytes / (1024 * 1024):F1} MB";
        return $"{(double)bytes / (1024 * 1024 * 1024):F2} GB";
    }
}
