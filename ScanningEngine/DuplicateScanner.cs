using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Infrastructure.WindowsIntegration;

namespace SpaceLens.App.ScanningEngine;

public class DuplicateGroup
{
    public long FileSize { get; set; }
    public List<FileRecord> Files { get; set; } = new();

    public int FileCount => Files.Count;
    public string FormattedSize => FileSize < 1024 ? $"{FileSize} B" 
        : (FileSize < 1024 * 1024 ? $"{(double)FileSize / 1024:F1} KB" 
        : $"{(double)FileSize / (1024 * 1024):F1} MB");
    public string MatchCountText => $"{Files.Count} copies";

    public bool IsPhysicalHardLink { get; set; }
    public string LinkStatusText => IsPhysicalHardLink 
        ? "🔗 Hardlinked (Shares same disk sectors - 0 B waste)" 
        : "⚠️ True Duplicates (Consumes duplicate disk space)";

    public string LinkStatusColor => IsPhysicalHardLink ? "#6750A4" : "#8A5000";

    public long ActualRecoverableBytes => IsPhysicalHardLink ? 0 : Math.Max(0, (Files.Count - 1) * FileSize);
    public string FormattedRecoverableSize => StorageNode.FormatBytes(ActualRecoverableBytes);

    public FileRecord? SuggestedKeeper => Files.FirstOrDefault(f => f.IsSuggestedKeeper) ?? Files.FirstOrDefault();
    public List<FileRecord> RedundantCopies => Files.Where(f => !f.IsSuggestedKeeper).ToList();
}

public class DuplicateScanner
{
    // ponytail: 3-stage duplicate detection (size -> 16KB sample hash -> full SHA256) bounded to top candidate groups for responsiveness.
    // upgrade path: add optional byte-by-byte direct verification for absolute collision safety.
    public List<DuplicateGroup> FindDuplicates(FolderRecord root)
    {
        if (root == null) return new List<DuplicateGroup>();

        var allFiles = new List<FileRecord>();
        CollectFiles(root, allFiles);

        // Stage 1: Group by non-zero size, prioritize larger files
        var sizeGroups = allFiles
            .GroupBy(f => f.LogicalSize)
            .Where(g => g.Count() > 1 && g.Key > 0)
            .OrderByDescending(g => g.Key)
            .Take(1000)
            .ToList();
        
        var duplicates = new List<DuplicateGroup>();

        foreach (var sizeGroup in sizeGroups)
        {
            var files = sizeGroup.ToList();

            // Small files (<= 16KB): compute full hash directly
            if (sizeGroup.Key <= 16 * 1024)
            {
                var fullHashGroups = GroupByHash(files, f => GetFullHash(f.Path));
                foreach (var hg in fullHashGroups.Values.Where(v => v.Count > 1))
                {
                    var group = new DuplicateGroup { FileSize = sizeGroup.Key, Files = hg };
                    ProcessDuplicateGroupMetadata(group);
                    duplicates.Add(group);
                }
                continue;
            }

            // Stage 2: Partial hash (first 8KB + last 8KB) for larger files
            var partialHashGroups = GroupByHash(files, f => GetPartialHash(f.Path, sizeGroup.Key));

            // Stage 3: Full SHA256 only for groups that collide on partial hash
            foreach (var candidateGroup in partialHashGroups.Values.Where(v => v.Count > 1))
            {
                var fullHashGroups = GroupByHash(candidateGroup, f => GetFullHash(f.Path));
                foreach (var hg in fullHashGroups.Values.Where(v => v.Count > 1))
                {
                    var group = new DuplicateGroup { FileSize = sizeGroup.Key, Files = hg };
                    ProcessDuplicateGroupMetadata(group);
                    duplicates.Add(group);
                }
            }
        }

        return duplicates;
    }

    private void ProcessDuplicateGroupMetadata(DuplicateGroup group)
    {
        if (group.Files == null || group.Files.Count <= 1) return;

        // 1. Detect hardlinks and softlinks
        PhysicalFileIdentifier? firstId = null;
        bool allShareHardLink = true;

        foreach (var file in group.Files)
        {
            file.IsReparsePoint = FileLinkDetector.IsReparsePoint(file.Path);
            var (id, linkCount) = FileLinkDetector.GetPhysicalFileId(file.Path);
            file.HardLinkCount = linkCount;

            if (id.IsValid)
            {
                if (firstId == null)
                {
                    firstId = id;
                }
                else if (!firstId.Value.Equals(id))
                {
                    allShareHardLink = false;
                }
            }
            else
            {
                allShareHardLink = false;
            }

            file.IsHardLink = linkCount > 1;
            file.AccessibilityScore = CalculateAccessibilityScore(file.Path);
        }

        group.IsPhysicalHardLink = allShareHardLink && firstId.HasValue && firstId.Value.IsValid;

        // 2. Rank for best keeper
        var ranked = group.Files.OrderByDescending(f => f.AccessibilityScore).ToList();
        for (int i = 0; i < ranked.Count; i++)
        {
            ranked[i].IsSuggestedKeeper = (i == 0);
            ranked[i].IsSuggestedToDelete = (i > 0);
        }
    }

    public static int CalculateAccessibilityScore(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return 0;
        int score = 1000;

        var norm = path.Replace('/', '\\');
        var segments = norm.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        // Shallow paths preferred
        score -= segments.Length * 40;

        var lower = norm.ToLowerInvariant();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).ToLowerInvariant();

        if (lower.StartsWith(Path.Combine(userProfile, "downloads").ToLowerInvariant())) score += 350;
        else if (lower.StartsWith(Path.Combine(userProfile, "desktop").ToLowerInvariant())) score += 250;
        else if (lower.StartsWith(Path.Combine(userProfile, "documents").ToLowerInvariant())) score += 200;
        else if (lower.StartsWith(Path.Combine(userProfile, "pictures").ToLowerInvariant()) || 
                 lower.StartsWith(Path.Combine(userProfile, "videos").ToLowerInvariant())) score += 150;

        // Junk / cache / deep code penalties
        if (lower.Contains(@"\appdata\") || lower.Contains(@"\temp\") || lower.Contains(@"\cache\")) score -= 300;
        if (lower.Contains(@"\node_modules\") || lower.Contains(@"\.git\") || lower.Contains(@"\.vs\") || lower.Contains(@"\bin\debug\")) score -= 400;

        score -= Math.Min(150, norm.Length);
        return score;
    }

    private void CollectFiles(FolderRecord node, List<FileRecord> files)
    {
        if (node?.Children == null) return;

        foreach (var child in node.Children)
        {
            if (child is FileRecord fr) files.Add(fr);
            else if (child is FolderRecord folder) CollectFiles(folder, files);
        }
    }

    private Dictionary<string, List<FileRecord>> GroupByHash(List<FileRecord> files, Func<FileRecord, string?> hashFunc)
    {
        var dict = new Dictionary<string, List<FileRecord>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var hash = hashFunc(file);
            if (hash != null)
            {
                if (!dict.TryGetValue(hash, out var list))
                {
                    list = new List<FileRecord>();
                    dict[hash] = list;
                }
                list.Add(file);
            }
        }
        return dict;
    }

    private string? GetPartialHash(string path, long fileSize)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 16384);
            const int sampleSize = 8192;
            byte[] buffer = new byte[sampleSize * 2];
            int bytesRead1 = stream.Read(buffer, 0, sampleSize);
            
            int bytesRead2 = 0;
            if (fileSize > sampleSize && stream.CanSeek)
            {
                long seekPos = Math.Max(0, fileSize - sampleSize);
                stream.Seek(seekPos, SeekOrigin.Begin);
                bytesRead2 = stream.Read(buffer, bytesRead1, sampleSize);
            }

            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(buffer, 0, bytesRead1 + bytesRead2);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return null; // Ignore locked/inaccessible files
        }
    }

    private string? GetFullHash(string path)
    {
        try
        {
            using var sha256 = SHA256.Create();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536);
            var hash = sha256.ComputeHash(stream);
            return Convert.ToHexString(hash);
        }
        catch
        {
            return null; // Ignore locked/inaccessible files
        }
    }
}
