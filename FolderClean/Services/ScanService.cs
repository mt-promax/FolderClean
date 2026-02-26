using System.IO;
using System.Linq;
using System.Threading;
using FolderClean.Models;

namespace FolderClean.Services;

/// <summary>
/// Scans a directory tree on a background thread, building a FolderNode hierarchy.
/// All public methods are synchronous and designed to be called from Task.Run.
///
/// ObservableCollection mutations NEVER happen inside this class.
/// Instead, each new FolderNode is delivered to the caller via IProgress&lt;ScanProgressReport&gt;
/// with IsNodeAdded = true. The Progress&lt;T&gt; object (constructed on the UI thread) marshals
/// the callback to the UI thread, where the ViewModel safely calls Children.Add(node).
/// </summary>
public static class ScanService
{
    private const int ShallowDepth = 3;    // Initial fast-pass depth (levels below root)
    private const int ReportThrottle = 50; // Emit a status report every N folders

    /// <summary>
    /// Phase-1 entry point: scans up to ShallowDepth=3 levels below rootPath.
    /// Reports each new FolderNode via IProgress for immediate tree population.
    ///
    /// Returns:
    ///   Root      — the FolderNode created for rootPath (already reported via progress)
    ///   NodeIndex — Dictionary&lt;path, FolderNode&gt; for path-based lookup in ScanDeep
    ///   DeniedPaths — paths where UnauthorizedAccessException was caught
    ///
    /// pauseGate: ManualResetEventSlim initialized as Set (running).
    ///   Reset() pauses the scan; Set() resumes it.
    ///   ALWAYS pass the CancellationToken to Wait() — omitting it causes the scan
    ///   to hang forever if the gate is reset and the token is cancelled while waiting.
    ///
    /// Throws OperationCanceledException when token is cancelled (including while paused).
    /// </summary>
    public static (FolderNode? Root, Dictionary<string, FolderNode> NodeIndex, IReadOnlyList<string> DeniedPaths)
        ScanTree(
            string rootPath,
            ManualResetEventSlim pauseGate,
            IProgress<ScanProgressReport>? progress,
            CancellationToken token,
            int maxDepth = ShallowDepth)
    {
        var deniedPaths = new List<string>();
        var nodeIndex = new Dictionary<string, FolderNode>(StringComparer.OrdinalIgnoreCase);
        int folderCount = 0;
        long totalBytes = 0L;

        // Create root node — reported as NodeAdded with null parent (ViewModel adds to RootNodes)
        var root = FolderNode.Create(rootPath);
        root.IsBeingScanned = true;
        nodeIndex[rootPath] = root;

        progress?.Report(new ScanProgressReport(
            FolderCount: 0,
            TotalBytes: 0,
            LastPath: rootPath,
            ParentNode: null,
            NewNode: root));

        var (rootBytes, rootFiles) = BuildNodeRecursive(
            path: rootPath,
            parentNode: root,
            currentDepth: 0,
            maxDepth: maxDepth,
            pauseGate: pauseGate,
            progress: progress,
            token: token,
            nodeIndex: nodeIndex,
            deniedPaths: deniedPaths,
            folderCount: ref folderCount,
            totalBytes: ref totalBytes);

        root.RecursiveSizeBytes = rootBytes;
        root.RecursiveFileCount = rootFiles;
        root.IsBeingScanned = false;

        // Final status report for this pass (IsComplete only when maxDepth covered everything)
        progress?.Report(new ScanProgressReport(
            FolderCount: folderCount,
            TotalBytes: totalBytes,
            LastPath: rootPath,
            IsComplete: maxDepth >= int.MaxValue));

        return (root, nodeIndex, deniedPaths);
    }

    /// <summary>
    /// Phase-2 (deep) entry point: continues scanning all nodes that were marked
    /// HasUnscannedChildren = true during the shallow pass.
    ///
    /// Called from the ViewModel in the same background Task.Run after ScanTree returns,
    /// or in a separate continuation task if the ViewModel wants to show the shallow tree first.
    ///
    /// After completion, sends a final report with IsComplete = true.
    /// </summary>
    public static (int FolderCount, long TotalBytes, IReadOnlyList<string> DeniedPaths)
        ScanDeep(
            Dictionary<string, FolderNode> nodeIndex,
            ManualResetEventSlim pauseGate,
            IProgress<ScanProgressReport>? progress,
            CancellationToken token)
    {
        var deniedPaths = new List<string>();
        int folderCount = 0;
        long totalBytes = 0L;

        // Collect all nodes that hit the depth limit during the shallow pass.
        // ToList() materialises the snapshot — nodeIndex may grow during the loop.
        var toExpand = nodeIndex.Values
            .Where(n => n.HasUnscannedChildren)
            .ToList();

        foreach (var node in toExpand)
        {
            if (token.IsCancellationRequested) break;

            node.IsBeingScanned = true;

            var (extraBytes, extraFiles) = BuildNodeRecursive(
                path: node.Path,
                parentNode: node,
                currentDepth: 0,
                maxDepth: int.MaxValue,
                pauseGate: pauseGate,
                progress: progress,
                token: token,
                nodeIndex: nodeIndex,
                deniedPaths: deniedPaths,
                folderCount: ref folderCount,
                totalBytes: ref totalBytes);

            // Propagate the newly discovered size/count up through all ancestor nodes.
            BubbleUpTotals(node, extraBytes, extraFiles, nodeIndex);

            node.HasUnscannedChildren = false;
            node.IsBeingScanned = false;
        }

        // Final completion report — ViewModel uses IsComplete to update status bar.
        progress?.Report(new ScanProgressReport(
            FolderCount: folderCount,
            TotalBytes: totalBytes,
            LastPath: string.Empty,
            IsComplete: true));

        return (folderCount, totalBytes, deniedPaths);
    }

    // ── Private implementation ─────────────────────────────────────────────────

    /// <summary>
    /// Depth-first recursive tree builder.
    ///
    /// Returns (totalBytes, totalFiles) representing the full recursive total for the
    /// entire subtree rooted at <paramref name="path"/> (own files + all descendants).
    /// The caller assigns these values to parentNode.RecursiveSizeBytes/RecursiveFileCount
    /// once ALL children have been processed (bottom-up accumulation).
    ///
    /// ObservableCollection.Add() is NEVER called here — the progress report carries
    /// ParentNode and NewNode; the ViewModel's handler (on the UI thread) does the add.
    /// </summary>
    private static (long TotalBytes, int TotalFiles) BuildNodeRecursive(
        string path,
        FolderNode parentNode,
        int currentDepth,
        int maxDepth,
        ManualResetEventSlim pauseGate,
        IProgress<ScanProgressReport>? progress,
        CancellationToken token,
        Dictionary<string, FolderNode> nodeIndex,
        List<string> deniedPaths,
        ref int folderCount,
        ref long totalBytes)
    {
        // ── Own-level file size and count ─────────────────────────────────────
        long ownBytes = 0L;
        int ownFiles = 0;

        try
        {
            var files = Directory.EnumerateFiles(path, "*", new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = false
            });
            foreach (var f in files)
            {
                try
                {
                    ownBytes += new FileInfo(f).Length;
                    ownFiles++;
                }
                catch { /* skip inaccessible file */ }
            }
        }
        catch { /* skip inaccessible directory — own bytes stays 0 */ }

        parentNode.OwnFileCount = ownFiles;

        // ── Enumerate immediate subdirectories ────────────────────────────────
        IEnumerable<string> subdirs;
        try
        {
            subdirs = Directory.EnumerateDirectories(path);
        }
        catch (UnauthorizedAccessException)
        {
            deniedPaths.Add(path);
            return (ownBytes, ownFiles);
        }
        catch (IOException)
        {
            // Covers: device not ready, paths too long, junction loops
            deniedPaths.Add(path);
            return (ownBytes, ownFiles);
        }

        long childrenBytes = 0L;
        int childrenFiles = 0;

        foreach (var subdir in subdirs)
        {
            // CRITICAL: always pass the cancellation token to Wait().
            // Without the token, if the gate is Reset() and the token fires,
            // Wait() blocks forever — the scan cannot be cancelled while paused.
            pauseGate.Wait(token);
            token.ThrowIfCancellationRequested();

            // Check if this node already exists in the index (e.g. from a prior shallow pass)
            if (!nodeIndex.TryGetValue(subdir, out var childNode))
            {
                childNode = FolderNode.Create(subdir);
                nodeIndex[subdir] = childNode;

                // Report NodeAdded so the ViewModel can call parentNode.Children.Add(childNode)
                // on the UI thread. We must NOT call Children.Add() here (background thread).
                progress?.Report(new ScanProgressReport(
                    FolderCount: folderCount,
                    TotalBytes: totalBytes,
                    LastPath: subdir,
                    ParentNode: parentNode,
                    NewNode: childNode));
            }

            folderCount++;

            if (currentDepth < maxDepth - 1)
            {
                // Within depth limit — recurse fully into this subdirectory.
                childNode.IsBeingScanned = true;

                var (cb, cf) = BuildNodeRecursive(
                    path: subdir,
                    parentNode: childNode,
                    currentDepth: currentDepth + 1,
                    maxDepth: maxDepth,
                    pauseGate: pauseGate,
                    progress: progress,
                    token: token,
                    nodeIndex: nodeIndex,
                    deniedPaths: deniedPaths,
                    folderCount: ref folderCount,
                    totalBytes: ref totalBytes);

                // cb/cf are the FULL recursive totals for the child's subtree.
                // Assign once — no redundant intermediate assignments.
                childNode.RecursiveSizeBytes = cb;
                childNode.RecursiveFileCount = cf;
                childNode.IsBeingScanned = false;

                childrenBytes += cb;
                childrenFiles += cf;

                // Accumulate into the shared running total for throttled status reports.
                totalBytes += cb;
            }
            else
            {
                // At depth limit — peek to see if subdirectories exist without descending.
                try
                {
                    bool hasSubdirs = Directory.EnumerateDirectories(subdir).Any();
                    childNode.HasUnscannedChildren = hasSubdirs;
                    // IsBeingScanned stays true on nodes with unscanned children
                    // until ScanDeep processes them.
                    if (!hasSubdirs)
                        childNode.IsBeingScanned = false;
                }
                catch
                {
                    // Inaccessible — no unscanned children; mark not scanning.
                    childNode.HasUnscannedChildren = false;
                    childNode.IsBeingScanned = false;
                }
            }

            // Throttled status report — not a NodeAdded report (NewNode is null).
            if (folderCount % ReportThrottle == 0)
            {
                progress?.Report(new ScanProgressReport(
                    FolderCount: folderCount,
                    TotalBytes: totalBytes,
                    LastPath: subdir));
            }
        }

        // Return the full recursive total: own files + all children's subtrees.
        return (ownBytes + childrenBytes, ownFiles + childrenFiles);
    }

    /// <summary>
    /// After ScanDeep discovers new size/file-count for a previously depth-limited node,
    /// walk up the ancestor chain (via Path.GetDirectoryName) and add the delta to each
    /// ancestor's RecursiveSizeBytes and RecursiveFileCount.
    ///
    /// Limitation: only ancestors that exist in nodeIndex (i.e. were scanned) are updated.
    /// Ancestors above the root of the scan are not in the index and are not touched.
    /// </summary>
    private static void BubbleUpTotals(
        FolderNode node,
        long extraBytes,
        int extraFiles,
        Dictionary<string, FolderNode> nodeIndex)
    {
        string? parentPath = System.IO.Path.GetDirectoryName(node.Path);
        while (parentPath is not null && nodeIndex.TryGetValue(parentPath, out var ancestor))
        {
            ancestor.RecursiveSizeBytes += extraBytes;
            ancestor.RecursiveFileCount += extraFiles;
            parentPath = System.IO.Path.GetDirectoryName(parentPath);
        }
    }
}

/// <summary>
/// Final result summary returned from ScanService operations.
/// Retained for backward compatibility with callers that used ScanService.Scan().
/// </summary>
public sealed record ScanResult(
    int FolderCount,
    long TotalBytes,
    IReadOnlyList<string> DeniedPaths
);
