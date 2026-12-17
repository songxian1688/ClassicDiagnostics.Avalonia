using System.Reflection;
using System.Text.Json;
using global::Avalonia.LogicalTree;

namespace ClassicDiagnostics.Avalonia.Elements;

/// <summary>
/// Resolves the XAML source location of an object (including ancestor
/// fallback for compiler-generated elements) and sends jump requests to the
/// local VS Code window running the Avalonia DevTools Jump extension.
/// </summary>
internal static class XamlSourceJumper
{
    /// <summary>
    /// Raised (from a background thread) whenever a jump attempt could not
    /// reach any registered VS Code instance; the UI listens to re-show the
    /// hint info bar. Handlers must marshal to the UI thread themselves.
    /// </summary>
    public static event EventHandler? JumpUnavailable;

    /// <summary>
    /// Returns the source info of the object, or of its nearest logical
    /// ancestor when the object itself was generated without source info
    /// (e.g. the implicit TextBlock inside a ListBoxItem).
    /// </summary>
    public static (Uri Uri, int Line, int Col)? GetSourceInfoWithAncestorFallback(AvaloniaObject obj)
    {
        return GetXamlSourceInfoCore(obj) ?? GetXamlSourceInfoFromAncestors(obj);
    }

    /// <summary>
    /// Whether at least one VS Code window with the Avalonia DevTools Jump
    /// extension is currently registered.
    /// </summary>
    public static bool HasRegisteredVSCodeInstance()
    {
        return VSCodeJumpRouter.ResolvePort() is not null;
    }

    /// <summary>
    /// Sends the source location of the object (with ancestor fallback) to
    /// VS Code; does nothing when no source info can be resolved.
    /// </summary>
    public static void SendToVSCode(AvaloniaObject obj)
    {
        var location = GetSourceInfoWithAncestorFallback(obj);
        if (location is null)
        {
            return;
        }

        var (uri, line, col) = location.Value;
        var payload = JsonSerializer.Serialize(new
        {
            path = uri.LocalPath,
            line,
            col
        }) + "\n";

        _ = Task.Run(async () =>
        {
            try
            {
                var port = VSCodeJumpRouter.ResolvePort();
                if (port is null)
                {
                    DevToolsDiagnostics.Report(
                        new InvalidOperationException("No Avalonia DevTools Jump instance registered."),
                        "No running VS Code window with the Avalonia DevTools Jump extension was found in " + VSCodeJumpRouter.RegistrationDir + ".");
                    JumpUnavailable?.Invoke(null, EventArgs.Empty);
                    return;
                }

                using var client = new System.Net.Sockets.TcpClient();
                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await client.ConnectAsync(System.Net.IPAddress.Loopback, port.Value, timeoutCts.Token);
                var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
                await client.GetStream().WriteAsync(bytes, timeoutCts.Token);
                await client.GetStream().FlushAsync(timeoutCts.Token);

                // Read the ACK so failures surface in diagnostics.
                var ack = new byte[64];
                using var readCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                var read = await client.GetStream().ReadAsync(ack, readCts.Token);
                if (read == 0 || !System.Text.Encoding.UTF8.GetString(ack, 0, read).StartsWith("ok"))
                {
                    DevToolsDiagnostics.Report(
                        new InvalidOperationException("VS Code extension did not acknowledge the message."),
                        "Avalonia DevTools Jump did not acknowledge the source location message.");
                }
            }
            catch (Exception exception)
            {
                DevToolsDiagnostics.Report(exception, "Failed to send source location to VS Code (is the Avalonia DevTools Jump extension running?).");
                JumpUnavailable?.Invoke(null, EventArgs.Empty);
            }
        });
    }

    private static (Uri Uri, int Line, int Col)? GetXamlSourceInfoCore(AvaloniaObject obj)
    {
        try
        {
            var markupAsm = Assembly.Load("Avalonia.Markup.Xaml");
            var sourceInfoType = markupAsm?.GetType("Avalonia.Markup.Xaml.Diagnostics.XamlSourceInfo");
            if (sourceInfoType == null) return null;

            var getMethod = sourceInfoType.GetMethod("GetXamlSourceInfo", new[] { typeof(object) });
            if (getMethod == null) return null;

            var info = getMethod.Invoke(null, new object[] { obj });
            if (info == null) return null;

            var uriProp = sourceInfoType.GetProperty("SourceUri");
            var lineProp = sourceInfoType.GetProperty("LineNumber");
            var posProp = sourceInfoType.GetProperty("LinePosition");

            var uri = uriProp?.GetValue(info) as Uri;
            var line = lineProp?.GetValue(info) as int? ?? 1;
            var col = posProp?.GetValue(info) as int? ?? 1;

            if (uri == null || !uri.IsFile) return null;

            return (uri, line, col);
        }
        catch
        {
            return null;
        }
    }

    private static (Uri Uri, int Line, int Col)? GetXamlSourceInfoFromAncestors(AvaloniaObject obj)
    {
        if (obj is not global::Avalonia.LogicalTree.ILogical logical)
        {
            return null;
        }

        var depth = 0;
        foreach (var ancestor in logical.GetLogicalAncestors())
        {
            // Cap the walk so huge generated subtrees cannot stall the UI.
            if (++depth > 32)
            {
                break;
            }

            if (ancestor is AvaloniaObject ancestorObject)
            {
                var info = GetXamlSourceInfoCore(ancestorObject);
                if (info is { } result)
                {
                    return result;
                }
            }
        }

        return null;
    }
}