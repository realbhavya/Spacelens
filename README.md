# SpaceLens

**Storage intelligence for Windows.** Scan a drive or folder, see what is taking the space, and move what you don't need to the Recycle Bin.

Built with WinUI 3, the Windows App SDK, C# / .NET 8 and SQLite, with a Material You (Material Design 3) light theme.

![SpaceLens scanning a folder, exploring it, deleting a file and reviewing duplicates](docs/demo.gif)

*Walkthrough on a demo folder.*

## Features

| Page | What it does |
|------|--------------|
| **Overview** | Total scanned size, file count, recoverable space, duplicate groups, size by category and the largest files. |
| **Folder Explorer** | Interactive treemap and sortable list with breadcrumbs. Open an item in Windows Explorer or move it to the Recycle Bin. Totals update as you delete. |
| **File Categories** | Videos, images, documents, audio, archives, executables, development and more, with a filterable list of large files. |
| **Installed Apps** | Searchable list of installed programs, with shortcuts to their uninstaller and install folder. |
| **Duplicates** | Finds identical files, tells true duplicates apart from NTFS hard links and suggests which copy to keep. |
| **Smart Cleanup** | Suggests temporary files, crash dumps, developer build folders, old downloads and empty folders. |
| **History & Growth** | Saves a snapshot after every scan so you can compare how storage changes over time. |
| **Reports & Export** | Saves an HTML report to the Desktop, with optional masking of your user name in paths. |

## Safety

- Deletions go to the **Windows Recycle Bin**. SpaceLens does not erase files permanently.
- Windows system files and folders are **blocked** from deletion, as are files another process has open.
- Symbolic links and junctions are skipped during scans.
- History is stored locally in `%LOCALAPPDATA%\SpaceLens\history.db`.

Disk space is only freed once you empty the Recycle Bin.

## Getting started

### Requirements

- Windows 10 version 1809 or later, or Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Run from source

```powershell
git clone https://github.com/realbhavya/Spacelens.git
cd Spacelens
dotnet run
```

### Build a single portable `.exe`

The result needs no .NET or Windows App SDK installation on the target PC.

```powershell
dotnet publish -c Release -r win-x64 --self-contained `
  -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true `
  -p:EnableMsixTooling=true -p:PublishTrimmed=false -p:PublishProfile= `
  -o publish
```

The executable is not code-signed, so Windows SmartScreen may warn on first launch.

## How duplicate detection works

1. Group files by size.
2. Compare a hash of the first and last 8 KB.
3. Confirm the remaining candidates with a full SHA-256 hash.

Files of 16 KB or less skip straight to the full hash. To stay responsive, only the 1,000 largest size groups are checked.

## Project layout

```text
Domain/          Entities and models
ScanningEngine/  Folder traversal, duplicate detection, classification, cleanup rules, safety guard
Infrastructure/  SQLite history, report export, Windows integration
Presentation/    Views, view model and the treemap control
Assets/          Icons and the Roboto font
```

## Known limitations

- In **Smart Cleanup**, the developer-folder, old-download and empty-folder suggestions report the total for all matches, but cleaning acts only on the first match.
- On the **Reports & Export** page only HTML export works; the CSV and JSON options are not connected yet.
- After a deletion, category and large-file summaries are not fully recalculated until the next scan.
- There are no automated tests.

## Credits

[Roboto](Assets/Fonts/OFL.txt) is used under the SIL Open Font License.
