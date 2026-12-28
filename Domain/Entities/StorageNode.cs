using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SpaceLens.App.Domain.Entities;

public abstract class StorageNode : ObservableObject
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public long LogicalSize { get; set; }
    public FolderRecord? Parent { get; set; }

    public double PercentOfParent
    {
        get
        {
            if (Parent == null || Parent.LogicalSize == 0) return 100.0;
            return Math.Round((double)LogicalSize / Parent.LogicalSize * 100.0, 1);
        }
    }

    public void RefreshPercent() => OnPropertyChanged(nameof(PercentOfParent));

    // Detaches this node and takes its size and counts off every folder above it.
    public void RemoveFromTree()
    {
        if (Parent == null || !Parent.Children.Remove(this)) return;

        var folder = this as FolderRecord;
        for (var p = Parent; p != null; p = p.Parent)
        {
            p.LogicalSize = Math.Max(0, p.LogicalSize - LogicalSize);
            p.FileCount = Math.Max(0, p.FileCount - (folder?.FileCount ?? 1));
            p.FolderCount = Math.Max(0, p.FolderCount - (folder == null ? 0 : folder.FolderCount + 1));
            p.OnPropertyChanged(nameof(FormattedSize));
            p.OnPropertyChanged(nameof(FolderRecord.FileCount));
        }
    }

    public string FormattedSize => FormatBytes(LogicalSize);
    public virtual bool CanDelete => true;
    public virtual string SafetyBadgeText => string.Empty;
    public virtual string SafetyBadgeColor => "#49454F";
    public virtual Microsoft.UI.Xaml.Visibility SafetyBadgeVisibility => string.IsNullOrEmpty(SafetyBadgeText) ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(double)bytes / 1024:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{(double)bytes / (1024 * 1024):F1} MB";
        return $"{(double)bytes / (1024 * 1024 * 1024):F2} GB";
    }
}
