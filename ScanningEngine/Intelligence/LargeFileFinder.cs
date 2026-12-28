using System.Collections.Generic;
using System.Linq;
using SpaceLens.App.Domain.Entities;

namespace SpaceLens.App.ScanningEngine.Intelligence;

public class LargeFileFinder
{
    public List<FileRecord> FindTopLargestFiles(FolderRecord root, int limit = 100)
    {
        if (root == null) return new List<FileRecord>();

        var allFiles = new List<FileRecord>();
        CollectFiles(root, allFiles);

        return allFiles
            .OrderByDescending(f => f.LogicalSize)
            .Take(limit)
            .ToList();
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
