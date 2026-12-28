using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SpaceLens.App.Infrastructure.WindowsIntegration;

public record struct PhysicalFileIdentifier(uint VolumeSerialNumber, ulong FileIndex)
{
    public bool IsValid => VolumeSerialNumber != 0 || FileIndex != 0;
}

public static class FileLinkDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BY_HANDLE_FILE_INFORMATION
    {
        public uint dwFileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
        public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
        public uint dwVolumeSerialNumber;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint nNumberOfLinks;
        public uint nFileIndexHigh;
        public uint nFileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out BY_HANDLE_FILE_INFORMATION lpFileInformation);

    public static bool IsReparsePoint(string path)
    {
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                var attrs = File.GetAttributes(path);
                return attrs.HasFlag(FileAttributes.ReparsePoint);
            }
        }
        catch { }
        return false;
    }

    // ponytail: query NTFS file record ID (MFT index) to discover exact hardlinks with 0 false positives
    public static (PhysicalFileIdentifier Id, uint LinkCount) GetPhysicalFileId(string path)
    {
        if (!File.Exists(path)) return (default, 1);

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (GetFileInformationByHandle(stream.SafeFileHandle, out var info))
            {
                ulong fileIndex = ((ulong)info.nFileIndexHigh << 32) | info.nFileIndexLow;
                return (new PhysicalFileIdentifier(info.dwVolumeSerialNumber, fileIndex), info.nNumberOfLinks);
            }
        }
        catch { }

        return (default, 1);
    }
}
