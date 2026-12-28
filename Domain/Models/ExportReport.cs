using System;
using System.Collections.Generic;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Infrastructure.WindowsIntegration;

namespace SpaceLens.App.Domain.Models;

public class ExportReportData
{
    public string GeneratedAt { get; set; } = DateTime.Now.ToString("f");
    public string TargetPath { get; set; } = string.Empty;
    public string FormattedTotalSize { get; set; } = string.Empty;
    public long TotalBytes { get; set; }
    public int FileCount { get; set; }
    public int FolderCount { get; set; }
    public int DuplicateGroupCount { get; set; }
    public List<FileCategory> Categories { get; set; } = new();
    public List<FileRecord> TopLargestFiles { get; set; } = new();
    public List<InstalledApp> InstalledApps { get; set; } = new();
    public List<CleanupItem> CleanupRecommendations { get; set; } = new();
}
