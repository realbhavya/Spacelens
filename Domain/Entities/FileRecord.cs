using System;
using SpaceLens.App.Domain.Models;
using SpaceLens.App.ScanningEngine.Intelligence;

namespace SpaceLens.App.Domain.Entities;

public class FileRecord : StorageNode
{
    public string Extension { get; set; } = string.Empty;
    public DateTime LastModified { get; set; }
    public CategoryType Category { get; set; } = CategoryType.Other;

    public string CategoryName => Category.ToString();
    public string CategoryHexColor => FileCategory.GetHexColor(Category);
    public string CategoryIcon => FileCategory.GetIcon(Category);

    public string FormattedLastModified => LastModified.ToString("yyyy-MM-dd  HH:mm");

    // Safety & Dependency Guard
    public FileSafetyTier SafetyTier => FileSafetyGuard.ClassifySafety(Path);
    public bool IsDeleteBlocked => SafetyTier == FileSafetyTier.CriticalSystem;
    public override string SafetyBadgeText => SafetyTier switch
    {
        FileSafetyTier.CriticalSystem => "🛡️ Protected System",
        FileSafetyTier.ApplicationDependency => "⚠️ App Component",
        FileSafetyTier.DeveloperDependency => "📦 Dev Package",
        _ => "✓ Safe"
    };

    public override string SafetyBadgeColor => SafetyTier switch
    {
        FileSafetyTier.CriticalSystem => "#B3261E",
        FileSafetyTier.ApplicationDependency => "#8A5000",
        FileSafetyTier.DeveloperDependency => "#6750A4",
        _ => "#146C2E"
    };

    // Hardlink & Softlink detection
    public bool IsHardLink { get; set; }
    public bool IsReparsePoint { get; set; }
    public uint HardLinkCount { get; set; } = 1;

    // Duplicate Management & Accessibility
    public int AccessibilityScore { get; set; }
    public bool IsSuggestedKeeper { get; set; }
    public bool IsSuggestedToDelete { get; set; }

    public override bool CanDelete => !IsDeleteBlocked;

    public Microsoft.UI.Xaml.Visibility KeeperVisibility => IsSuggestedKeeper ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    public Microsoft.UI.Xaml.Visibility RedundantVisibility => IsSuggestedToDelete ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    public Microsoft.UI.Xaml.Visibility HardLinkVisibility => IsHardLink ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
    public Microsoft.UI.Xaml.Visibility ReparseVisibility => IsReparsePoint ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
}
