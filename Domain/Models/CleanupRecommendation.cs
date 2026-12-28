using System;

namespace SpaceLens.App.Domain.Models;

public enum CleanupRiskLevel
{
    Safe,               // High confidence (Temp, Crash dumps, Thumbs cache, Recycle Bin)
    ReviewRequired,     // Medium confidence (Old downloads, Build artifacts, node_modules)
    Protected           // Low confidence / System files (Needs explicit override)
}

public enum CleanupCategoryType
{
    SystemTemp,
    UserTemp,
    CrashDumps,
    DeveloperArtifacts,
    OldDownloads,
    EmptyFolders,
    RecycleBin,
    OtherCaches
}

public class CleanupItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public long EstimatedBytes { get; set; }
    public int FileCount { get; set; }
    public CleanupRiskLevel RiskLevel { get; set; }
    public CleanupCategoryType Category { get; set; }
    public bool IsSelected { get; set; } = true;
    public bool IsDirectory { get; set; } = true;

    public string FormattedSize => FormatBytes(EstimatedBytes);

    public string RiskBadgeText => RiskLevel switch
    {
        CleanupRiskLevel.Safe => "Safe to remove",
        CleanupRiskLevel.ReviewRequired => "Review recommended",
        CleanupRiskLevel.Protected => "System protected",
        _ => "Unknown"
    };

    public string RiskBadgeHexColor => RiskLevel switch
    {
        CleanupRiskLevel.Safe => "#146C2E",          // Emerald
        CleanupRiskLevel.ReviewRequired => "#8A5000", // Amber
        CleanupRiskLevel.Protected => "#B3261E",      // Red
        _ => "#49454F"
    };

    public string Icon => Category switch
    {
        CleanupCategoryType.SystemTemp => "⚙️",
        CleanupCategoryType.UserTemp => "🧹",
        CleanupCategoryType.CrashDumps => "💥",
        CleanupCategoryType.DeveloperArtifacts => "📦",
        CleanupCategoryType.OldDownloads => "📥",
        CleanupCategoryType.EmptyFolders => "📂",
        CleanupCategoryType.RecycleBin => "🗑️",
        _ => "📁"
    };

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(double)bytes / 1024:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{(double)bytes / (1024 * 1024):F1} MB";
        return $"{(double)bytes / (1024 * 1024 * 1024):F2} GB";
    }
}
