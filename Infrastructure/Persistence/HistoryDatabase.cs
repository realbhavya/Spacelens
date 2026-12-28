using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;
using SpaceLens.App.Domain.Models;

namespace SpaceLens.App.Infrastructure.Persistence;

public class HistoryDatabase
{
    private readonly string _dbPath;

    public HistoryDatabase()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = Path.Combine(localAppData, "SpaceLens");
        Directory.CreateDirectory(appFolder);
        _dbPath = Path.Combine(appFolder, "history.db");
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS Snapshots (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                ScanDate TEXT NOT NULL,
                RootPath TEXT NOT NULL,
                TotalLogicalSize INTEGER NOT NULL,
                FileCount INTEGER NOT NULL,
                FolderCount INTEGER NOT NULL DEFAULT 0
            );
        ";
        command.ExecuteNonQuery();
    }

    public void SaveSnapshot(string rootPath, long size, int fileCount, int folderCount = 0)
    {
        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO Snapshots (ScanDate, RootPath, TotalLogicalSize, FileCount, FolderCount)
            VALUES ($date, $path, $size, $count, $folders);
        ";
        command.Parameters.AddWithValue("$date", DateTime.UtcNow.ToString("o"));
        command.Parameters.AddWithValue("$path", rootPath);
        command.Parameters.AddWithValue("$size", size);
        command.Parameters.AddWithValue("$count", fileCount);
        command.Parameters.AddWithValue("$folders", folderCount);
        
        command.ExecuteNonQuery();
    }

    public List<ScanSnapshot> GetSnapshots()
    {
        var list = new List<ScanSnapshot>();
        try
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "SELECT Id, ScanDate, RootPath, TotalLogicalSize, FileCount, FolderCount FROM Snapshots ORDER BY Id DESC LIMIT 50;";
            
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new ScanSnapshot
                {
                    Id = reader.GetInt64(0),
                    ScanDate = DateTime.TryParse(reader.GetString(1), out var dt) ? dt : DateTime.UtcNow,
                    RootPath = reader.GetString(2),
                    TotalLogicalSize = reader.GetInt64(3),
                    FileCount = reader.GetInt32(4),
                    FolderCount = reader.IsDBNull(5) ? 0 : reader.GetInt32(5)
                });
            }
        }
        catch { }
        return list;
    }

    public bool DeleteSnapshot(long id)
    {
        try
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();

            var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Snapshots WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", id);
            return command.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }
}
