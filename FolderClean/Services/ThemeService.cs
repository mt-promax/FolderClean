using System;
using System.Linq;
using System.Windows;
using FolderClean.Models;
using Microsoft.Win32;

namespace FolderClean.Services;

public static class ThemeService
{
#pragma warning disable WPF0001
    public static void Apply(ThemePreference preference)
    {
        bool useDark = preference switch
        {
            ThemePreference.Dark  => true,
            ThemePreference.Light => false,
            _                     => IsSystemDarkMode()
        };

        // Set WPF .NET 9 ThemeMode (handles Fluent controls + title bar automatically)
        Application.Current.ThemeMode = useDark ? ThemeMode.Dark : ThemeMode.Light;

        // Swap our custom color ResourceDictionary (hardcoded-color replacements)
        SwapCustomTheme(useDark);
    }
#pragma warning restore WPF0001

    private static void SwapCustomTheme(bool useDark)
    {
        var uri = new Uri($"Themes/{(useDark ? "Dark" : "Light")}.xaml", UriKind.Relative);
        var dicts = Application.Current.Resources.MergedDictionaries;

        // Remove only the existing Themes/ entry — never call Clear() (would remove converters)
        var existing = dicts.FirstOrDefault(d => d.Source?.OriginalString?.Contains("Themes/") == true);
        if (existing != null) dicts.Remove(existing);
        dicts.Add(new ResourceDictionary { Source = uri });
    }

    public static bool IsSystemDarkMode()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        var value = key?.GetValue("AppsUseLightTheme");
        return value is int i && i == 0;
    }
}
