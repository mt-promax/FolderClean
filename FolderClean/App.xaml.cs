using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using FolderClean.Models;
using FolderClean.Services;
using FolderClean.ViewModels;

namespace FolderClean;

public partial class App : Application
{
    /// <summary>
    /// Application-wide settings loaded on startup, saved on exit.
    /// MainViewModel reads/writes ThemePreference via CycleThemeCommand.
    /// App.OnStartup reads LastPath for session restore.
    /// </summary>
    public static AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        Settings = SettingsService.Load();

        // Apply saved theme BEFORE base.OnStartup() so window appears with correct palette
        ThemeService.Apply(Settings.ThemePreference);

        base.OnStartup(e);  // Shows MainWindow; DataContext (MainViewModel) is initialized here

        // Session restore (SESS-02): auto-scan last path after window is fully loaded
        // Dispatcher.BeginInvoke with DispatcherPriority.Loaded ensures MainWindow.DataContext
        // is set (InitializeComponent has run) before we touch the ViewModel.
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

    protected override void OnExit(ExitEventArgs e)
    {
        SettingsService.Save(Settings);
        base.OnExit(e);
    }
}

/// <summary>
/// Converts bool to Visibility with inverse logic: true → Collapsed, false → Visible.
/// Used for elements that should be hidden when IsDeleting=true (e.g. delete buttons
/// that are replaced by a Cancel delete button while deletion is running).
/// </summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
