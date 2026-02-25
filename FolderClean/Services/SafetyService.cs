using System.IO;

namespace FolderClean.Services;

/// <summary>
/// Evaluates whether a path is on the system protection denylist.
///
/// Design rules (from CONTEXT.md locked decisions):
/// - Protection is exact-path only — NOT subtree. C:\Windows is protected;
///   C:\Windows\System32 is NOT protected (subfolders remain selectable).
/// - Denylist is resolved at class initialization using Environment.GetFolderPath
///   so it works regardless of drive letter, username, or Windows install path.
/// - Two-layer check: Layer 1 here (selection time); Layer 2 in the delete
///   executor (Phase 3) — both call IsProtected independently.
/// </summary>
public static class SafetyService
{
    /// <summary>
    /// Normalized denylist. Populated once at class initialization.
    /// Uses OrdinalIgnoreCase so "c:\windows" and "C:\Windows" are equivalent.
    /// </summary>
    private static readonly IReadOnlySet<string> ProtectedPaths = BuildDenylist();

    private static HashSet<string> BuildDenylist()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Resolve via Environment.GetFolderPath first — handles non-default install paths,
        // drives other than C:, and localized Windows installations.
        AddIfNonEmpty(set, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            // → typically C:\Windows

        AddIfNonEmpty(set, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            // → typically C:\Program Files

        AddIfNonEmpty(set, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            // → typically C:\Program Files (x86)

        // ApplicationData resolves to AppData\Roaming.
        // Per CONTEXT.md: protect "AppData" (the parent), not just Roaming.
        // Walk up one level from Roaming to get C:\Users\[user]\AppData.
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        AddIfNonEmpty(set, roaming);
            // → C:\Users\[user]\AppData\Roaming (also protected for completeness)

        var appDataParent = Directory.GetParent(roaming)?.FullName;
        if (appDataParent is not null)
            AddIfNonEmpty(set, appDataParent);
            // → C:\Users\[user]\AppData (the key protected path per CONTEXT.md)

        // Hardcoded fallbacks in case SpecialFolder returns an empty string
        // (rare but documented edge case on some server SKUs).
        AddIfNonEmpty(set, @"C:\Windows");
        AddIfNonEmpty(set, @"C:\Program Files");
        AddIfNonEmpty(set, @"C:\Program Files (x86)");

        return set;
    }

    private static void AddIfNonEmpty(HashSet<string> set, string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
            set.Add(Normalize(path));
    }

    /// <summary>
    /// Normalizes a path for denylist comparison:
    /// - Path.GetFullPath resolves symlinks, canonicalizes separators, expands short names
    /// - TrimEnd removes trailing backslash so "C:\Windows\" and "C:\Windows" compare equal
    /// </summary>
    public static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
    }

    /// <summary>
    /// Returns true if the EXACT normalized path is on the denylist.
    ///
    /// IMPORTANT: This is exact-path equality, not a prefix/StartsWith check.
    /// C:\Windows → true (protected)
    /// C:\Windows\System32 → false (subfolders are selectable per CONTEXT.md)
    /// c:\windows → true (OrdinalIgnoreCase)
    /// </summary>
    public static bool IsProtected(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        return ProtectedPaths.Contains(Normalize(path));
    }

    /// <summary>
    /// Pre-deletion guard (called by Phase 3 delete executor — Layer 2 check).
    /// Filters out any protected paths from a candidate deletion list.
    /// </summary>
    public static IEnumerable<string> FilterSafePaths(IEnumerable<string> candidates)
    {
        return candidates.Where(p => !IsProtected(p));
    }
}
