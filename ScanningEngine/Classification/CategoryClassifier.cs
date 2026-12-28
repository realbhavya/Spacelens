using System;
using System.Collections.Generic;
using System.Linq;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Domain.Models;

namespace SpaceLens.App.ScanningEngine.Classification;

public class CategoryClassifier
{
    public List<FileCategory> AnalyzeCategories(FolderRecord root)
    {
        var categoryTotals = new Dictionary<CategoryType, (long bytes, int count)>();
        foreach (CategoryType type in Enum.GetValues<CategoryType>())
        {
            categoryTotals[type] = (0, 0);
        }

        var allFiles = new List<FileRecord>();
        CollectFiles(root, allFiles);

        long totalAllBytes = Math.Max(1, root.LogicalSize);

        foreach (var file in allFiles)
        {
            var current = categoryTotals[file.Category];
            categoryTotals[file.Category] = (current.bytes + file.LogicalSize, current.count + 1);
        }

        var result = new List<FileCategory>();
        foreach (var kvp in categoryTotals.OrderByDescending(k => k.Value.bytes))
        {
            if (kvp.Value.count > 0 || kvp.Key == CategoryType.Documents || kvp.Key == CategoryType.Videos || kvp.Key == CategoryType.Development)
            {
                result.Add(new FileCategory
                {
                    Type = kvp.Key,
                    Name = kvp.Key.ToString(),
                    Icon = FileCategory.GetIcon(kvp.Key),
                    HexColor = FileCategory.GetHexColor(kvp.Key),
                    TotalBytes = kvp.Value.bytes,
                    FileCount = kvp.Value.count,
                    PercentageOfTotal = Math.Round((double)kvp.Value.bytes / totalAllBytes * 100.0, 1)
                });
            }
        }

        return result;
    }

    private void CollectFiles(FolderRecord? node, List<FileRecord> files)
    {
        if (node?.Children == null) return;

        foreach (var child in node.Children)
        {
            if (child is FileRecord fr)
            {
                files.Add(fr);
            }
            else if (child is FolderRecord folder)
            {
                CollectFiles(folder, files);
            }
        }
    }
}
