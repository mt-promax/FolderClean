# Phase 5: Theming & Session - Research

**Researched:** 2026-02-28
**Domain:** WPF .NET 9 theming (light/dark), Windows system theme detection, user preference persistence, session continuity
**Confidence:** HIGH (stack and patterns), MEDIUM (ThemeMode API stability caveat noted)

---

<phase_requirements>
## Phase Requirements

| ID | Description | Research Support |
|----|-------------|-----------------|
| THEME-01 | App automatically applies light or dark theme matching the Windows system setting on launch | Registry read `AppsUseLightTheme` at startup OR `ThemeMode="System"` via WPF .NET 9 |
| THEME-02 | User can override via in-app toggle cycling System → Light → Dark; UI redraws immediately | `Application.Current.ThemeMode` set in code + ResourceDictionary swap triggered immediately |
| THEME-03 | User's theme override persists across restarts | `AppSettings` model serialized to JSON in `LocalApplicationData` on exit, loaded on startup |
| SESS-01 | App remembers last browsed root folder path across restarts | `AppSettings.LastPath` persisted to same JSON file on `OnExit` |
| SESS-02 | On next launch, app auto-starts a scan of the remembered root path | `OnStartup` reads saved path, calls `MainViewModel.StartScanAsync(path)` after window shows |
</phase_requirements>

---

## Summary

This phase adds two independent capabilities: (1) light/dark theming with Windows system-follow and user override, and (2) last-path session restoration. Both capabilities are delivered together because they share the same settings persistence mechanism (a JSON file in `LocalApplicationData`).

WPF .NET 9 ships a built-in `ThemeMode` property with values `System`, `Light`, `Dark`, and `None`. Setting `ThemeMode="System"` on the `Application` element in XAML is the correct entry point for THEME-01. However, setting `ThemeMode` at runtime in C# code is marked `[Experimental]` in .NET 9 and generates compiler error WPF0001 — suppression with `#pragma warning disable WPF0001` is required. The Fluent theme also has known instability when the Windows system theme changes while the app is running (a threading bug: "calling thread cannot access this object because a different thread owns it"), and it does not work on Windows 10 without .NET 9.0.2 or later. However, the project already confirmed it targets Windows 11 via its app.manifest, so the Windows 10 issue is not a concern.

The critical complication is that `MainWindow.xaml` contains hardcoded hex colors (`#F5F5F5`, `#DDDDDD`, `#EBF3FF`, `#888888`, `#666666`, `#AAAAAA`, `#E8F0FE`, `#1A5BB5`, `#C8D8F0`, `#F0F0F0`) and hardcoded `Background`/`Foreground` inline. These do not participate in the Fluent theme's `DynamicResource` color system. They must be replaced with named `DynamicResource` keys (defined in light and dark theme ResourceDictionary files) for the theme to visually update. This is the largest unit of work in the phase.

**Primary recommendation:** Use WPF .NET 9 `ThemeMode` API for system-theme detection and theme application. Replace all hardcoded colors in MainWindow.xaml with `DynamicResource` keys backed by `Themes/Light.xaml` and `Themes/Dark.xaml` ResourceDictionaries. Persist theme preference and last path in a JSON file via `System.Text.Json` in `LocalApplicationData`.

---

## Standard Stack

### Core

| Library | Version | Purpose | Why Standard |
|---------|---------|---------|--------------|
| WPF .NET 9 `ThemeMode` | Built-in (.NET 9) | System/Light/Dark theme switching | Zero dependencies; built into the framework; handles title bar darkness via DWM automatically |
| `PresentationFramework.Fluent` | Built-in (.NET 9) | Fluent design language controls | Included in .NET 9 WPF; no NuGet package needed |
| `System.Text.Json` | Built-in (.NET 9) | JSON serialization for settings | Built into .NET 9; no extra dependency; replaces obsolete `Properties.Settings` |
| `Microsoft.Win32.Registry` | Built-in (Windows) | Read `AppsUseLightTheme` as fallback | Zero dependencies; direct registry access |

### Supporting

| Library | Version | Purpose | When to Use |
|---------|---------|---------|-------------|
| `System.Windows.Interop.WindowInteropHelper` | Built-in WPF | Get HWND for DWM calls | Only needed if title bar dark mode requires explicit `DwmSetWindowAttribute` call — `ThemeMode` handles this automatically when using Fluent |
| `dwmapi.dll` (P/Invoke) | OS | Set title bar dark mode | Only if NOT using `ThemeMode` — `ThemeMode` handles the title bar automatically |

### Alternatives Considered

| Instead of | Could Use | Tradeoff |
|------------|-----------|----------|
| WPF .NET 9 `ThemeMode` | Manual `ResourceDictionary` swap + registry read | More control, no experimental API; costs ~150 lines more boilerplate; does not handle title bar dark mode without P/Invoke |
| `System.Text.Json` | `Properties.Settings` / `app.config` | `Properties.Settings` is legacy and not recommended for .NET Core+ WPF; JSON approach is cross-platform and human-readable |
| `System.Text.Json` | Newtonsoft.Json | Newtonsoft is a dependency; `System.Text.Json` is built-in and sufficient for a simple settings record |

**Installation:**
No new NuGet packages required. All components are built into .NET 9 WPF.

---

## Architecture Patterns

### Recommended Project Structure

```
FolderClean/
├── Services/
│   └── SettingsService.cs       # Load/save AppSettings JSON
├── Models/
│   └── AppSettings.cs           # Settings DTO (ThemePreference, LastPath)
├── Themes/
│   ├── Light.xaml               # Light color ResourceDictionary
│   └── Dark.xaml                # Dark color ResourceDictionary
├── App.xaml                     # ThemeMode attribute; merged Themes/Light.xaml or Dark.xaml
├── App.xaml.cs                  # OnStartup (load settings, apply theme, trigger auto-scan)
│                                #   OnExit (save settings)
└── MainWindow.xaml              # Replace all hardcoded colors with DynamicResource keys
```

### Pattern 1: ThemeMode XAML Declaration

**What:** Set `ThemeMode` in `App.xaml` to opt into Fluent styling. This is a XAML-level property that does not require `#pragma` suppression.
**When to use:** Always — this is the entry point for all theming.

```xml
<!-- Source: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90 -->
<Application x:Class="FolderClean.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             StartupUri="MainWindow.xaml"
             ThemeMode="System">
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <!-- Custom color tokens for hardcoded-color replacement -->
                <ResourceDictionary Source="Themes/Light.xaml"/>
                <!-- NOTE: This starting dictionary is overridden at runtime -->
            </ResourceDictionary.MergedDictionaries>
        </ResourceDictionary>
    </Application.Resources>
</Application>
```

### Pattern 2: Runtime ThemeMode Change (Experimental API)

**What:** Change `ThemeMode` in code at runtime when user clicks the toggle button. Requires `#pragma warning disable WPF0001`.
**When to use:** Responding to the in-app theme toggle (THEME-02).

```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90
// Source: https://www.thomasclaudiushuber.com/2025/02/21/wpf-in-net-9-0-windows-11-theming/

// In a ThemeService or directly in App.xaml.cs:
#pragma warning disable WPF0001
Application.Current.ThemeMode = ThemeMode.Light;  // or Dark, System
#pragma warning restore WPF0001
```

The `#pragma` must wrap every usage site OR suppress project-wide via `<NoWarn>$(NoWarn);WPF0001</NoWarn>` in the `.csproj`. Project-wide suppression is cleaner given the theming feature touches multiple call sites.

### Pattern 3: Custom Color ResourceDictionaries

**What:** Define semantic color tokens in separate `Themes/Light.xaml` and `Themes/Dark.xaml` files. MainWindow references them via `{DynamicResource}`.
**When to use:** Always — this is what makes hardcoded colors theme-aware.

```xml
<!-- Themes/Light.xaml -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <SolidColorBrush x:Key="ToolbarBackgroundBrush" Color="#F5F5F5"/>
    <SolidColorBrush x:Key="BorderBrush" Color="#DDDDDD"/>
    <SolidColorBrush x:Key="SelectionBarBackgroundBrush" Color="#EBF3FF"/>
    <SolidColorBrush x:Key="SelectionBarBorderBrush" Color="#C8D8F0"/>
    <SolidColorBrush x:Key="SelectionBarForegroundBrush" Color="#1A5BB5"/>
    <SolidColorBrush x:Key="ColumnHeaderBackgroundBrush" Color="#F0F0F0"/>
    <SolidColorBrush x:Key="EmptyStateForegroundBrush" Color="#888888"/>
    <SolidColorBrush x:Key="ExpandArrowForegroundBrush" Color="#666666"/>
    <SolidColorBrush x:Key="DisabledForegroundBrush" Color="#AAAAAA"/>
    <SolidColorBrush x:Key="HoverBackgroundBrush" Color="#E8F0FE"/>
</ResourceDictionary>
```

```xml
<!-- Themes/Dark.xaml -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <SolidColorBrush x:Key="ToolbarBackgroundBrush" Color="#2D2D2D"/>
    <SolidColorBrush x:Key="BorderBrush" Color="#555555"/>
    <SolidColorBrush x:Key="SelectionBarBackgroundBrush" Color="#1A2B45"/>
    <SolidColorBrush x:Key="SelectionBarBorderBrush" Color="#2A4080"/>
    <SolidColorBrush x:Key="SelectionBarForegroundBrush" Color="#6BA0E0"/>
    <SolidColorBrush x:Key="ColumnHeaderBackgroundBrush" Color="#252525"/>
    <SolidColorBrush x:Key="EmptyStateForegroundBrush" Color="#999999"/>
    <SolidColorBrush x:Key="ExpandArrowForegroundBrush" Color="#AAAAAA"/>
    <SolidColorBrush x:Key="DisabledForegroundBrush" Color="#666666"/>
    <SolidColorBrush x:Key="HoverBackgroundBrush" Color="#1E3A5A"/>
</ResourceDictionary>
```

The `MainWindow.xaml` replacements follow this pattern:
```xml
<!-- Before: hardcoded -->
<Border Background="#F5F5F5" BorderBrush="#DDDDDD">

<!-- After: theme-aware -->
<Border Background="{DynamicResource ToolbarBackgroundBrush}"
        BorderBrush="{DynamicResource BorderBrush}">
```

### Pattern 4: Runtime ResourceDictionary Swap

**What:** When `ThemeMode` changes, swap the custom color ResourceDictionary to match. The Fluent framework handles its own color tokens; this swap handles the app's custom tokens.
**When to use:** In `ThemeService.ApplyTheme()` called after setting `ThemeMode`.

```csharp
// Source: https://www.markodevcic.com/post/Changing_WPF_themes_dynamically/
public static void ApplyCustomTheme(ThemePreference preference, bool isSystemDark)
{
    bool useDark = preference switch
    {
        ThemePreference.Dark => true,
        ThemePreference.Light => false,
        _ => isSystemDark   // System: follow Windows setting
    };

    var uri = new Uri($"Themes/{(useDark ? "Dark" : "Light")}.xaml", UriKind.Relative);
    var dict = Application.Current.Resources.MergedDictionaries;

    // Replace only our custom theme entry — do not Clear() which would break other merged dicts
    var existing = dict.FirstOrDefault(d => d.Source?.OriginalString.Contains("Themes/") == true);
    if (existing != null) dict.Remove(existing);
    dict.Add(new ResourceDictionary { Source = uri });
}
```

**CRITICAL:** Never call `Application.Current.Resources.MergedDictionaries.Clear()` if App.xaml has other merged dictionaries (e.g., converters). Use targeted replace instead.

### Pattern 5: Settings Model and Service

**What:** Plain C# record + static service for JSON persistence to `LocalApplicationData`.
**When to use:** On app startup (load) and exit (save). Also on theme toggle (update + save).

```csharp
// Source: https://www.codestudy.net/blog/equivalent-to-usersettings-applicationsettings-in-wpf-for-newer-net-versions/

// Models/AppSettings.cs
public sealed class AppSettings
{
    public ThemePreference ThemePreference { get; set; } = ThemePreference.System;
    public string? LastPath { get; set; }
}

public enum ThemePreference { System, Light, Dark }

// Services/SettingsService.cs
public static class SettingsService
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FolderClean", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                var json = File.ReadAllText(_path);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { /* corrupt file — return defaults */ }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(settings,
            new JsonSerializerOptions { WriteIndented = true }));
    }
}
```

### Pattern 6: Session Restore (SESS-01, SESS-02)

**What:** Load saved path on startup; trigger a scan without user interaction.
**When to use:** In `App.OnStartup` after the main window is shown.

```csharp
// App.xaml.cs
public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        Settings = SettingsService.Load();

        // Apply theme before window shows
        ApplyTheme(Settings.ThemePreference);

        base.OnStartup(e);  // This shows MainWindow

        // Auto-scan last path (SESS-02) — after window is visible
        if (!string.IsNullOrEmpty(Settings.LastPath)
            && Directory.Exists(Settings.LastPath))
        {
            if (MainWindow.DataContext is MainViewModel vm)
                vm.StartScanFromPath(Settings.LastPath);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SettingsService.Save(Settings);
        base.OnExit(e);
    }
}
```

The `MainViewModel` needs a new public method `StartScanFromPath(string path)` (or the existing scan logic can be extracted into a shared method reachable from both `BrowseFolderCommand` and `App.OnStartup`).

### Pattern 7: System Theme Detection (Fallback)

**What:** Read Windows registry for `AppsUseLightTheme` to determine current system theme when `ThemeMode = System` is not used, or to initialize the toggle state in the ViewModel.
**When to use:** To initialize `MainViewModel.CurrentThemeMode` display state on app startup.

```csharp
// Source: https://www.meziantou.net/detecting-dark-and-light-themes-in-a-wpf-application.htm
public static bool IsSystemDarkMode()
{
    using var key = Registry.CurrentUser.OpenSubKey(
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
    var value = key?.GetValue("AppsUseLightTheme");
    return value is int i && i == 0;  // 0 = dark; >0 = light
}
```

### Pattern 8: Theme Toggle Button in MainWindow

**What:** A toggle button in the toolbar cycling System → Light → Dark → System.
**When to use:** THEME-02 — the in-app override toggle.

The toggle label should show the current mode. Bind to a `CurrentThemeLabel` property on `MainViewModel`. The command cycles the `ThemePreference` enum and calls `App.Current`'s theme-apply method.

```csharp
// In MainViewModel — new command
[RelayCommand]
private void CycleTheme()
{
    App.Settings.ThemePreference = App.Settings.ThemePreference switch
    {
        ThemePreference.System => ThemePreference.Light,
        ThemePreference.Light  => ThemePreference.Dark,
        ThemePreference.Dark   => ThemePreference.System,
        _                      => ThemePreference.System
    };
    ThemeService.Apply(App.Settings.ThemePreference);
    SettingsService.Save(App.Settings);  // persist immediately on toggle
    OnPropertyChanged(nameof(CurrentThemeLabel));
}

public string CurrentThemeLabel => App.Settings.ThemePreference.ToString();
```

### Anti-Patterns to Avoid

- **`StaticResource` for color tokens:** Colors defined in `Themes/Light.xaml` and referenced as `{StaticResource}` will NOT update when the dictionary is swapped. Use `{DynamicResource}` exclusively for any color that must respond to theme changes.
- **`MergedDictionaries.Clear()`:** Calling `Clear()` removes ALL merged dictionaries including converters and other app-wide resources. Remove only the specific theme entry by matching on the Source URI.
- **Setting `ThemeMode` in XAML after startup:** `ThemeMode` set in XAML applies before any window is shown. Overriding it at runtime requires code-behind with `#pragma WPF0001`. Don't try to bind it via XAML data binding — the property does not support binding.
- **Saving `LastPath` on every navigation:** Save only on app exit (`OnExit`). Saving on every folder browse creates unnecessary I/O. The path is already held in memory in `_currentPath`.
- **Calling `StartScanFromPath` before `MainWindow` exists:** The `base.OnStartup(e)` call shows the window. The scan trigger must come AFTER that call.
- **Ignoring `Directory.Exists` check:** The last path may have been deleted since the previous session. Always verify the directory exists before triggering an auto-scan.

---

## Don't Hand-Roll

| Problem | Don't Build | Use Instead | Why |
|---------|-------------|-------------|-----|
| System theme detection | Custom WMI query or `HwndSource` WM_SETTINGCHANGE hook | `ThemeMode="System"` (WPF .NET 9) | Framework handles it; includes title bar dark mode automatically |
| Settings persistence | Custom XML parser, INI file, registry writes | `System.Text.Json` + `LocalApplicationData` | JSON is human-readable, portable, and built into .NET 9 |
| Dark title bar | Manual `DwmSetWindowAttribute` P/Invoke | `ThemeMode` (WPF .NET 9) | `ThemeMode` handles the title bar automatically when Fluent is active |
| Theme change notification | `SystemEvents.UserPreferenceChanging` event subscription | `ThemeMode="System"` | Framework handles live OS theme changes automatically |

**Key insight:** WPF .NET 9's `ThemeMode` property eliminates ~80% of the boilerplate that was required for dark mode in earlier WPF versions. The main remaining work is replacing hardcoded colors with `DynamicResource` keys.

---

## Common Pitfalls

### Pitfall 1: Hardcoded Colors Won't Respond to ThemeMode

**What goes wrong:** The app's Fluent-themed standard controls (Button, TreeView, etc.) go dark, but custom elements (toolbar border `#F5F5F5`, selection bar `#EBF3FF`, column header `#F0F0F0`, hover `#E8F0FE`) remain light — the UI looks broken/half-themed.
**Why it happens:** `ThemeMode` only affects WPF's built-in control styles. Custom hardcoded hex colors are invisible to the theme system.
**How to avoid:** Replace ALL hardcoded color hex values in `MainWindow.xaml` with `{DynamicResource [KeyName]}`. Define the key in both `Themes/Light.xaml` and `Themes/Dark.xaml`.
**Warning signs:** After enabling `ThemeMode`, buttons and tree rows look dark but toolbar and headers remain bright white.

### Pitfall 2: ThemeMode Runtime Change Crashes on System Theme Switch

**What goes wrong:** App crashes with `InvalidOperationException: "The calling thread cannot access this object because a different thread owns it"` when user changes Windows system theme while the app is running.
**Why it happens:** A known threading bug in WPF .NET 9 `ThemeManager.OnSystemThemeChanged()` — it doesn't dispatch back to the UI thread. GitHub issue #9906 was still unresolved as of research date.
**How to avoid:** Monitor the issue. Mitigation: if the crash is observed in testing, subscribe to `SystemEvents.UserPreferenceChanged` in a try/catch and call `Application.Current.Dispatcher.Invoke` explicitly. Consider this a known fragility to document in VERIFICATION.md.
**Warning signs:** App crashes silently when toggling Windows dark/light mode in Settings while FolderClean is open.

### Pitfall 3: MergedDictionaries.Clear() Removes Converters

**What goes wrong:** After applying a theme, `BoolToVisibility` and `InverseBoolToVisibility` converters (defined in App.xaml) disappear, causing `XamlParseException: Resource 'BoolToVisibility' not found`.
**Why it happens:** Calling `MergedDictionaries.Clear()` removes ALL merged dictionaries.
**How to avoid:** Use targeted removal — search for the existing theme dictionary by URI, remove only that one, then add the new one. Never call `Clear()`.

### Pitfall 4: StartScanFromPath Called Before Window Is Ready

**What goes wrong:** App crashes with `NullReferenceException` during auto-scan at startup because `MainWindow.DataContext` is not yet set.
**Why it happens:** `OnStartup` fires before `InitializeComponent()` in `MainWindow` runs. `DataContext` is set inside `InitializeComponent`.
**How to avoid:** Place the session-restore scan trigger AFTER `base.OnStartup(e)`, and optionally defer to `Dispatcher.BeginInvoke` with `DispatcherPriority.Loaded` to ensure the window has rendered.

### Pitfall 5: LastPath Saved to Roaming AppData

**What goes wrong:** Settings file appears in `C:\Users\user\AppData\Roaming\FolderClean\settings.json` on machine A, then breaks on machine B (roaming profile) because the path doesn't exist.
**Why it happens:** Using `Environment.SpecialFolder.ApplicationData` (Roaming) instead of `LocalApplicationData`.
**How to avoid:** Use `Environment.SpecialFolder.LocalApplicationData` — local to each machine, not synced across profiles.

### Pitfall 6: ThemeMode Binding via XAML Data Binding

**What goes wrong:** Attempting `ThemeMode="{Binding ThemePreference}"` in XAML does not work — the property is not a DependencyProperty and does not support XAML data binding.
**Why it happens:** `ThemeMode` is a struct property on `Application`/`Window`, not a DependencyProperty.
**How to avoid:** Set `ThemeMode` imperatively in code-behind (`App.xaml.cs`) rather than via data binding.

---

## Code Examples

### Detect System Dark Mode (Registry)

```csharp
// Source: https://www.meziantou.net/detecting-dark-and-light-themes-in-a-wpf-application.htm
// Returns true if Windows is currently in dark mode.
public static bool IsSystemDarkMode()
{
    using var key = Registry.CurrentUser.OpenSubKey(
        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
    var value = key?.GetValue("AppsUseLightTheme");
    return value is int i && i == 0;
}
```

### Apply ThemeMode in Code (Experimental)

```csharp
// Source: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90
#pragma warning disable WPF0001
Application.Current.ThemeMode = ThemeMode.System;  // or Light, Dark
#pragma warning restore WPF0001
```

### Complete SettingsService

```csharp
// Source pattern: https://www.codestudy.net/blog/equivalent-to-usersettings-applicationsettings-in-wpf-for-newer-net-versions/
public static class SettingsService
{
    private static readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FolderClean", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path))
                       ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path,
            JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
    }
}
```

### Session Restore Trigger in OnStartup

```csharp
// After base.OnStartup (window is shown), trigger scan if last path exists.
protected override void OnStartup(StartupEventArgs e)
{
    Settings = SettingsService.Load();
    ApplyTheme(Settings.ThemePreference);
    base.OnStartup(e);  // MainWindow shown here

    // Defer to ensure MainWindow.DataContext is initialized
    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
    {
        if (!string.IsNullOrEmpty(Settings.LastPath)
            && Directory.Exists(Settings.LastPath)
            && MainWindow?.DataContext is MainViewModel vm)
        {
            vm.StartScanFromPath(Settings.LastPath);
        }
    });
}
```

### DWM Title Bar (Only if not using ThemeMode)

```csharp
// Source: https://codingguides.quinnscomputing.com/2022/05/how-to-enable-dark-title-bar-in-windows.html
// Only needed if NOT using ThemeMode — ThemeMode handles this automatically.
[DllImport("dwmapi.dll", PreserveSig = true)]
static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref bool attrValue, int attrSize);

// Call from SourceInitialized event (not constructor — handle not yet created):
private void Window_SourceInitialized(object sender, EventArgs e)
{
    var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
    var useDark = true;
    DwmSetWindowAttribute(handle, 20, ref useDark, Marshal.SizeOf(useDark));
}
```

---

## State of the Art

| Old Approach | Current Approach | When Changed | Impact |
|--------------|------------------|--------------|--------|
| `Properties.Settings` / `app.config` | `System.Text.Json` + `LocalApplicationData` | .NET Core 3.0+ | No designer support needed; fully explicit |
| Manual WM_SETTINGCHANGE hook | `ThemeMode="System"` | .NET 9 (2024) | Framework handles live OS theme tracking |
| Manual `DwmSetWindowAttribute` P/Invoke for title bar | `ThemeMode` | .NET 9 (2024) | Zero boilerplate for title bar dark mode |
| `SystemEvents.UserPreferenceChanged` subscription | `ThemeMode="System"` | .NET 9 (2024) | Automatic; no subscription management |
| Custom Aero2 theme overrides | Fluent ResourceDictionary + `ThemeMode` | .NET 9 (2024) | Modern Windows 11 aesthetic built in |

**Deprecated/outdated:**
- `Properties.Settings` / `ApplicationSettingsBase`: The designer in SDK-style projects does not generate the needed `Settings.Designer.cs` reliably; use JSON instead.
- `BinaryFormatter`: Removed from .NET 9; no serialization code in this phase should use it.
- Manual `DwmSetWindowAttribute` for title bar: Redundant when `ThemeMode` is active.

---

## Open Questions

1. **ThemeMode experimental API stability**
   - What we know: Marked `[Experimental]` in .NET 9; WPF team explicitly warns against production use for `ThemeMode` set in code. The XAML-level `ThemeMode` attribute (not code-behind) is production-safe.
   - What's unclear: Whether the threading crash on system theme change (issue #9906) is fixed in any .NET 9 patch release (9.0.1, 9.0.2).
   - Recommendation: Use `ThemeMode` in XAML for static/startup application. Apply the `#pragma` suppression for runtime changes. Document the potential crash in VERIFICATION.md as a known limitation. If the crash is observed, implement a try/catch guard and consider locking out the "System" auto-follow option while app is running (startup-only detection).

2. **Degree of dark palette customization needed**
   - What we know: The existing UI has ~10 hardcoded color values. The dark equivalents can be tuned later.
   - What's unclear: Exact dark palette values are a UX judgment call, not a research question.
   - Recommendation: Use functional dark values (readable contrast ratios) as the initial implementation. The exact hues are adjustable at implementation time.

3. **`StartScanFromPath` exposure in MainViewModel**
   - What we know: `BrowseFolderCommand` currently combines the dialog + scan. A path-only entry point is needed for session restore.
   - What's unclear: Whether to extract a shared `StartScanAsync(string path)` method or add a new public `StartScanFromPath` wrapper.
   - Recommendation: Extract the scan body from `BrowseFolderCommand` into a private `StartScanAsync(string path)` method. Call it from both `BrowseFolderCommand` (after dialog) and a new public `StartScanFromPath(string path)` method.

---

## Sources

### Primary (HIGH confidence)

- [https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net90) — ThemeMode API, Fluent theme, SystemColors accent color, code examples (official Microsoft docs, updated 2026-02-10)
- [https://www.meziantou.net/detecting-dark-and-light-themes-in-a-wpf-application.htm](https://www.meziantou.net/detecting-dark-and-light-themes-in-a-wpf-application.htm) — Registry key `AppsUseLightTheme`, WM_SETTINGCHANGE hook, code examples
- [https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes) — DWMWA_USE_IMMERSIVE_DARK_MODE (value 20), P/Invoke signature, official Microsoft Win32 docs

### Secondary (MEDIUM confidence)

- [https://www.thomasclaudiushuber.com/2025/02/21/wpf-in-net-9-0-windows-11-theming/](https://www.thomasclaudiushuber.com/2025/02/21/wpf-in-net-9-0-windows-11-theming/) — ThemeMode runtime pattern with #pragma, Fluent resource dictionary URI
- [https://www.codestudy.net/blog/equivalent-to-usersettings-applicationsettings-in-wpf-for-newer-net-versions/](https://www.codestudy.net/blog/equivalent-to-usersettings-applicationsettings-in-wpf-for-newer-net-versions/) — JSON settings pattern with LocalApplicationData, code example
- [https://www.markodevcic.com/post/Changing_WPF_themes_dynamically/](https://www.markodevcic.com/post/Changing_WPF_themes_dynamically/) — MergedDictionaries swap pattern, DynamicResource requirement
- [https://codingguides.quinnscomputing.com/2022/05/how-to-enable-dark-title-bar-in-windows.html](https://codingguides.quinnscomputing.com/2022/05/how-to-enable-dark-title-bar-in-windows.html) — DwmSetWindowAttribute P/Invoke, WindowInteropHelper pattern

### Tertiary (LOW confidence — flag for validation)

- [https://github.com/dotnet/wpf/issues/9906](https://github.com/dotnet/wpf/issues/9906) — ThemeMode threading crash on system theme change; status "In Progress" as of research date; needs re-check at implementation time
- [https://github.com/dotnet/wpf/issues/10096](https://github.com/dotnet/wpf/issues/10096) — Fluent theme Windows 10 issue; fixed in .NET 9.0.2 per GitHub (relevant only if Windows 10 support is ever added)
- [https://github.com/dotnet/wpf/discussions/10072](https://github.com/dotnet/wpf/discussions/10072) — Community assessment of Fluent theme production readiness (WPF team: "work in progress")

---

## Metadata

**Confidence breakdown:**
- Standard stack: HIGH — ThemeMode, System.Text.Json, and registry access are all documented official APIs
- Architecture: HIGH — ResourceDictionary swap pattern is well-established; settings persistence pattern is standard .NET Core
- Pitfalls: HIGH — hardcoded color issue and MergedDictionaries.Clear() pitfall are concrete and verifiable; threading crash is a known filed bug
- ThemeMode stability: MEDIUM — API is marked experimental; threading crash unresolved; safe mitigation patterns documented

**Research date:** 2026-02-28
**Valid until:** 2026-03-28 (ThemeMode is fast-moving; check issue #9906 at implementation time)
