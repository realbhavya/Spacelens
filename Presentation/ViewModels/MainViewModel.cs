using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Domain.Models;
using SpaceLens.App.Infrastructure.Persistence;
using SpaceLens.App.Infrastructure.WindowsIntegration;
using SpaceLens.App.ScanningEngine;
using SpaceLens.App.ScanningEngine.Classification;
using SpaceLens.App.ScanningEngine.Intelligence;
using SpaceLens.App.ScanningEngine.Traversal;

namespace SpaceLens.App.Presentation.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly FolderScanner _scanner;
    private readonly DuplicateScanner _duplicateScanner;
    private readonly AppDiscoveryService _appDiscovery;
    private readonly RecycleBinService _recycleBin;
    private readonly HistoryDatabase _historyDb;
    private readonly CategoryClassifier _categoryClassifier;
    private readonly LargeFileFinder _largeFileFinder;
    private readonly CleanupEngine _cleanupEngine;
    private readonly ExportService _exportService;

    private CancellationTokenSource? _cts;
    private DispatcherQueue? _dispatcherQueue;

    // --- Global State ---
    [ObservableProperty]
    private string _currentPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    [ObservableProperty]
    private string _currentPageTag = "Overview";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotScanning))]
    private bool _isScanning;

    public bool IsNotScanning => !IsScanning;

    [ObservableProperty]
    private string _statusMessage = "Ready to scan";

    [ObservableProperty]
    private string _formattedSize = "0 B";

    [ObservableProperty]
    private int _scannedFileCount;

    [ObservableProperty]
    private int _scannedFolderCount;

    [ObservableProperty]
    private int _duplicateGroupCount;

    [ObservableProperty]
    private int _discoveredAppsCount;

    [ObservableProperty]
    private string _formattedRecoverableSize = "0 B";

    // --- Scanned Root & Navigation Tree ---
    [ObservableProperty]
    private FolderRecord? _rootFolder;

    [ObservableProperty]
    private FolderRecord? _currentFolder;

    [ObservableProperty]
    private StorageNode? _selectedNode;

    public ObservableCollection<FolderRecord> Breadcrumbs { get; } = new();
    public ObservableCollection<StorageNode> CurrentFolderItems { get; } = new();

    // --- Table Sorting ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortIndicatorName))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorSize))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorPercent))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorItems))]
    private string _sortColumn = "Size";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortIndicatorName))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorSize))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorPercent))]
    [NotifyPropertyChangedFor(nameof(SortIndicatorItems))]
    private bool _sortAscending = false;

    public string SortIndicatorName => SortColumn == "Name" ? (SortAscending ? " ▲" : " ▼") : "";
    public string SortIndicatorSize => SortColumn == "Size" ? (SortAscending ? " ▲" : " ▼") : "";
    public string SortIndicatorPercent => SortColumn == "Percent" ? (SortAscending ? " ▲" : " ▼") : "";
    public string SortIndicatorItems => SortColumn == "Items" ? (SortAscending ? " ▲" : " ▼") : "";

    // --- Categories & Large Files ---
    public ObservableCollection<FileCategory> Categories { get; } = new();
    public ObservableCollection<FileRecord> TopLargestFiles { get; } = new();
    public ObservableCollection<FileRecord> FilteredLargeFiles { get; } = new();

    [ObservableProperty]
    private string _largeFileFilter = "All";

    [ObservableProperty]
    private string _selectedCategoryTitle = "All Files";

    // --- Installed Apps ---
    public ObservableCollection<InstalledApp> InstalledApps { get; } = new();
    public ObservableCollection<InstalledApp> FilteredApps { get; } = new();

    [ObservableProperty]
    private string _appSearchText = string.Empty;

    // --- Duplicates ---
    public ObservableCollection<DuplicateGroup> DuplicateGroups { get; } = new();

    // --- Cleanup Recommendations ---
    public ObservableCollection<CleanupItem> CleanupRecommendations { get; } = new();

    // --- History & Snapshots ---
    public ObservableCollection<ScanSnapshot> Snapshots { get; } = new();

    [ObservableProperty]
    private ScanSnapshot? _selectedSnapshot1;

    [ObservableProperty]
    private ScanSnapshot? _selectedSnapshot2;

    [ObservableProperty]
    private SnapshotDiff? _currentDiff;

    // --- Export Options ---
    [ObservableProperty]
    private string _exportFormat = "HTML";

    [ObservableProperty]
    private bool _redactExportPaths = true;

    [ObservableProperty]
    private string _exportStatusMessage = string.Empty;

    public MainViewModel()
    {
        _scanner = new FolderScanner();
        _duplicateScanner = new DuplicateScanner();
        _appDiscovery = new AppDiscoveryService();
        _recycleBin = new RecycleBinService();
        _historyDb = new HistoryDatabase();
        _categoryClassifier = new CategoryClassifier();
        _largeFileFinder = new LargeFileFinder();
        _cleanupEngine = new CleanupEngine();
        _exportService = new ExportService();
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    }

    public void SetDispatcher(DispatcherQueue dispatcher)
    {
        _dispatcherQueue = dispatcher;
    }

    public void RunOnUIThread(Action action)
    {
        if (_dispatcherQueue != null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
        else
        {
            action();
        }
    }

    public async Task InitializeAsync()
    {
        LoadDriveOverview();
        await LoadInstalledAppsAsync();
        await LoadHistorySnapshotsAsync();
        await LoadInitialCleanupOpportunitiesAsync();
    }

    private void LoadDriveOverview()
    {
        try
        {
            var driveRoot = Path.GetPathRoot(CurrentPath);
            if (!string.IsNullOrEmpty(driveRoot))
            {
                var drive = new DriveInfo(driveRoot);
                if (drive.IsReady)
                {
                    var usedBytes = drive.TotalSize - drive.TotalFreeSpace;
                    FormattedSize = FormatBytes(usedBytes);
                    StatusMessage = $"Ready to scan: {drive.Name} has {FormatBytes(drive.TotalFreeSpace)} free of {FormatBytes(drive.TotalSize)}.";
                }
            }
        }
        catch { }
    }

    // --- Navigation Commands ---
    [RelayCommand]
    public void NavigateTo(string pageTag)
    {
        CurrentPageTag = pageTag;
    }

    [RelayCommand]
    public void DrillDown(FolderRecord folder)
    {
        if (folder == null) return;
        CurrentFolder = folder;
        SelectedNode = folder;
        UpdateBreadcrumbs(folder);
        ApplyExplorerSort();
    }

    [RelayCommand]
    public void SortExplorer(string column)
    {
        if (SortColumn == column)
        {
            SortAscending = !SortAscending;
        }
        else
        {
            SortColumn = column;
            SortAscending = (column == "Name");
        }
        ApplyExplorerSort();
    }

    public void ApplyExplorerSort()
    {
        if (CurrentFolder == null)
        {
            RunOnUIThread(() => CurrentFolderItems.Clear());
            return;
        }

        IEnumerable<StorageNode> items = CurrentFolder.Children;
        items = SortColumn switch
        {
            "Name" => SortAscending ? items.OrderBy(i => i.Name) : items.OrderByDescending(i => i.Name),
            "Size" or "Percent" => SortAscending ? items.OrderBy(i => i.LogicalSize) : items.OrderByDescending(i => i.LogicalSize),
            "Items" => SortAscending ? items.OrderBy(i => (i as FolderRecord)?.FileCount ?? 0) : items.OrderByDescending(i => (i as FolderRecord)?.FileCount ?? 0),
            _ => items.OrderByDescending(i => i.LogicalSize)
        };

        RunOnUIThread(() =>
        {
            CurrentFolderItems.Clear();
            foreach (var item in items)
            {
                CurrentFolderItems.Add(item);
            }
        });
    }

    [RelayCommand]
    public void NavigateUp()
    {
        if (CurrentFolder?.Parent != null)
        {
            DrillDown(CurrentFolder.Parent);
        }
        else if (RootFolder != null)
        {
            DrillDown(RootFolder);
        }
    }

    private void UpdateBreadcrumbs(FolderRecord target)
    {
        RunOnUIThread(() =>
        {
            Breadcrumbs.Clear();
            var stack = new List<FolderRecord>();
            var curr = target;
            while (curr != null)
            {
                stack.Insert(0, curr);
                curr = curr.Parent;
            }
            foreach (var f in stack)
            {
                Breadcrumbs.Add(f);
            }
        });
    }

    // --- Scanning Commands ---
    [RelayCommand]
    public void BrowseFolder()
    {
        try
        {
            IntPtr hwnd = IntPtr.Zero;
            if (SpaceLens_App.App.MainWindowInstance != null)
            {
                hwnd = WinRT.Interop.WindowNative.GetWindowHandle(SpaceLens_App.App.MainWindowInstance);
            }

            var folderPath = FolderPickerHelper.PickFolder(hwnd, "Select Folder to Scan with SpaceLens");
            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                RunOnUIThread(() =>
                {
                    CurrentPath = folderPath;
                    StatusMessage = $"Selected: {folderPath}";
                });
            }
        }
        catch (Exception ex)
        {
            RunOnUIThread(() => StatusMessage = $"Browse folder error: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task StartScanAsync()
    {
        if (IsScanning) return;

        var targetPath = (CurrentPath ?? string.Empty).Trim().Trim('"', '\'');
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            RunOnUIThread(() => StatusMessage = "Please select or enter a valid directory path.");
            return;
        }

        RunOnUIThread(() =>
        {
            IsScanning = true;
            StatusMessage = $"Scanning {targetPath}...";
            FormattedSize = "0 B";
            ScannedFileCount = 0;
            ScannedFolderCount = 0;
            DuplicateGroupCount = 0;
            Categories.Clear();
            TopLargestFiles.Clear();
            FilteredLargeFiles.Clear();
            DuplicateGroups.Clear();
            CleanupRecommendations.Clear();
        });

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        try
        {
            // 1. Traverse directory tree
            var scannedRoot = await _scanner.ScanAsync(targetPath, token);

            RunOnUIThread(() =>
            {
                RootFolder = scannedRoot;
                CurrentFolder = scannedRoot;
                SelectedNode = scannedRoot;
                FormattedSize = FormatBytes(scannedRoot.LogicalSize);
                ScannedFileCount = scannedRoot.FileCount;
                ScannedFolderCount = scannedRoot.FolderCount;
                UpdateBreadcrumbs(scannedRoot);
                ApplyExplorerSort();
                StatusMessage = "Analyzing categories, duplicates, and cleanup opportunities...";
            });

            // 2. Run Intelligence Analytics in background
            var (categories, largeFiles, duplicates, cleanupItems, apps) = await Task.Run(() =>
            {
                var cats = _categoryClassifier.AnalyzeCategories(scannedRoot);
                var largest = _largeFileFinder.FindTopLargestFiles(scannedRoot, 100);
                var dups = _duplicateScanner.FindDuplicates(scannedRoot);
                var cleanup = _cleanupEngine.DiscoverCleanupOpportunities(scannedRoot);
                var discoveredApps = _appDiscovery.GetInstalledApps();
                return (cats, largest, dups, cleanup, discoveredApps);
            }, token);

            // 3. Save snapshot to history
            try
            {
                _historyDb.SaveSnapshot(scannedRoot.Path, scannedRoot.LogicalSize, scannedRoot.FileCount, scannedRoot.FolderCount);
            }
            catch { }

            // 4. Update UI State
            RunOnUIThread(() =>
            {
                Categories.Clear();
                foreach (var c in categories) Categories.Add(c);

                TopLargestFiles.Clear();
                foreach (var f in largeFiles) TopLargestFiles.Add(f);
                FilterLargeFiles("All");

                DuplicateGroups.Clear();
                foreach (var d in duplicates) DuplicateGroups.Add(d);
                DuplicateGroupCount = duplicates.Count;

                CleanupRecommendations.Clear();
                long recoverable = 0;
                foreach (var item in cleanupItems)
                {
                    CleanupRecommendations.Add(item);
                    if (item.IsSelected) recoverable += item.EstimatedBytes;
                }
                FormattedRecoverableSize = FormatBytes(recoverable);

                InstalledApps.Clear();
                foreach (var a in apps) InstalledApps.Add(a);
                DiscoveredAppsCount = apps.Count;
                FilterApps(AppSearchText);

                StatusMessage = $"Scan Complete: {FormatBytes(scannedRoot.LogicalSize)} in {scannedRoot.FileCount:N0} files, {scannedRoot.FolderCount:N0} folders.";
            });

            await LoadHistorySnapshotsAsync();
        }
        catch (OperationCanceledException)
        {
            RunOnUIThread(() => StatusMessage = "Scan canceled.");
        }
        catch (Exception ex)
        {
            RunOnUIThread(() => StatusMessage = $"Error during scan: {ex.Message}");
        }
        finally
        {
            RunOnUIThread(() => IsScanning = false);
        }
    }

    [RelayCommand]
    public void CancelScan()
    {
        _cts?.Cancel();
    }

    // --- Large Files & Category Filtering ---
    [RelayCommand]
    public void OpenCategory(FileCategory? category)
    {
        if (category == null) return;
        FilterCategory(category.Name);
    }

    [RelayCommand]
    public void FilterCategory(string categoryName)
    {
        FilterLargeFiles(categoryName);
        CurrentPageTag = "Categories";
    }

    [RelayCommand]
    public void FilterLargeFiles(string filter)
    {
        LargeFileFilter = filter;
        SelectedCategoryTitle = filter == "All" ? "All Files" : $"{filter} Files";
        FilteredLargeFiles.Clear();

        IEnumerable<FileRecord> query = TopLargestFiles;
        if (filter == "> 1 GB") query = query.Where(f => f.LogicalSize >= 1024L * 1024 * 1024);
        else if (filter == "> 100 MB") query = query.Where(f => f.LogicalSize >= 100L * 1024 * 1024);
        else if (filter == "> 10 MB") query = query.Where(f => f.LogicalSize >= 10L * 1024 * 1024);
        else if (!string.Equals(filter, "All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(f =>
                string.Equals(f.Category.ToString(), filter, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f.Category.ToString(), filter.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
        }

        foreach (var f in query)
        {
            FilteredLargeFiles.Add(f);
        }
    }

    // --- Apps Filtering & Actions ---
    public void FilterApps(string query)
    {
        AppSearchText = query;
        FilteredApps.Clear();
        var list = string.IsNullOrWhiteSpace(query)
            ? InstalledApps
            : InstalledApps.Where(a => a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                       a.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase));
        foreach (var a in list)
        {
            FilteredApps.Add(a);
        }
    }

    [RelayCommand]
    public void LaunchAppUninstaller(InstalledApp? app)
    {
        if (app == null) return;
        bool ok = AppDiscoveryService.LaunchUninstaller(app);
        StatusMessage = ok ? $"Launched uninstaller for {app.DisplayName}" : $"Could not launch uninstaller for {app.DisplayName}";
    }

    [RelayCommand]
    public void OpenAppLocation(InstalledApp? app)
    {
        if (app == null) return;
        bool ok = AppDiscoveryService.OpenApplicationLocation(app);
        StatusMessage = ok ? $"Opened {app.InstallLocation}" : $"Location not available for {app.DisplayName}";
    }

    // --- Deletion & Cleanup Commands ---
    public event Action? TreeChanged;

    private void OnTreeChanged()
    {
        if (RootFolder != null)
        {
            FormattedSize = FormatBytes(RootFolder.LogicalSize);
            ScannedFileCount = RootFolder.FileCount;
            ScannedFolderCount = RootFolder.FolderCount;
        }
        TreeChanged?.Invoke();
    }

    [RelayCommand]
    public void DeleteNode(StorageNode? node)
    {
        if (node == null || string.IsNullOrWhiteSpace(node.Path)) return;
        bool ok = _recycleBin.MoveToRecycleBin(node.Path, out var errorReason);
        if (ok)
        {
            StatusMessage = $"Moved {node.Name} to Recycle Bin.";
            node.RemoveFromTree();

            if (node is FileRecord fr)
            {
                TopLargestFiles.Remove(fr);
                FilteredLargeFiles.Remove(fr);

                foreach (var group in DuplicateGroups.ToList())
                {
                    group.Files.Remove(fr);
                    if (group.Files.Count <= 1)
                    {
                        DuplicateGroups.Remove(group);
                    }
                }
                DuplicateGroupCount = DuplicateGroups.Count;
            }

            // Remove just this row: rebuilding the list would reset the scroll position.
            CurrentFolderItems.Remove(node);
            foreach (var item in CurrentFolderItems) item.RefreshPercent();
            OnTreeChanged();
        }
        else
        {
            StatusMessage = $"Cannot delete {node.Name}: {errorReason}";
        }
    }

    [RelayCommand]
    public void CleanDuplicateGroupKeepBest(DuplicateGroup? group)
    {
        if (group == null) return;
        var toDelete = group.RedundantCopies;
        int deleted = 0;
        foreach (var file in toDelete)
        {
            if (_recycleBin.MoveToRecycleBin(file.Path, out _))
            {
                deleted++;
                group.Files.Remove(file);
                file.RemoveFromTree();
            }
        }

        if (group.Files.Count <= 1)
        {
            DuplicateGroups.Remove(group);
        }
        DuplicateGroupCount = DuplicateGroups.Count;
        StatusMessage = $"Cleaned {deleted} redundant copy(ies), kept best copy: {group.SuggestedKeeper?.Name}";
        ApplyExplorerSort();
        OnTreeChanged();
    }

    [RelayCommand]
    public async Task CleanAllDuplicatesKeepBestAsync()
    {
        if (DuplicateGroups.Count == 0)
        {
            StatusMessage = "No duplicate groups found to clean.";
            return;
        }

        int cleanedFiles = 0;
        long savedBytes = 0;

        await Task.Run(() =>
        {
            foreach (var group in DuplicateGroups.ToList())
            {
                foreach (var file in group.RedundantCopies)
                {
                    if (_recycleBin.MoveToRecycleBin(file.Path, out _))
                    {
                        cleanedFiles++;
                        savedBytes += file.LogicalSize;
                        RunOnUIThread(() =>
                        {
                            group.Files.Remove(file);
                            file.RemoveFromTree();
                        });
                    }
                }
            }
        });

        RunOnUIThread(() =>
        {
            foreach (var group in DuplicateGroups.ToList())
            {
                if (group.Files.Count <= 1)
                {
                    DuplicateGroups.Remove(group);
                }
            }
            DuplicateGroupCount = DuplicateGroups.Count;
            StatusMessage = $"Smart duplicate cleanup complete: Removed {cleanedFiles} redundant files, recovered {FormatBytes(savedBytes)}.";
            ApplyExplorerSort();
            OnTreeChanged();
        });
    }

    [RelayCommand]
    public void OpenInExplorer(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            else if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"/select,\"{path}\"", UseShellExecute = true });
            }
        }
        catch { }
    }

    [RelayCommand]
    public async Task ExecuteSelectedCleanupAsync()
    {
        var selected = CleanupRecommendations.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusMessage = "No cleanup items selected.";
            return;
        }

        StatusMessage = $"Cleaning {selected.Count} selected categories...";
        int cleanedCount = 0;
        long recoveredBytes = 0;

        await Task.Run(() =>
        {
            foreach (var item in selected)
            {
                if (Directory.Exists(item.TargetPath) || File.Exists(item.TargetPath))
                {
                    bool ok = _recycleBin.MoveToRecycleBin(item.TargetPath);
                    if (ok)
                    {
                        cleanedCount++;
                        recoveredBytes += item.EstimatedBytes;
                    }
                }
            }
        });

        RunOnUIThread(async () =>
        {
            StatusMessage = $"Cleanup complete: Recovered {FormatBytes(recoveredBytes)} from {cleanedCount} locations.";
            await LoadInitialCleanupOpportunitiesAsync();
        });
    }

    // --- History Diffing ---
    public void CompareSnapshots()
    {
        if (SelectedSnapshot1 != null && SelectedSnapshot2 != null)
        {
            CurrentDiff = new SnapshotDiff
            {
                PreviousSnapshot = SelectedSnapshot1.Id < SelectedSnapshot2.Id ? SelectedSnapshot1 : SelectedSnapshot2,
                CurrentSnapshot = SelectedSnapshot1.Id > SelectedSnapshot2.Id ? SelectedSnapshot1 : SelectedSnapshot2
            };
        }
        else
        {
            CurrentDiff = null;
        }
    }

    [RelayCommand]
    public void DeleteSnapshot(ScanSnapshot? snapshot)
    {
        if (snapshot == null) return;
        _historyDb.DeleteSnapshot(snapshot.Id);
        Snapshots.Remove(snapshot);
        StatusMessage = $"Deleted snapshot from {snapshot.FormattedDate}.";
    }

    // --- Exporting ---
    [RelayCommand]
    public async Task ExportReportAsync()
    {
        try
        {
            var report = new ExportReportData
            {
                TargetPath = CurrentPath,
                FormattedTotalSize = FormattedSize,
                TotalBytes = RootFolder?.LogicalSize ?? 0,
                FileCount = ScannedFileCount,
                FolderCount = ScannedFolderCount,
                DuplicateGroupCount = DuplicateGroupCount,
                Categories = Categories.ToList(),
                TopLargestFiles = TopLargestFiles.ToList(),
                InstalledApps = InstalledApps.ToList(),
                CleanupRecommendations = CleanupRecommendations.ToList()
            };

            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string filePath;
            string content;

            if (ExportFormat == "CSV")
            {
                filePath = Path.Combine(desktop, $"SpaceLens_Report_{timestamp}.csv");
                content = _exportService.ExportToCsv(report, RedactExportPaths);
            }
            else if (ExportFormat == "JSON")
            {
                filePath = Path.Combine(desktop, $"SpaceLens_Report_{timestamp}.json");
                content = _exportService.ExportToJson(report, RedactExportPaths);
            }
            else
            {
                filePath = Path.Combine(desktop, $"SpaceLens_Report_{timestamp}.html");
                content = _exportService.ExportToHtml(report, RedactExportPaths);
            }

            await File.WriteAllTextAsync(filePath, content);
            ExportStatusMessage = $"Report exported to {filePath}";
            StatusMessage = $"Report exported successfully to Desktop.";

            // Reveal in explorer
            OpenInExplorer(filePath);
        }
        catch (Exception ex)
        {
            ExportStatusMessage = $"Export error: {ex.Message}";
        }
    }

    // --- Data Loaders ---
    private async Task LoadInstalledAppsAsync()
    {
        try
        {
            var apps = await Task.Run(() => _appDiscovery.GetInstalledApps());
            RunOnUIThread(() =>
            {
                InstalledApps.Clear();
                foreach (var a in apps) InstalledApps.Add(a);
                DiscoveredAppsCount = apps.Count;
                FilterApps(string.Empty);
            });
        }
        catch { }
    }

    private async Task LoadHistorySnapshotsAsync()
    {
        try
        {
            var list = await Task.Run(() => _historyDb.GetSnapshots());
            RunOnUIThread(() =>
            {
                Snapshots.Clear();
                foreach (var s in list) Snapshots.Add(s);
                if (Snapshots.Count >= 2)
                {
                    SelectedSnapshot1 = Snapshots[1];
                    SelectedSnapshot2 = Snapshots[0];
                    CompareSnapshots();
                }
            });
        }
        catch { }
    }

    private async Task LoadInitialCleanupOpportunitiesAsync()
    {
        try
        {
            var items = await Task.Run(() => _cleanupEngine.DiscoverCleanupOpportunities(RootFolder));
            RunOnUIThread(() =>
            {
                CleanupRecommendations.Clear();
                long recoverable = 0;
                foreach (var i in items)
                {
                    CleanupRecommendations.Add(i);
                    if (i.IsSelected) recoverable += i.EstimatedBytes;
                }
                FormattedRecoverableSize = FormatBytes(recoverable);
            });
        }
        catch { }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{(double)bytes / 1024:F1} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{(double)bytes / (1024 * 1024):F1} MB";
        return $"{(double)bytes / (1024 * 1024 * 1024):F2} GB";
    }
}
