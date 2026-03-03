# FolderClean

A Windows desktop app for batch folder deletion. Browse any directory, select multiple subfolders, and delete them in one action — with safety checks to protect system paths.

## Features

- Browse folder trees with size, file count, and last modified date
- Multi-select folders for batch deletion (Recycle Bin or permanent)
- Keyboard navigation (arrow keys, Space to select, Delete / Shift+Delete)
- Protected system paths (Windows, Program Files, AppData) are locked and cannot be deleted
- Light/Dark theme with automatic Windows system theme detection
- Remembers last opened folder and auto-scans on next launch

## Requirements

- Windows 10 or 11
- [.NET 9 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/9.0)

## Build & Run

```bash
cd FolderClean
dotnet run
```

Or open `FolderClean.csproj` in Visual Studio / Rider and press F5.

## Tech Stack

- WPF + C# (.NET 9)
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) 8.3.2
