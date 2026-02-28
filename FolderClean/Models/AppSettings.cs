using System.Text.Json.Serialization;

namespace FolderClean.Models;

public enum ThemePreference
{
    System,
    Light,
    Dark
}

public sealed class AppSettings
{
    public ThemePreference ThemePreference { get; set; } = ThemePreference.System;
    public string? LastPath { get; set; }
}
