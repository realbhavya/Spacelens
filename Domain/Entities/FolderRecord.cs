using System.Collections.Generic;

namespace SpaceLens.App.Domain.Entities;

public class FolderRecord : StorageNode
{
    public List<StorageNode> Children { get; set; } = new();
    public int FileCount { get; set; }
    public int FolderCount { get; set; }
    
    // Inaccessible/Protected count for accuracy
    public int InaccessibleCount { get; set; }
}
