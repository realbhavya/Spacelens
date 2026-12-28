using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Domain.Models;

namespace SpaceLens.App.ScanningEngine.Traversal;

public class FolderScanner
{
    private static readonly EnumerationOptions ScanOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        ReturnSpecialDirectories = false,
        RecurseSubdirectories = false
    };

    public async Task<FolderRecord> ScanAsync(string rootPath, CancellationToken token = default)
    {
        var cleanPath = (rootPath ?? string.Empty).Trim().Trim('"', '\'');
        if (string.IsNullOrWhiteSpace(cleanPath))
            throw new ArgumentException("Path cannot be empty.");

        if (!Directory.Exists(cleanPath))
            throw new DirectoryNotFoundException($"Directory not found: {cleanPath}");

        return await Task.Run(() =>
        {
            var rootDir = new DirectoryInfo(cleanPath);
            var rootRecord = new FolderRecord
            {
                Name = string.IsNullOrEmpty(rootDir.Name) ? rootDir.FullName : rootDir.Name,
                Path = rootDir.FullName,
                Parent = null
            };

            // 1. Process root direct files
            try
            {
                foreach (var file in rootDir.EnumerateFiles("*", ScanOptions))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        var fileRecord = new FileRecord
                        {
                            Name = file.Name,
                            Path = file.FullName,
                            LogicalSize = file.Length,
                            Extension = file.Extension,
                            LastModified = file.LastWriteTime,
                            Category = FileCategory.Classify(file.FullName, file.Extension),
                            Parent = rootRecord
                        };
                        rootRecord.Children.Add(fileRecord);
                        rootRecord.LogicalSize += fileRecord.LogicalSize;
                        rootRecord.FileCount++;
                    }
                    catch
                    {
                        rootRecord.InaccessibleCount++;
                    }
                }
            }
            catch
            {
                rootRecord.InaccessibleCount++;
            }

            // 2. Enumerate top-level subdirectories
            var topSubDirs = new List<DirectoryInfo>();
            try
            {
                foreach (var d in rootDir.EnumerateDirectories("*", ScanOptions))
                {
                    topSubDirs.Add(d);
                }
            }
            catch
            {
                rootRecord.InaccessibleCount++;
                return rootRecord;
            }

            // 3. Parallel scan across top-level subdirectories
            var parallelResults = new ConcurrentBag<FolderRecord>();
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount),
                CancellationToken = token
            };

            try
            {
                Parallel.ForEach(topSubDirs, parallelOptions, subDir =>
                {
                    token.ThrowIfCancellationRequested();
                    var subFolderRecord = ScanDirectory(subDir, rootRecord, token);
                    parallelResults.Add(subFolderRecord);
                });
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                rootRecord.InaccessibleCount++;
            }

            // 4. Aggregate results into root
            foreach (var subFolderRecord in parallelResults)
            {
                rootRecord.Children.Add(subFolderRecord);
                rootRecord.LogicalSize += subFolderRecord.LogicalSize;
                rootRecord.FileCount += subFolderRecord.FileCount;
                rootRecord.FolderCount += subFolderRecord.FolderCount + 1;
                rootRecord.InaccessibleCount += subFolderRecord.InaccessibleCount;
            }

            return rootRecord;
        }, token);
    }

    private FolderRecord ScanDirectory(DirectoryInfo dir, FolderRecord? parent, CancellationToken token)
    {
        var record = new FolderRecord
        {
            Name = dir.Name,
            Path = dir.FullName,
            Parent = parent
        };

        try
        {
            foreach (var file in dir.EnumerateFiles("*", ScanOptions))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var fileRecord = new FileRecord
                    {
                        Name = file.Name,
                        Path = file.FullName,
                        LogicalSize = file.Length,
                        Extension = file.Extension,
                        LastModified = file.LastWriteTime,
                        Category = FileCategory.Classify(file.FullName, file.Extension),
                        Parent = record
                    };
                    
                    record.Children.Add(fileRecord);
                    record.LogicalSize += fileRecord.LogicalSize;
                    record.FileCount++;
                }
                catch
                {
                    record.InaccessibleCount++;
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            record.InaccessibleCount++;
        }

        try
        {
            foreach (var subDir in dir.EnumerateDirectories("*", ScanOptions))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var subFolderRecord = ScanDirectory(subDir, record, token);
                    
                    record.Children.Add(subFolderRecord);
                    record.LogicalSize += subFolderRecord.LogicalSize;
                    record.FileCount += subFolderRecord.FileCount;
                    record.FolderCount += subFolderRecord.FolderCount + 1;
                    record.InaccessibleCount += subFolderRecord.InaccessibleCount;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    record.InaccessibleCount++;
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            record.InaccessibleCount++;
        }

        return record;
    }
}
