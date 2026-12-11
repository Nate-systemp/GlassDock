using GlassDock.Core.Applications;

namespace GlassDock.Windows.Applications;

public static class HubApplicationCatalog
{
    public static Task<ApplicationSnapshot> ReadAsync(CancellationToken cancellationToken, Action<ApplicationSnapshot>? metadataReady = null)
    {
        var completion = new TaskCompletionSource<ApplicationSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var applications = new Dictionary<string, DockApplication>(StringComparer.OrdinalIgnoreCase);
                string? warning = null;
                ShellApplicationMetadata.ReadAvailable(app =>
                {
                    if (cancellationToken.IsCancellationRequested || applications.ContainsKey(app.Id)) return;
                    applications.Add(app.Id, app);
                }, () => cancellationToken.IsCancellationRequested, message => warning = message);
                cancellationToken.ThrowIfCancellationRequested();
                var unique = Combine([], applications.Values);
                metadataReady?.Invoke(new(unique, warning));
                var icons = new WindowsApplicationIconService(targetIconSize: 64, cacheCapacity: 32, allowLargerIcons: false);
                var result = new List<DockApplication>();
                foreach (var app in unique)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var entry = app;
                    try { entry = app with { Icon = icons.FromShell(app.Id, app.LaunchTarget!) }; }
                    catch (Exception error) when (ShellApplicationMetadata.IsDiscoveryError(error))
                    { warning = "Some application icons could not be read."; }
                    result.Add(entry);
                }
                completion.SetResult(new(result, warning));
            }
            catch (OperationCanceledException) { completion.SetCanceled(cancellationToken); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true, Name = "Doky Hub application discovery" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    public static IReadOnlyList<DockApplication> Combine(
        IEnumerable<DockApplication> dock, IEnumerable<DockApplication> installed)
    {
        var registered = installed.Where(app => !string.IsNullOrWhiteSpace(app.Name) &&
            !string.IsNullOrWhiteSpace(app.LaunchTarget)).ToArray();
        var dockApps = dock.SelectMany<DockApplication, DockApplication>(app => app.Stack is null ? [app] : app.StackApps);
        var groups = new List<(DockApplication App, HashSet<string> Keys)>();
        // Dock entries decorate installed apps; stale pins and arbitrary running windows are not a catalog.
        var decorated = new List<DockApplication>();
        foreach (var dockApp in dockApps)
        {
            var dockKeys = Keys(dockApp).Where(key => !key.StartsWith("name:", StringComparison.Ordinal))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var installedApp = registered.FirstOrDefault(app => Keys(app).Any(dockKeys.Contains));
            if (installedApp is null) continue;
            decorated.Add(installedApp with
            {
                Icon = dockApp.Icon ?? installedApp.Icon,
                Windows = dockApp.Windows,
                IsPinned = dockApp.IsPinned && dockApp.Id.Equals(installedApp.Id, StringComparison.OrdinalIgnoreCase)
            });
        }
        foreach (var app in decorated.Concat(registered.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(app => string.IsNullOrWhiteSpace(app.Identity.ExecutablePath) ? 1 : 0)))
        {
            var keys = Keys(app).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var matches = groups.Where(group => group.Keys.Overlaps(keys)).ToArray();
            if (matches.Length == 0) groups.Add((app, keys));
            else
            {
                var first = matches[0];
                first.Keys.UnionWith(keys);
                foreach (var duplicate in matches.Skip(1))
                {
                    first.Keys.UnionWith(duplicate.Keys);
                    groups.Remove(duplicate);
                }
            }
        }
        return groups.Select(group => group.App).ToArray();
    }

    private static IEnumerable<string> Keys(DockApplication app)
    {
        yield return "id:" + app.Id;
        yield return "name:" + string.Join(" ", app.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (!string.IsNullOrWhiteSpace(app.Identity.AppUserModelId))
            yield return "app:" + app.Identity.AppUserModelId;
        if (!string.IsNullOrWhiteSpace(app.Identity.ExecutablePath))
            yield return "exe:" + ApplicationIdentity.NormalizePath(Environment.ExpandEnvironmentVariables(app.Identity.ExecutablePath)) + "|" + (app.Identity.Arguments ?? "").Trim();
        if (!string.IsNullOrWhiteSpace(app.LaunchTarget))
            yield return "target:" + ApplicationIdentity.NormalizePath(app.LaunchTarget);
    }
}
