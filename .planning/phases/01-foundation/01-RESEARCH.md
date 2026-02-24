# Phase 1 Research: Foundation

**Researched:** 2026-02-24
**Domain:** WPF + .NET 9, async directory scanning, IProgress<T>, MVVM (CommunityToolkit.Mvvm), path safety
**Confidence:** HIGH (all major findings verified against official Microsoft docs and official packages)

---

<user_constraints>
## User Constraints (from CONTEXT.md)

### Locked Decisions

**App startup state:**
- Window opens to an empty state (no auto-launching folder picker)
- Centered "Browse folder" button with a short instruction above it (e.g. "Select a folder to scan and clean up")
- Window title is always "FolderClean" — static, no dynamic path in title bar
- Empty state is minimal: instruction text + button, no branding/logo

**Scan progress style:**
- Phase 1: spinner while scan is initializing, switches to live folder counter once folders start coming in ("Scanned 342 folders...")
- Progress indicator lives in a status bar at the bottom of the window
- A Cancel button appears next to the progress indicator during scanning
- After scan completes: status bar shows a summary (e.g. "Scan complete — 1,204 folders, 48.2 GB")

**Protected path behavior:**
- Protected folders appear in the tree but are grayed out with their checkbox disabled
- A tooltip on hover explains why the folder cannot be selected
- Protected paths (hardcoded denylist): C:\Windows, C:\Program Files, C:\Program Files (x86), C:\Users\[user]\AppData
- Protection applies to the parent folder ONLY — subfolders inside a protected parent are still selectable and deletable
- Access-denied folders during scan (SAFE-02): skipped with a visible indicator in the tree (not hidden, not a crash)

### Claude's Discretion
- Exact tooltip copy for protected paths
- Visual style of the grayed-out state (color, icon, opacity)
- Exact visual indicator for access-denied scan errors
- Empty state layout proportions and typography

### Deferred Ideas (OUT OF SCOPE)
None — discussion stayed within phase scope.
</user_constraints>

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| SAFE-01 | Protected system paths (C:\Windows, C:\Program Files, C:\Users\[user]\AppData) cannot be selected for deletion | Denylist pattern section: Path.GetFullPath + StringComparison.OrdinalIgnoreCase normalization; Environment.GetFolderPath resolution |
| SAFE-02 | Access and permission errors during scan are handled gracefully — affected folders are skipped with a visible indicator, not a crash | Directory enumeration section: manual per-directory try/catch pattern; IgnoreInaccessible caveat documented |
| SCAN-04 | Progress indicator is shown while scanning is in progress | IProgress<T> section: Progress<T> auto-marshals to UI thread; IsIndeterminate ProgressBar for spinner phase |
| SCAN-05 | Folder sizes update progressively in real-time as the scan proceeds | IProgress<T> streaming with ScanProgressReport DTO; progress throttling to prevent UI flood |
</phase_requirements>

---

## Summary

WPF on .NET 9 uses SDK-style `.csproj` with `<UseWPF>true</UseWPF>` and `net9.0-windows` TFM. The project scaffold is minimal and well-defined. CommunityToolkit.Mvvm 8.3.x (stable) provides source-generated MVVM with `[ObservableProperty]` and `[RelayCommand]` attributes; version 8.4 adds partial properties but requires `<LangVersion>preview</LangVersion>` which is unnecessary risk for a new project — use 8.3.x with the field-annotation pattern. The async scan engine uses `Task.Run` + `IProgress<T>` via `Progress<T>` for thread-safe UI updates; `IgnoreInaccessible = true` on `EnumerationOptions` silently skips inaccessible directories but has a known edge case at the root level, so the scan engine must use manual per-directory try/catch for collecting access-denied paths rather than relying on `IgnoreInaccessible` alone.

**Primary recommendation:** Build around `Task.Run` + `IProgress<ScanProgressReport>` + `CancellationToken`. Use manual recursive enumeration with per-directory `try/catch(UnauthorizedAccessException)` to collect denied paths into a list. Normalize all denylist paths at startup with `Path.GetFullPath().TrimEnd('\\')` and compare with `StringComparison.OrdinalIgnoreCase`.

---

## 1. WPF + .NET 9 Project Scaffold

### Minimal .csproj (SDK-style)

**Confidence:** HIGH — verified against Microsoft Learn (dotnet/standard/frameworks)

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net9.0-windows</TargetFramework>
    <UseWPF>true</UseWPF>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <!-- Prevent duplicate compile items from SDK defaults -->
    <!-- Do NOT explicitly include .xaml or .cs files — SDK handles them -->
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="CommunityToolkit.Mvvm" Version="8.3.2" />
  </ItemGroup>

</Project>
```

Key rules:
- TFM must be `net9.0-windows` (not `net9.0`) — WPF requires the `-windows` suffix
- `<UseWPF>true</UseWPF>` activates XAML compilation and WPF SDK includes
- Do NOT list `.xaml` or `.cs` files explicitly — the SDK auto-includes them; doing so causes NETSDK1022 duplicate item errors
- `<ApplicationManifest>app.manifest</ApplicationManifest>` embeds the manifest at build time

### Default Project File Structure

```
FolderClean/
├── FolderClean.csproj
├── app.manifest
├── App.xaml
├── App.xaml.cs
├── MainWindow.xaml
├── MainWindow.xaml.cs
└── ViewModels/
    └── MainViewModel.cs
```

### app.manifest — Complete File

**Confidence:** HIGH — pattern verified from Microsoft WPF-Samples official repo and Microsoft Learn compatibility docs

The GUID `{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}` covers both Windows 10 AND Windows 11 — they share the same compatibility GUID.

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="FolderClean.app"/>

  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <!-- asInvoker: runs without elevation — correct for a folder browser -->
        <!-- requireAdministrator: only if you need system-wide access (NOT needed here) -->
        <requestedExecutionLevel level="asInvoker" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>

  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <!-- Windows 10 and Windows 11 share this GUID -->
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>

  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <!-- WPF is automatically DPI-aware, but explicit declaration is best practice -->
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/PM</dpiAware>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
      <!-- CRITICAL: Must be present from day one per STATE.md decision -->
      <longPathAware xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">true</longPathAware>
    </windowsSettings>
  </application>

</assembly>
```

**UAC level rationale:** `asInvoker` is correct. FolderClean reads user-owned directories and deletes user-selected folders. Elevating to `requireAdministrator` would break drag-and-drop from non-elevated Explorer windows and is unnecessary for the target use case. The app will naturally hit `UnauthorizedAccessException` for system directories — that is expected and handled gracefully (SAFE-02).

---

## 2. Async Scan Engine Pattern

**Confidence:** HIGH — verified against Microsoft Learn async docs, Progress<T> .NET blog

### Core Pattern: Task.Run + IProgress<T> + CancellationToken

The correct .NET 9 WPF pattern is:
1. `Progress<T>` is created on the UI thread — it captures `SynchronizationContext` at construction time
2. `Task.Run` offloads CPU-bound scanning to the thread pool
3. `progress.Report(...)` is called from the background thread — `Progress<T>` automatically marshals the callback to the UI thread
4. `CancellationToken.ThrowIfCancellationRequested()` provides cooperative cancellation

**Do NOT use `BackgroundWorker`** — it is a legacy API, not compatible with modern async/await patterns, and harder to compose with `CancellationToken`.

**Do NOT use `Dispatcher.InvokeAsync` inside the scan loop** — it creates per-update marshaling overhead and couples scan logic to the UI layer. `IProgress<T>` is the correct abstraction.

### ViewModel Command Pattern (CommunityToolkit.Mvvm)

```csharp
// MainViewModel.cs
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

public partial class MainViewModel : ObservableObject
{
    private CancellationTokenSource? _scanCts;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isSpinnerVisible;

    // RelayCommand with CancellationToken auto-generates CancelScanCommand too
    [RelayCommand(IncludeCancelCommand = true)]
    private async Task StartScanAsync(string rootPath, CancellationToken token)
    {
        IsScanning = true;
        IsSpinnerVisible = true;
        StatusText = "Initializing scan...";

        var progress = new Progress<ScanProgressReport>(OnProgressReceived);

        try
        {
            await Task.Run(() => ScanService.ScanAsync(rootPath, progress, token), token);
            // Final summary is set in OnProgressReceived when IsComplete = true
        }
        catch (OperationCanceledException)
        {
            StatusText = "Scan cancelled.";
        }
        finally
        {
            IsScanning = false;
            IsSpinnerVisible = false;
        }
    }

    private void OnProgressReceived(ScanProgressReport report)
    {
        // This runs on the UI thread — safe to update ObservableProperties directly
        if (report.FolderCount == 1)
        {
            // First folder arrived — switch from spinner to counter
            IsSpinnerVisible = false;
        }

        if (report.IsComplete)
        {
            StatusText = $"Scan complete — {report.FolderCount:N0} folders, {FormatSize(report.TotalBytes)}";
        }
        else
        {
            StatusText = $"Scanned {report.FolderCount:N0} folders...";
        }
    }
}
```

### Progress Report DTO

```csharp
// ScanProgressReport.cs
public sealed record ScanProgressReport(
    int FolderCount,
    long TotalBytes,
    string CurrentPath,
    bool IsComplete = false
);
```

### Spinner to Counter Transition

The transition logic:
- **Spinner phase:** `IsIndeterminate ProgressBar` is visible; status text = "Initializing scan..."
- **Counter phase:** As soon as `FolderCount >= 1` is received, hide spinner, show status text counter
- **Complete:** Hide all scan indicators, show summary text in StatusBar

This is controlled purely by ViewModel properties bound to XAML visibility — no code-behind needed.

---

## 3. IProgress<T> Streaming Updates

**Confidence:** HIGH — verified against official .NET Blog (Stephen Toub, "Async in 4.5") and Microsoft Learn

### How Progress<T> Works

`Progress<T>` captures `SynchronizationContext.Current` at the time of construction. When `Report(T)` is called from any thread, it posts the callback to the captured context (the UI thread in WPF). This is automatic — no `Dispatcher.InvokeAsync` needed.

**Critical rule:** Always construct `Progress<T>` on the UI thread. If constructed on a background thread, it captures no synchronization context and callbacks run on the thread pool — which is wrong for UI updates.

```csharp
// CORRECT: constructed in event handler (UI thread)
private async void BrowseButton_Click(object sender, RoutedEventArgs e)
{
    var progress = new Progress<ScanProgressReport>(report =>
    {
        // This lambda runs on the UI thread automatically
        ViewModel.HandleProgress(report);
    });
    await ViewModel.StartScanAsync(selectedPath, progress);
}
```

### Progress Throttling

Reporting every single directory will flood the UI message pump when scanning large trees (100,000+ folders). Throttle by reporting every N folders:

```csharp
// Inside ScanService.ScanAsync — called on background thread
private static int _reportInterval = 50; // report every 50 folders

if (folderCount % _reportInterval == 0)
{
    progress?.Report(new ScanProgressReport(folderCount, totalBytes, currentPath));
}
```

This is a MEDIUM confidence recommendation — exact throttle interval should be tuned empirically. 50 is a reasonable starting point; some implementations use 100.

### IProgress vs Direct Dispatcher Comparison

| Approach | Thread-safe | Couples scan to UI | Testable | Recommended |
|----------|------------|-------------------|----------|-------------|
| `IProgress<T>` | Yes (auto) | No | Yes | YES |
| `Dispatcher.InvokeAsync` | Yes | Yes (hard dep) | No | No |
| `BackgroundWorker.ProgressChanged` | Yes | Somewhat | No | No |

---

## 4. Directory Enumeration with Error Handling

**Confidence:** HIGH for the manual recursion pattern; MEDIUM for IgnoreInaccessible behavior (known bug documented in dotnet/runtime #58581)

### The IgnoreInaccessible Problem

`EnumerationOptions.IgnoreInaccessible = true` has a documented bug (dotnet/runtime issue #58581): it silently swallows `UnauthorizedAccessException` for the **root directory** too, not just subdirectories. This means if the user somehow selects an inaccessible root, the scan produces zero results silently — no error surfaced.

**Do NOT use `IgnoreInaccessible = true` as the sole error-handling strategy.** Use manual recursion.

### Recommended Pattern: Manual Recursive Enumeration

```csharp
// ScanService.cs
public static class ScanService
{
    public static async Task ScanAsync(
        string rootPath,
        IProgress<ScanProgressReport>? progress,
        CancellationToken token)
    {
        await Task.Run(() => EnumerateRecursive(rootPath, progress, token), token);
    }

    private static void EnumerateRecursive(
        string path,
        IProgress<ScanProgressReport>? progress,
        CancellationToken token,
        ref int folderCount,
        ref long totalBytes,
        List<string> deniedPaths)
    {
        token.ThrowIfCancellationRequested();

        IEnumerable<string> subdirs;
        try
        {
            // Enumerate ONLY immediate children — do NOT use RecurseSubdirectories
            // because that prevents per-directory error handling
            subdirs = Directory.EnumerateDirectories(path);
        }
        catch (UnauthorizedAccessException)
        {
            deniedPaths.Add(path);
            return; // Skip this subtree, continue with siblings
        }
        catch (IOException)
        {
            // Device not ready, path too long on non-manifest builds, etc.
            deniedPaths.Add(path);
            return;
        }

        foreach (var subdir in subdirs)
        {
            token.ThrowIfCancellationRequested();

            long dirSize = 0;
            try
            {
                // Sum files in this directory only (not recursive — we handle recursion ourselves)
                dirSize = Directory
                    .EnumerateFiles(subdir, "*", new EnumerationOptions
                    {
                        IgnoreInaccessible = true, // Safe here: we only enumerate files in one dir
                        RecurseSubdirectories = false
                    })
                    .Sum(f =>
                    {
                        try { return new FileInfo(f).Length; }
                        catch { return 0L; }
                    });
            }
            catch (UnauthorizedAccessException)
            {
                deniedPaths.Add(subdir);
                continue;
            }

            folderCount++;
            totalBytes += dirSize;

            if (folderCount % 50 == 0)
            {
                progress?.Report(new ScanProgressReport(folderCount, totalBytes, subdir));
            }

            // Recurse into subdirectory
            EnumerateRecursive(subdir, progress, token, ref folderCount, ref totalBytes, deniedPaths);
        }
    }
}
```

**Why not `RecurseSubdirectories = true`?** The `EnumerationOptions.RecurseSubdirectories` flag combined with `IgnoreInaccessible` silently skips denied dirs — but you cannot collect which paths were denied for the UI indicator (SAFE-02 requirement). Manual recursion gives full control.

### Access-Denied Indicator Model

```csharp
// FolderNode.cs — the ViewModel node for the tree
public partial class FolderNode : ObservableObject
{
    public string Path { get; init; } = string.Empty;
    public string DisplayName => System.IO.Path.GetFileName(Path);

    [ObservableProperty]
    private bool _isAccessDenied;  // Shows warning indicator in tree

    [ObservableProperty]
    private bool _isProtected;     // SAFE-01: denylist match

    // IsProtected || IsAccessDenied → checkbox disabled, grayed out
    public bool IsSelectable => !IsProtected && !IsAccessDenied;
}
```

---

## 5. Denylist Pattern

**Confidence:** HIGH — Environment.GetFolderPath is documented API; path normalization pattern is standard Windows .NET practice

### Expanded Protected Paths at Startup

Always resolve paths at startup using `Environment.GetFolderPath` so the denylist works regardless of drive letter, username, or Windows installation path.

```csharp
// PathSafetyService.cs
public static class PathSafetyService
{
    // Resolved once at app startup — immutable thereafter
    private static readonly IReadOnlySet<string> ProtectedPaths = BuildDenylist();

    private static HashSet<string> BuildDenylist()
    {
        return new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Normalize(Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
                // → C:\Windows

            Normalize(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)),
                // → C:\Program Files

            Normalize(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)),
                // → C:\Program Files (x86)

            Normalize(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),
                // → C:\Users\[user]\AppData\Roaming (CONTEXT.md: "AppData" = Roaming)

            // Hardcoded fallbacks in case SpecialFolder returns empty (rare edge cases)
            Normalize(@"C:\Windows"),
            Normalize(@"C:\Program Files"),
            Normalize(@"C:\Program Files (x86)"),
        };
    }

    private static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        // GetFullPath resolves symlinks and canonicalizes separators
        // TrimEnd removes trailing backslash for consistent comparison
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
    }

    /// <summary>
    /// Returns true if this EXACT path is on the denylist.
    /// Protection is NOT recursive — subfolders of protected paths are still selectable.
    /// </summary>
    public static bool IsProtected(string path)
    {
        var normalized = Normalize(path);
        return ProtectedPaths.Contains(normalized);
    }
}
```

### Two-Layer Check Architecture

Per STATE.md: the denylist must be checked at TWO points:

**Layer 1 — Selection time:** When user tries to check a checkbox in the tree, `IsProtected` is evaluated. If true, the checkbox command is blocked. This is Phase 1 infrastructure; the command itself is wired in Phase 3.

**Layer 2 — Pre-deletion:** Immediately before any delete operation executes (Phase 3), all selected paths are re-validated against `PathSafetyService.IsProtected`. This guards against race conditions where the denylist could theoretically differ (unlikely, but required by design).

```csharp
// Pre-deletion guard (Phase 3 will call this)
public static IEnumerable<string> FilterSafePaths(IEnumerable<string> candidates)
{
    return candidates.Where(p => !IsProtected(p));
}
```

### Path Normalization Rules

| Scenario | Raw Input | Normalized |
|----------|-----------|------------|
| Trailing backslash | `C:\Windows\` | `C:\Windows` |
| Mixed case | `c:\windows` | compared with OrdinalIgnoreCase |
| Short name vs long | `C:\PROGRA~1` | GetFullPath resolves to `C:\Program Files` |
| Double separators | `C:\\Windows` | GetFullPath canonicalizes |

**AppData scope clarification:** `Environment.SpecialFolder.ApplicationData` resolves to `C:\Users\[user]\AppData\Roaming`. The CONTEXT.md decision says to protect "AppData" (the parent). The recommended approach: protect `AppData\Roaming` via SpecialFolder, AND add the parent `AppData` directory manually:

```csharp
// Add the AppData parent directory too
var appDataParent = Directory.GetParent(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))?.FullName;
if (appDataParent != null)
    set.Add(Normalize(appDataParent)); // → C:\Users\[user]\AppData
```

---

## 6. WPF Empty State Layout

**Confidence:** HIGH — verified XAML patterns from WPF documentation and wpf-tutorial.com

### MainWindow XAML Structure

The window uses a `DockPanel` as the root layout:
- `StatusBar` docked to `Bottom`
- Main content area fills remaining space
- Content area uses `Grid` for switching between empty state and tree view (Phase 2)

```xml
<!-- MainWindow.xaml -->
<Window x:Class="FolderClean.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:vm="clr-namespace:FolderClean.ViewModels"
        Title="FolderClean"
        Width="900" Height="620"
        WindowStartupLocation="CenterScreen"
        MinWidth="640" MinHeight="400">

    <Window.DataContext>
        <vm:MainViewModel />
    </Window.DataContext>

    <DockPanel>
        <!-- Status bar — always at the bottom -->
        <StatusBar DockPanel.Dock="Bottom">
            <StatusBarItem>
                <!-- Spinner: visible during initialization phase -->
                <ProgressBar Width="16" Height="16"
                             IsIndeterminate="True"
                             Visibility="{Binding IsSpinnerVisible,
                                 Converter={StaticResource BoolToVisibility}}" />
            </StatusBarItem>
            <StatusBarItem HorizontalContentAlignment="Stretch" HorizontalAlignment="Stretch">
                <TextBlock Text="{Binding StatusText}" />
            </StatusBarItem>
            <!-- Cancel button: only visible during scan -->
            <StatusBarItem>
                <Button Content="Cancel"
                        Command="{Binding StartScanCancelCommand}"
                        Visibility="{Binding IsScanning,
                            Converter={StaticResource BoolToVisibility}}" />
            </StatusBarItem>
        </StatusBar>

        <!-- Main content area -->
        <Grid>
            <!-- Empty state — visible when no scan has started -->
            <StackPanel VerticalAlignment="Center"
                        HorizontalAlignment="Center"
                        Visibility="{Binding IsEmptyState,
                            Converter={StaticResource BoolToVisibility}}">
                <TextBlock Text="Select a folder to scan and clean up"
                           FontSize="14"
                           Foreground="Gray"
                           HorizontalAlignment="Center"
                           Margin="0,0,0,16" />
                <Button Content="Browse folder..."
                        Command="{Binding BrowseFolderCommand}"
                        Padding="24,8"
                        HorizontalAlignment="Center" />
            </StackPanel>

            <!-- Tree view area — Phase 2 will populate this -->
            <!-- Hidden in Phase 1 but Grid cell is reserved -->
            <Grid Visibility="{Binding IsTreeVisible,
                      Converter={StaticResource BoolToVisibility}}">
                <!-- TreeView goes here in Phase 2 -->
            </Grid>
        </Grid>
    </DockPanel>
</Window>
```

### BooleanToVisibilityConverter

WPF includes `BooleanToVisibilityConverter` built-in. Register it in `App.xaml`:

```xml
<!-- App.xaml -->
<Application.Resources>
    <BooleanToVisibilityConverter x:Key="BoolToVisibility" />
</Application.Resources>
```

### ViewModel Properties for State Control

```csharp
public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreeVisible))]
    private bool _isEmptyState = true;  // Start in empty state

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isSpinnerVisible;

    [ObservableProperty]
    private string _statusText = string.Empty;

    public bool IsTreeVisible => !IsEmptyState;

    [RelayCommand]
    private void BrowseFolder()
    {
        // Phase 2 will open folder picker here
        // For now: wire command but leave body as stub
    }
}
```

### IsIndeterminate ProgressBar as Spinner

The built-in WPF `ProgressBar` with `IsIndeterminate="True"` shows a sliding animation. For a compact status bar spinner, use a small fixed-width ProgressBar:

```xml
<ProgressBar Width="80" Height="8"
             IsIndeterminate="True"
             Visibility="{Binding IsSpinnerVisible,
                 Converter={StaticResource BoolToVisibility}}" />
```

**Known issue:** dotnet/wpf issue #6264 documents that `IsIndeterminate = true` ProgressBars leak animation resources in some .NET versions. Mitigation: set `IsIndeterminate = false` (or `Visibility = Collapsed`) when the scan is not running. The ViewModel's `IsSpinnerVisible` binding handles this automatically.

---

## Implementation Recommendations

### For the Planner: Task Sequence

**Task 1 — Project scaffold**
1. Create WPF .NET 9 project with `dotnet new wpf -n FolderClean -f net9.0-windows`
2. Edit `.csproj` to add `<ApplicationManifest>app.manifest</ApplicationManifest>` and `CommunityToolkit.Mvvm 8.3.2` package reference
3. Create `app.manifest` with the exact content from Section 1 (longPathAware, asInvoker, Win10/11 GUID)
4. Verify build: `dotnet build`

**Task 2 — PathSafetyService (SAFE-01)**
1. Create `Services/PathSafetyService.cs` with `BuildDenylist()` and `IsProtected(string)` as shown in Section 5
2. Add AppData parent directory to the denylist (see AppData scope clarification in Section 5)
3. Write unit test: verify `C:\Windows` returns true, `C:\Windows\System32` returns false (protection is not recursive)
4. Write unit test: verify case-insensitive matching (`c:\windows` is protected)

**Task 3 — ScanService (SAFE-02, SCAN-04, SCAN-05)**
1. Create `Services/ScanService.cs` with manual recursive enumeration (Section 4 pattern)
2. Implement `ScanProgressReport` record
3. Verify: scan of a directory with inaccessible subdirs does not throw — denied paths collected into list

**Task 4 — MainViewModel (SCAN-04, SCAN-05)**
1. Create `ViewModels/MainViewModel.cs` inheriting `ObservableObject`
2. Add `[ObservableProperty]` fields: `StatusText`, `IsScanning`, `IsSpinnerVisible`, `IsEmptyState`
3. Add `[RelayCommand(IncludeCancelCommand = true)]` on `StartScanAsync`
4. Add `[RelayCommand]` stub on `BrowseFolder`
5. Implement `OnProgressReceived` with spinner-to-counter transition logic

**Task 5 — MainWindow XAML**
1. Replace default `MainWindow.xaml` with DockPanel + StatusBar structure (Section 6)
2. Register `BooleanToVisibilityConverter` in `App.xaml`
3. Set `DataContext` to `MainViewModel`
4. Verify: window opens in empty state (Browse button centered, status bar empty)

### Don't Hand-Roll

| Problem | Don't Build | Use Instead |
|---------|-------------|-------------|
| INotifyPropertyChanged boilerplate | Manual property setters with `OnPropertyChanged()` calls | `CommunityToolkit.Mvvm` `[ObservableProperty]` |
| ICommand implementation | Custom `DelegateCommand` or `RelayCommand` class | `CommunityToolkit.Mvvm` `[RelayCommand]` |
| UI thread marshaling | `Dispatcher.InvokeAsync` scattered through scan logic | `Progress<T>` + `IProgress<T>` pattern |
| Path string equality | `string.Equals(a, b, StringComparison.OrdinalIgnoreCase)` on raw strings | `Path.GetFullPath(...).TrimEnd(...)` then OrdinalIgnoreCase |
| Async cancellation | Manual `bool _cancelled` flag | `CancellationToken.ThrowIfCancellationRequested()` |

---

## Common Pitfalls

### Pitfall 1: Forgetting `net9.0-windows` TFM
**What goes wrong:** Using `net9.0` (no Windows suffix) causes WPF assemblies to be unavailable. Build error: "The type or namespace 'Window' could not be found."
**Prevention:** Always use `net9.0-windows` for WPF projects. The `-windows` suffix is not optional.

### Pitfall 2: Constructing Progress<T> Off the UI Thread
**What goes wrong:** If `Progress<T>` is constructed inside `Task.Run`, it captures no synchronization context. Callbacks run on thread pool threads — updating UI from these threads throws `InvalidOperationException`.
**Prevention:** Always construct `Progress<T>` before entering `Task.Run`, on the calling (UI) thread.

### Pitfall 3: Using RecurseSubdirectories with IgnoreInaccessible
**What goes wrong:** `EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }` silently skips denied directories and gives no way to collect which ones were denied. SAFE-02 requires a visible indicator for denied paths — this approach makes that impossible.
**Prevention:** Use manual per-directory recursion with `try/catch(UnauthorizedAccessException)` as shown in Section 4.

### Pitfall 4: Reporting Progress on Every File/Folder
**What goes wrong:** Calling `progress.Report(...)` on every enumerated item floods the UI message pump. For a tree with 100,000 folders, this creates 100,000 cross-thread marshaling operations, causing UI lag or apparent freezing.
**Prevention:** Report every 50 folders (or use a time-based throttle: report if >50ms since last report).

### Pitfall 5: NETSDK1022 Duplicate Items
**What goes wrong:** Explicitly adding `.xaml` or `.cs` files to the `.csproj` in SDK-style projects causes build errors because the SDK already includes them globally.
**Prevention:** Never manually list source files in an SDK-style `.csproj`. Let the SDK auto-include everything.

### Pitfall 6: Denylist Protecting Full Subtree
**What goes wrong:** Checking if `path.StartsWith(protectedRoot)` blocks subfolders inside protected directories. The CONTEXT.md decision explicitly says only the exact path is protected — subfolders are selectable.
**Prevention:** Use exact equality (`ProtectedPaths.Contains(normalized)`) not `StartsWith`. Section 5 shows the correct implementation.

### Pitfall 7: Stale CancellationTokenSource After Cancel
**What goes wrong:** Reusing a cancelled `CancellationTokenSource` for the next scan results in an immediately-cancelled token.
**Prevention:** Always create a `new CancellationTokenSource()` at the start of each scan. Dispose the previous one in the `finally` block. CommunityToolkit.Mvvm's `[RelayCommand(IncludeCancelCommand = true)]` handles this automatically.

---

## State of the Art

| Old Approach | Current Approach | Impact |
|--------------|------------------|--------|
| BackgroundWorker | Task/async + CancellationToken | Better composition, proper cancellation |
| Manual INotifyPropertyChanged | CommunityToolkit.Mvvm source generators | Eliminates boilerplate, compile-time verified |
| Dispatcher.InvokeAsync in scan logic | IProgress<T> + Progress<T> | Decouples scan from UI; testable |
| Directory.GetDirectories with SearchOption.AllDirectories | Manual per-directory EnumerateDirectories with try/catch | Per-directory error handling, denied path collection |
| Old-style .csproj (non-SDK) | SDK-style `<UseWPF>true</UseWPF>` | Simpler, CLI-compatible, minimal file listing |

**Deprecated/outdated:**
- `BackgroundWorker`: Still works but has no async/await integration — replaced by `Task` + `CancellationToken`
- `Directory.GetDirectories` (non-enumerate): Allocates full array upfront — use `Directory.EnumerateDirectories` for streaming
- Non-SDK `.csproj` format (VS-style with `<Compile Include>` for every file): Replaced by SDK-style in all new .NET 5+ projects

---

## Sources

### Primary (HIGH confidence)
- Microsoft Learn — `EnumerationOptions.IgnoreInaccessible`: https://learn.microsoft.com/en-us/dotnet/api/system.io.enumerationoptions.ignoreinaccessible?view=net-9.0
- Microsoft Learn — `Directory.EnumerateDirectories`: https://learn.microsoft.com/en-us/dotnet/api/system.io.directory.enumeratedirectories?view=net-9.0
- Microsoft Learn — CommunityToolkit.Mvvm `ObservableProperty`: https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/observableproperty
- Microsoft Learn — CommunityToolkit.Mvvm `RelayCommand`: https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/relaycommand
- Microsoft Learn — Target frameworks in SDK-style projects: https://learn.microsoft.com/en-us/dotnet/standard/frameworks
- Microsoft WPF-Samples — app.manifest: https://github.com/microsoft/WPF-Samples/blob/main/PerMonitorDPI/ImageScaling/app.manifest
- Microsoft Learn — Application manifests (Win32): https://learn.microsoft.com/en-us/windows/win32/sbscs/application-manifests

### Secondary (MEDIUM confidence)
- .NET Blog — "Async in 4.5: Enabling Progress and Cancellation": https://devblogs.microsoft.com/dotnet/async-in-4-5-enabling-progress-and-cancellation-in-async-apis/
- .NET Blog — CommunityToolkit 8.4 announcement: https://devblogs.microsoft.com/dotnet/announcing-the-dotnet-community-toolkit-840/
- WPF Tutorial — ProgressBar control: https://wpf-tutorial.com/misc-controls/the-progressbar-control/
- w3tutorials.net — Async WPF tasks with IProgress: https://www.w3tutorials.net/blog/how-to-run-and-interact-with-an-async-task-from-a-wpf-gui/

### Tertiary (LOW confidence — flagged)
- dotnet/runtime issue #58581 — IgnoreInaccessible suppresses root errors (GitHub issue, not official doc, but content is technically precise): https://github.com/dotnet/runtime/issues/58581
- dotnet/wpf issue #6264 — IsIndeterminate animation leak: https://github.com/dotnet/wpf/issues/6264

---

## Metadata

**Confidence breakdown:**
- WPF + .NET 9 project scaffold: HIGH — official SDK docs are unambiguous
- Async scan engine (Task.Run + IProgress<T>): HIGH — verified against official .NET async docs
- CommunityToolkit.Mvvm patterns: HIGH — verified against official Microsoft Learn docs for v8.3/8.4
- Directory enumeration / error handling: HIGH for pattern correctness; MEDIUM for IgnoreInaccessible edge case (documented bug)
- Denylist / path normalization: HIGH — Path.GetFullPath and Environment.GetFolderPath are stable, well-documented APIs
- WPF XAML layout patterns: HIGH — StatusBar, BooleanToVisibilityConverter, DockPanel are core WPF controls unchanged since .NET Core 3.0

**Research date:** 2026-02-24
**Valid until:** 2026-09-01 (stable APIs — WPF core and System.IO are not fast-moving; CommunityToolkit.Mvvm follows semantic versioning)
