using System.Text.Json;

namespace ClassicDiagnostics.Avalonia.Elements;

/// <summary>
/// Resolves which local VS Code window (running the Avalonia DevTools Jump
/// extension) should receive source-location messages.
///
/// Each VS Code window's extension host listens on a random loopback port and
/// registers <c>{tmpdir}/avalonia-jump-instances/&lt;exthost-pid&gt;.json</c>.
/// For an app launched from VS Code (F5), the extension host is part of the
/// process ancestry, so walking the PPid chain locates the owning window
/// precisely — even when several VS Code windows (or two windows on the same
/// folder) are open. When the ancestor chain does not match (e.g. the app was
/// started from a terminal), the most recently started debug session wins,
/// and a single instance is used directly.
/// </summary>
internal static class VSCodeJumpRouter
{
    private sealed record Instance(int Pid, int Port, string? Workspace, long? LastDebugStart);

    public static string RegistrationDir { get; } = Path.Combine(Path.GetTempPath(), "avalonia-jump-instances");

    /// <summary>
    /// Returns the TCP port of the VS Code instance that should receive the
    /// jump request, or null when no instance is registered.
    /// </summary>
    public static int? ResolvePort()
    {
        var instances = ReadInstances();
        if (instances.Count == 0)
        {
            return null;
        }

        // 1) Exact routing: a registered extension-host pid among our ancestors.
        var ancestors = GetAncestorPids();
        foreach (var instance in instances)
        {
            if (ancestors.Contains(instance.Pid))
            {
                return instance.Port;
            }
        }

        // 2) The window that most recently started a debug session.
        var latest = instances
            .Where(i => i.LastDebugStart is not null)
            .OrderByDescending(i => i.LastDebugStart)
            .FirstOrDefault();
        if (latest is not null)
        {
            return latest.Port;
        }

        // 3) Single window: unambiguous.
        if (instances.Count == 1)
        {
            return instances[0].Port;
        }

        // 4) Ambiguous: prefer the window whose workspace matches the app's
        //    repository root, else give up rather than jump into the wrong file.
        var root = GetRepositoryRoot();
        if (root is not null)
        {
            var match = instances.FirstOrDefault(i =>
                i.Workspace is not null &&
                string.Equals(i.Workspace, root, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match.Port;
            }
        }

        return null;
    }

    private static List<Instance> ReadInstances()
    {
        var result = new List<Instance>();

        try
        {
            if (!Directory.Exists(RegistrationDir))
            {
                return result;
            }

            foreach (var file in Directory.GetFiles(RegistrationDir, "*.json"))
            {
                try
                {
                    // Stale registrations whose process is gone are skipped.
                    var namePid = ParsePid(Path.GetFileNameWithoutExtension(file));
                    if (namePid is int filePid && !IsProcessAlive(filePid))
                    {
                        continue;
                    }

                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    var root = doc.RootElement;
                    var pid = root.TryGetProperty("pid", out var pidEl) && pidEl.TryGetInt32(out var p) ? p : namePid;
                    var port = root.TryGetProperty("port", out var portEl) && portEl.TryGetInt32(out var v) ? v : 0;
                    var workspace = root.TryGetProperty("workspace", out var wsEl) && wsEl.ValueKind == JsonValueKind.String
                        ? wsEl.GetString()
                        : null;
                    var lastDebug = root.TryGetProperty("lastDebugStart", out var dbgEl) && dbgEl.ValueKind == JsonValueKind.Number
                        ? dbgEl.GetInt64()
                        : (long?)null;

                    if (pid is int instancePid && port > 0 && IsProcessAlive(instancePid))
                    {
                        result.Add(new Instance(instancePid, port, workspace, lastDebug));
                    }
                }
                catch
                {
                    // Malformed entry: ignore.
                }
            }
        }
        catch
        {
            // Directory unreadable: treat as no instances.
        }

        return result;
    }

    private static int? ParsePid(string? text)
    {
        return int.TryParse(text, out var pid) ? pid : null;
    }

    private static bool IsProcessAlive(int pid)
    {
        if (pid <= 0)
        {
            return false;
        }

        try
        {
            // Throws ArgumentException when the process no longer exists.
            _ = global::System.Diagnostics.Process.GetProcessById(pid);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Collects this process and all its ancestors by walking /proc PPid links.
    /// </summary>
    private static HashSet<int> GetAncestorPids()
    {
        var ancestors = new HashSet<int>();
        var pid = Environment.ProcessId;

        // Guard against (corrupted) loops.
        for (var depth = 0; depth < 64 && pid > 0 && ancestors.Add(pid); depth++)
        {
            pid = ReadParentPid(pid) ?? 0;
        }

        return ancestors;
    }

    private static int? ReadParentPid(int pid)
    {
        try
        {
            foreach (var line in File.ReadLines($"/proc/{pid}/status"))
            {
                if (line.StartsWith("PPid:", StringComparison.Ordinal))
                {
                    return int.TryParse(line.AsSpan("PPid:".Length).Trim(), out var ppid) ? ppid : null;
                }
            }
        }
        catch
        {
            // Process vanished or /proc not available (non-Linux).
        }

        return null;
    }

    private static string? GetRepositoryRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Combine(dir, ".git")) || File.Exists(Path.Combine(dir, ".git")))
            {
                return dir;
            }

            var parent = Path.GetDirectoryName(dir);
            if (parent is null || parent == dir)
            {
                break;
            }

            dir = parent;
        }

        return null;
    }
}