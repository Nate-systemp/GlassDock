using GlassDock.Core.Applications;
using GlassDock.Windows.Applications;
using Xunit;

namespace GlassDock.Windows.Tests;

public sealed class HubApplicationCatalogTests
{
    [Fact]
    public void Catalog_includes_unpinned_apps_and_preserves_dock_entries_without_duplicates()
    {
        var pinned = App("Pinned") with { IsPinned = true };
        var child = App("Stack child");
        var stack = App("Stack") with { Stack = new DockStack("stack", "Stack", []), StackApps = [child] };
        var installed = App("Installed");

        var result = HubApplicationCatalog.Combine([pinned, stack], [installed, App("Pinned"), child]);

        Assert.Equal(new[] { pinned, child, installed }, result);
        Assert.False(result[2].IsPinned);
        Assert.Equal("Installed.exe", result[2].LaunchTarget);
    }

    [Fact]
    public void Empty_dock_still_shows_installed_apps_sorted_by_name()
    {
        var result = HubApplicationCatalog.Combine([], [App("Zulu"), App("Alpha")]);
        Assert.Equal(new[] { "Alpha", "Zulu" }, result.Select(app => app.Name));
        Assert.Empty(HubApplicationCatalog.Combine([], []));
    }

    [Fact]
    public void Shell_and_shortcut_ids_for_one_executable_produce_one_app()
    {
        var shell = App("Browser") with { Id = "app:browser" };
        var shortcut = App("Browser shortcut") with { Identity = shell.Identity, Id = "shortcut:browser" };
        var result = HubApplicationCatalog.Combine([], [shell, shortcut]);
        Assert.Single(result);
    }

    [Fact]
    public void Duplicate_registration_names_ignore_case_and_extra_whitespace()
    {
        var desktop = App("Doky");
        var identityPackage = App("  DOKY  ") with { Id = "app:notification-identity" };
        Assert.Single(HubApplicationCatalog.Combine([], [desktop, identityPackage]));
    }

    [Fact]
    public void Stale_pins_and_unregistered_running_apps_are_not_catalog_entries()
    {
        Assert.Empty(HubApplicationCatalog.Combine([App("Removed app") with { IsPinned = true }], []));
    }

    [Fact]
    public void Installed_launch_target_wins_over_a_stale_dock_target()
    {
        var installed = App("Doky");
        var stale = App("Doky") with { Id = "old", LaunchTarget = "removed.exe", IsPinned = true };
        var result = Assert.Single(HubApplicationCatalog.Combine([stale], [installed]));
        Assert.Equal(installed.LaunchTarget, result.LaunchTarget);
        Assert.Equal(installed.Identity, result.Identity);
        Assert.False(result.IsPinned);
    }

    private static DockApplication App(string name)
    {
        var identity = new ApplicationIdentity(null, name + ".exe");
        return new(identity.Key, identity, name, name + ".exe", false, [], null);
    }
}
