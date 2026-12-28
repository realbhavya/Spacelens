using System;
using System.Collections.Generic;
using System.IO;

namespace SpaceLens.App.Domain.Models;

public enum CategoryType
{
    Videos,
    Audio,
    Images,
    Documents,
    Archives,
    Development,
    Executables,
    SystemTemp,
    Other
}

public class FileCategory
{
    public CategoryType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = "📁";
    public string HexColor { get; set; } = "#49454F";
    public long TotalBytes { get; set; }
    public int FileCount { get; set; }
    public double PercentageOfTotal { get; set; }

    public string FormattedSize => FormatBytes(TotalBytes);

    private static readonly Dictionary<string, CategoryType> ExtensionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Videos
        { ".mp4", CategoryType.Videos }, { ".mkv", CategoryType.Videos }, { ".avi", CategoryType.Videos },
        { ".mov", CategoryType.Videos }, { ".wmv", CategoryType.Videos }, { ".flv", CategoryType.Videos },
        { ".webm", CategoryType.Videos }, { ".m4v", CategoryType.Videos }, { ".mpeg", CategoryType.Videos },

        // Audio
        { ".mp3", CategoryType.Audio }, { ".wav", CategoryType.Audio }, { ".flac", CategoryType.Audio },
        { ".aac", CategoryType.Audio }, { ".ogg", CategoryType.Audio }, { ".wma", CategoryType.Audio },
        { ".m4a", CategoryType.Audio }, { ".opus", CategoryType.Audio },

        // Images
        { ".jpg", CategoryType.Images }, { ".jpeg", CategoryType.Images }, { ".png", CategoryType.Images },
        { ".gif", CategoryType.Images }, { ".bmp", CategoryType.Images }, { ".webp", CategoryType.Images },
        { ".svg", CategoryType.Images }, { ".ico", CategoryType.Images }, { ".raw", CategoryType.Images },
        { ".psd", CategoryType.Images }, { ".tiff", CategoryType.Images },

        // Documents
        { ".pdf", CategoryType.Documents }, { ".docx", CategoryType.Documents }, { ".doc", CategoryType.Documents },
        { ".xlsx", CategoryType.Documents }, { ".xls", CategoryType.Documents }, { ".pptx", CategoryType.Documents },
        { ".ppt", CategoryType.Documents }, { ".txt", CategoryType.Documents }, { ".md", CategoryType.Documents },
        { ".csv", CategoryType.Documents }, { ".rtf", CategoryType.Documents }, { ".epub", CategoryType.Documents },

        // Archives
        { ".zip", CategoryType.Archives }, { ".rar", CategoryType.Archives }, { ".7z", CategoryType.Archives },
        { ".tar", CategoryType.Archives }, { ".gz", CategoryType.Archives }, { ".bz2", CategoryType.Archives },
        { ".iso", CategoryType.Archives }, { ".cab", CategoryType.Archives }, { ".xz", CategoryType.Archives },

        // Development
        { ".cs", CategoryType.Development }, { ".js", CategoryType.Development }, { ".ts", CategoryType.Development },
        { ".json", CategoryType.Development }, { ".py", CategoryType.Development }, { ".cpp", CategoryType.Development },
        { ".h", CategoryType.Development }, { ".c", CategoryType.Development }, { ".java", CategoryType.Development },
        { ".html", CategoryType.Development }, { ".css", CategoryType.Development }, { ".xml", CategoryType.Development },
        { ".dll", CategoryType.Development }, { ".pdb", CategoryType.Development }, { ".obj", CategoryType.Development },
        { ".o", CategoryType.Development }, { ".pyc", CategoryType.Development }, { ".map", CategoryType.Development },

        // Executables & Installers
        { ".exe", CategoryType.Executables }, { ".msi", CategoryType.Executables }, { ".bat", CategoryType.Executables },
        { ".cmd", CategoryType.Executables }, { ".ps1", CategoryType.Executables }, { ".vbs", CategoryType.Executables },

        // System & Temp
        { ".tmp", CategoryType.SystemTemp }, { ".temp", CategoryType.SystemTemp }, { ".log", CategoryType.SystemTemp },
        { ".dmp", CategoryType.SystemTemp }, { ".cache", CategoryType.SystemTemp }, { ".bak", CategoryType.SystemTemp }
    };

    public static CategoryType Classify(string path, string extension)
    {
        // Check path keywords for development artifacts
        var normalizedPath = path.Replace('\\', '/');
        if (normalizedPath.Contains("/node_modules/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/.git/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/.vs/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/bin/Debug/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/bin/Release/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/obj/Debug/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/obj/Release/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/.gradle/", StringComparison.OrdinalIgnoreCase))
        {
            return CategoryType.Development;
        }

        if (normalizedPath.Contains("/Temp/", StringComparison.OrdinalIgnoreCase) ||
            normalizedPath.Contains("/CrashDumps/", StringComparison.OrdinalIgnoreCase))
        {
            return CategoryType.SystemTemp;
        }

        if (!string.IsNullOrEmpty(extension) && ExtensionMap.TryGetValue(extension, out var cat))
        {
            return cat;
        }

        return CategoryType.Other;
    }

    public static string GetHexColor(CategoryType type) => type switch
    {
        CategoryType.Videos => "#B3261E",       // Red
        CategoryType.Audio => "#A14000",        // Orange
        CategoryType.Images => "#7A5900",       // Yellow/Amber
        CategoryType.Documents => "#6750A4",    // Blue
        CategoryType.Archives => "#7B4FB5",     // Purple
        CategoryType.Development => "#146C2E",  // Emerald Green
        CategoryType.Executables => "#A8326E",  // Pink
        CategoryType.SystemTemp => "#49454F",   // Slate Gray
        _ => "#49454F"                          // Light Slate
    };

    public static string GetIcon(CategoryType type) => type switch
    {
        CategoryType.Videos => "🎬",
        CategoryType.Audio => "🎵",
        CategoryType.Images => "🖼️",
        CategoryType.Documents => "📄",
        CategoryType.Archives => "📦",
        CategoryType.Development => "💻",
        CategoryType.Executables => "⚙️",
        CategoryType.SystemTemp => "🗑️",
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
