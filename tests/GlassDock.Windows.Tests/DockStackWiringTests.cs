using Xunit;

namespace GlassDock.Windows.Tests;

public sealed class DockStackWiringTests
{
    [Fact]
    public void Repeated_icon_updates_reuse_the_existing_raster_and_fallback_brush()
    {
        var icon = Read("src/GlassDock.App/Controls/AdaptiveAppIcon.cs");
        var setIcon = icon[icon.IndexOf("public void SetIcon(", StringComparison.Ordinal)..icon.IndexOf("private void OnRootChanged", StringComparison.Ordinal)];
        Assert.True(setIcon.IndexOf("ReferenceEquals(original, icon)", StringComparison.Ordinal) >= 0);
        Assert.Contains("!isStackLayer && ReferenceEquals(original, icon)", setIcon);
        Assert.True(setIcon.IndexOf("ReferenceEquals(original, icon)", StringComparison.Ordinal) <
            setIcon.IndexOf("image.Source = null", StringComparison.Ordinal));
        var utility = Read("src/GlassDock.App/Controls/UtilityIcon.cs");
        Assert.Contains("fallbackBrush ??= new SolidColorBrush();", utility);
        Assert.True(utility.IndexOf("if (displayedKey == key) return;", StringComparison.Ordinal) <
            utility.IndexOf("fallbackBrush.Color =", StringComparison.Ordinal));
    }

    [Fact]
    public void Recycled_home_buttons_release_the_previous_item_and_icon()
    {
        var section = Read("src/GlassDock.App/Desktop/HomeApplicationSection.xaml.cs");
        var button = Read("src/GlassDock.App/Desktop/HomeApplicationButton.cs");
        Assert.Contains("button.Bind(null)", section);
        Assert.Contains("item.PropertyChanged -= ItemChanged", button);
        Assert.Contains("var next = item?.Application.Icon", button);
        Assert.Contains("renderedIcon = next", button);
        Assert.Contains("icon.SetIcon(next)", button);
    }

    [Fact]
    public void Folder_preview_uses_four_native_icons_in_two_rows_without_thumbnail_recursion()
    {
        var icon = Read("src/GlassDock.App/Controls/AdaptiveAppIcon.cs");
        Assert.Contains("Math.Min(4, apps.Count)", icon);
        Assert.Contains("(depth % 2) * (size + gap)", icon);
        Assert.Contains("(depth / 2) * (size + gap)", icon);
        Assert.Contains("Stretch = Stretch.Uniform", icon);
        Assert.Contains("IconRasterizer.Downsample(original, targetWidth, targetHeight)", icon);
        Assert.Contains("XamlRoot?.RasterizationScale", icon);
    }

    [Fact]
    public void PopupUsesSharedServicesAndDismissalPaths()
    {
        var popup = Read("src/GlassDock.App/Desktop/DockStackWindow.cs");
        var wiring = Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.Stacks.cs");
        Assert.Contains("WindowActivationState.Deactivated", popup);
        Assert.Contains("VirtualKey.Escape", popup);
        Assert.Contains("PopupStyle.Apply", popup);
        Assert.Contains("revision != generation", popup);
        Assert.Contains("!stackWindow.IsClosing", wiring);
        Assert.Contains("app => applicationService.LaunchOrActivate(app,", wiring);
        Assert.Contains("WinRT.Interop.WindowNative.GetWindowHandle(this)),", wiring);
        Assert.Contains("badges.ForApplication", wiring);
        Assert.Contains("\"Rename\"", wiring);
        Assert.Contains("\"Unstack all apps\"", wiring);
        Assert.Contains("previews.BeginContextMenu(menu)", wiring);
        Assert.Contains("previews.EndContextMenu(menu)", wiring);
        Assert.Contains("else button.ContextRequested +=", Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.cs"));
        Assert.DoesNotContain("new WindowsApplicationService", wiring);
        Assert.DoesNotContain("new BadgeCoordinator", wiring);
        Assert.DoesNotContain("new DockPinStore", wiring);
    }

    [Fact]
    public void StackMemberPayloadIsSeparateFromExternalFilesAndClosedStackPreviews()
    {
        var popup = Read("src/GlassDock.App/Desktop/DockStackWindow.cs");
        var desktop = Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.cs");
        Assert.Contains("Doky.StackApplication", popup);
        Assert.Contains("e.Data.SetData(DragFormat", popup);
        Assert.Contains("e.DataView.GetDataAsync(DragFormat)", popup);
        Assert.Contains("e.GetDeferral()", popup);
        Assert.DoesNotContain("e.Data.Properties[DragFormat]", popup);
        Assert.Contains("button.StartDragAsync(point)", popup);
        Assert.Contains("UIElement.PointerMovedEvent", popup);
        Assert.Contains("dx * dx + dy * dy < 36", popup);
        Assert.DoesNotContain("SetStorageItems", popup);
        Assert.Contains("StackItemDragOver(e)", desktop);
        Assert.Contains("StackItemDrop(e", desktop);
        Assert.Contains("stackWindow?.ApplyAppearance", desktop);
        Assert.Contains("Stack is null", desktop);
        Assert.Contains("if (holdStackTarget || stackDrag.Mode", desktop);
    }

    [Fact]
    public void MergeCueIsIndependentOfTheTransparentButtonTemplateAndAboveDraggedIcon()
    {
        var wiring = Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.Stacks.cs");
        Assert.Contains("content.Children.Add(mergeCue)", wiring);
        Assert.Contains("Canvas.SetZIndex(button, 110)", wiring);
        Assert.Contains("content.Children.Remove(mergeCue)", wiring);
        Assert.Contains("ready ? Visibility.Visible : Visibility.Collapsed", wiring);
        Assert.Contains("dragIntent.Resolve(pointerX, pointerY, reorderHitBounds", wiring);
        Assert.Contains("!dragIntent.StackMode || stackDrag.Mode", wiring);
        Assert.Contains("holdStackTarget = dragPointerTarget.Mode == DockPointerMode.Stack", wiring);
        Assert.Contains("stackDrag.PreviewTarget(target)", wiring);
        Assert.DoesNotContain("StackExitHalfWidthFactor", wiring);
        var desktop = Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.cs");
        Assert.Contains("dragPointerTarget.Mode != DockPointerMode.Reorder", desktop);
        Assert.Contains("AnimateReorderShift(candidate, shift)", desktop);
        Assert.Contains("TransformBounds(", desktop);
        Assert.Contains("PointerUpdateKind.RightButtonReleased", desktop);
        Assert.Contains("PointerUpdateKind.LeftButtonReleased", desktop);
        Assert.Contains("dragIntent.Observe(true, point.Properties.IsRightButtonPressed)", desktop);
        Assert.Contains("suppressContext?.Invoke() == true", Read("src/GlassDock.App/Desktop/WindowPreviewCoordinator.cs"));
    }



    [Fact]
    public void External_storage_drag_stays_separate_from_internal_reorder_and_stack_drag()
    {
        var desktop = Read("src/GlassDock.App/Desktop/DesktopOverlayWindow.cs");

        Assert.Contains(
            "private static bool HasStorageItems(DragEventArgs e) =>",
            desktop);
        Assert.Contains(
            "e.DataView.Contains(StandardDataFormats.StorageItems)",
            desktop);
        Assert.DoesNotContain(
            "!reorderDragging && !reorderCommitting && reorderButton is null",
            desktop);

        Assert.Contains(
            "if (paths.All(IsDockPinTarget))",
            desktop);
        Assert.Contains(
            "if (!WindowsApplicationLauncher.CanOpenWith(item.Application))",
            desktop);
        Assert.Contains(
            "e.Handled = false;",
            desktop);
    }

    private static string Read(string path)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GlassDock.sln"))) directory = directory.Parent;
        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory.FullName, path));
    }
}


