using System.Numerics;
using Microsoft.UI.Xaml.Hosting;
using GlassDock.App.Controls;
using GlassDock.App.Rendering;
using GlassDock.Core.Applications;
using GlassDock.Core.Desktop;
using GlassDock.Core.Materials;
using GlassDock.Core.Settings;
using GlassDock.Windows.Applications;
using GlassDock.Windows.Desktop;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace GlassDock.App.Desktop;

internal sealed class DockLauncherWindow : Window
{
    private readonly Grid root = new() { RequestedTheme = ElementTheme.Dark };
    private readonly Grid tiles = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox search = new() { VerticalContentAlignment = VerticalAlignment.Center, Width = 82, Height = 28, MinHeight = 0, Padding = new(10, 0, 10, 0), FontSize = 10, BorderThickness = new(0), CornerRadius = new(15), Background = new SolidColorBrush(Colors.White), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock status = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly DesktopGlassBackdrop backdrop = new();
    private readonly InteractiveGlassWindowHost host;
    private readonly List<(DockApplication App, Button Tile)> entries = [];
    private const int Columns = 9, Rows = 3;
    private readonly Button previous = new() { Content = "‹" };
    private readonly Button next = new() { Content = "›" };
    private const int Gutter = 32;
    internal bool IsMinimized => ((OverlappedPresenter)AppWindow.Presenter).State == OverlappedPresenterState.Minimized;
    internal void RestoreForInput()
    {
        RevealOpeningContent(false);
        ((OverlappedPresenter)AppWindow.Presenter).Restore();
        Activate();
        host.ActivateForUserInput();
    }
    private readonly CancellationTokenSource catalogLifetime = new();
    private bool catalogLoading = true;
    private string? catalogWarning;
    private int page;
    private bool closed;
    private bool waitingForFirstFrame;
    private int openingFrames;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer openingTimeout;
    private readonly TextBlock searchMeasure = new() { TextWrapping = TextWrapping.NoWrap };
    private Storyboard? searchResize;
    private FrameworkElement? entranceContent;
    private PopupCompositionTrack? entranceTrack;
    private Microsoft.UI.Composition.CompositionScopedBatch? entranceBatch;

    public DockLauncherWindow(WindowsApplicationService service, DockAppearanceSettings appearance)
    {
        Title = "Doky Launcher";
        AppWindow.IsShownInSwitchers = false;
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        var glass = new GlassSurface { UseDesktopBackdrop = true, IsHitTestVisible = false, Margin = new(Gutter) };
        var material = PopupMaterial.CreateForPopup(appearance, DockAppearanceMode.Frosted) with
        {
            Tint = 0x0F172A, Opacity = .47, BlurAmount = 24, BlurQuality = 2,
            CornerRadius = 20, BorderThickness = .5, BorderOpacity = .14,
            ShadowBlur = 24, ShadowOffset = 8, ShadowOpacity = .39,
            EdgeHighlight = .08
        };
        backdrop.ApplyMainDock(GlassMaterialMode.Frosted, material with { BorderThickness = 0 });
        backdrop.SetPopupMode(DockAppearanceMode.Frosted, appearance.LiquidOptics);
        glass.Apply(material with { BorderThickness = 0, BorderOpacity = 0, EdgeHighlight = 0 });
        root.Children.Add(glass);
        var edge = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        edge.GradientStops.Add(new GradientStop { Color = global::Windows.UI.Color.FromArgb(100, 255, 255, 255), Offset = 0 });
        edge.GradientStops.Add(new GradientStop { Color = global::Windows.UI.Color.FromArgb(25, 255, 255, 255), Offset = .45 });
        edge.GradientStops.Add(new GradientStop { Color = global::Windows.UI.Color.FromArgb(65, 255, 255, 255), Offset = 1 });
        root.Children.Add(new Border { Margin = new(Gutter), CornerRadius = new(20), BorderThickness = new(.5), BorderBrush = edge, IsHitTestVisible = false });

        var body = new Grid { Width = 984, Height = 616, Padding = new(20, 15, 24, 21) };
        body.RowDefinitions.Add(new() { Height = GridLength.Auto });
        body.RowDefinitions.Add(new() { Height = new(1, GridUnitType.Star) });
        body.RowDefinitions.Add(new() { Height = GridLength.Auto });
        entranceContent = new Viewbox { Child = body, Stretch = Stretch.Uniform, Margin = new(Gutter) };
        root.Children.Add(entranceContent);
        var lights = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        body.Children.Add(lights);
        void WindowControl(string name, global::Windows.UI.Color color, Action action)
        {
            var button = new Button { Width = 12, Height = 12, MinWidth = 0, MinHeight = 0, Padding = new(0), CornerRadius = new(8), BorderThickness = new(0), Background = new SolidColorBrush(color) };
            AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
            button.Click += (_, _) => action();
            lights.Children.Add(button);
        }
        WindowControl("Close", Colors.Tomato, Close);
        WindowControl("Minimize", Colors.Gold, () => presenter.Minimize());
        WindowControl("Toggle maximize", Colors.LimeGreen, () => { if (presenter.State == OverlappedPresenterState.Maximized) presenter.Restore(); else presenter.Maximize(); });
        var name = new TextBlock { Text = Environment.UserName, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Right };
        var email = new TextBlock { Text = "", FontSize = 10, Opacity = .78, HorizontalAlignment = HorizontalAlignment.Right };
        var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        details.Children.Add(name);
        details.Children.Add(email);
        var avatar = new PersonPicture { Width = 30, Height = 30, DisplayName = name.Text };
        var profile = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 8, 0, 0) };
        profile.Children.Add(details);
        profile.Children.Add(avatar);
        body.Children.Add(profile);
        root.Loaded += async (_, _) => await LoadProfileAsync(name, email, avatar);
        Grid.SetRow(tiles, 1);
        body.Children.Add(tiles);
        for (var column = 0; column < Columns; column++) tiles.ColumnDefinitions.Add(new() { Width = new(82) });
        for (var row = 0; row < Rows; row++) tiles.RowDefinitions.Add(new() { Height = new(98) });
        foreach (var arrow in new[] { previous, next })
        {
            var forward = arrow == next;
            arrow.HorizontalAlignment = forward ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            arrow.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(arrow, forward ? "Next page" : "Previous page");
            arrow.Click += (_, _) => { page += forward ? 1 : -1; ArrangeTiles(); };
            Grid.SetRow(arrow, 1);
            body.Children.Add(arrow);
        }
        Grid.SetRow(status, 1);
        body.Children.Add(status);
        var searchPill = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(searchPill, 2);
        search.RequestedTheme = ElementTheme.Light;
        search.Template = (ControlTemplate)Microsoft.UI.Xaml.Markup.XamlReader.Load("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" TargetType="TextBox">
                <Border Background="{TemplateBinding Background}" CornerRadius="14">
                    <ScrollViewer x:Name="ContentElement"
                        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                        Margin="{TemplateBinding Padding}"
                        VerticalAlignment="Center"
                        HorizontalScrollBarVisibility="Hidden"
                        VerticalScrollBarVisibility="Hidden"
                        HorizontalScrollMode="Enabled"
                        VerticalScrollMode="Disabled"
                        ZoomMode="Disabled" IsTabStop="False" />
                </Border>
            </ControlTemplate>
            """);
        AutomationProperties.SetName(search, "Search applications");
        searchPill.Children.Add(search);
        var prompt = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        var ink = new SolidColorBrush(Colors.DimGray);
        prompt.Children.Add(new FontIcon { Glyph = "\uE721", FontSize = 10, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
        prompt.Children.Add(new TextBlock { Text = "Search", FontSize = 10, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
        searchPill.Children.Add(prompt);
        search.GotFocus += (_, _) => { prompt.Visibility = Visibility.Collapsed; ResizeSearch(); };
        search.LostFocus += (_, _) => { prompt.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; ResizeSearch(); };
        body.Children.Add(searchPill);
        var dismiss = new Button { Content = new FontIcon { Glyph = "\uE7E8", FontSize = 13 }, Width = 28, Height = 28, MinWidth = 0, MinHeight = 0, Padding = new(0), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new(0) };
        AutomationProperties.SetName(dismiss, "Close launcher");
        dismiss.Click += (_, _) => Close();
        Grid.SetRow(dismiss, 2);
        body.Children.Add(dismiss);

        PopulateApplications(service, HubApplicationCatalog.Combine(service.LatestSnapshot?.Applications ?? [], []));
        void UpdateCatalog(ApplicationSnapshot catalog)
        {
            if (closed) return;
            catalogLoading = false;
            catalogWarning = catalog.Warning;
            PopulateApplications(service, HubApplicationCatalog.Combine(service.LatestSnapshot?.Applications ?? [], catalog.Applications));
        }
        var catalogStarted = false;
        root.Loaded += async (_, _) =>
        {
            if (catalogStarted) return;
            catalogStarted = true;
            try
            {
                var catalog = await HubApplicationCatalog.ReadAsync(catalogLifetime.Token,
                    metadata => DispatcherQueue.TryEnqueue(() => UpdateCatalog(metadata)));
                UpdateCatalog(catalog);
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (closed) return;
                catalogLoading = false;
                System.Diagnostics.Debug.WriteLine($"Hub application discovery failed: {error}");
                catalogWarning = "Applications unavailable. Close and reopen Doky Hub to retry.";
                ArrangeTiles();
            }
        };
        search.TextChanged += (_, _) => { prompt.Visibility = search.Text.Length == 0 && search.FocusState == FocusState.Unfocused ? Visibility.Visible : Visibility.Collapsed; page = 0; ResizeSearch(); ArrangeTiles(); };
        root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) => { if (e.Key == VirtualKey.Escape) { e.Handled = true; Close(); } }), true);
        Content = root;
        host = new(WinRT.Interop.WindowNative.GetWindowHandle(this)) { EnableHostBackdropBrush = true, UseDockLayeredTransparency = true };
        host.Configure();
        openingTimeout = DispatcherQueue.CreateTimer();
        openingTimeout.Interval = TimeSpan.FromMilliseconds(750);
        openingTimeout.IsRepeating = false;
        openingTimeout.Tick += (_, _) => RevealOpeningContent(false);
        backdrop.RenderingModeChanged += BackdropReady;
        SystemBackdrop = backdrop;
        root.SizeChanged += (_, _) => backdrop.SetBounds(root.ActualWidth, root.ActualHeight, Math.Max(0, root.ActualWidth - Gutter * 2), Math.Max(0, root.ActualHeight - Gutter * 2), Gutter, root.XamlRoot?.RasterizationScale ?? 1, 1);
        Closed += (_, _) => { closed = true; openingTimeout.Stop(); catalogLifetime.Cancel(); catalogLifetime.Dispose(); CompositionTarget.Rendering -= RevealOpeningFrame; backdrop.RenderingModeChanged -= BackdropReady; root.Loaded -= EntranceLoaded; entranceBatch?.Dispose(); entranceTrack?.Dispose(); backdrop.StopPresentationAnimation(); searchResize?.Stop(); searchResize = null; SystemBackdrop = null; host.Dispose(); };
    }

    private void PopulateApplications(WindowsApplicationService service, IEnumerable<DockApplication> applications)
    {
        tiles.Children.Clear();
        entries.Clear();
        var animateHover = new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
        var labelFont = new FontFamily("SF Pro Text, SF Pro, Inter, Segoe UI");
        foreach (var app in applications)
        {
            var icon = new AdaptiveAppIcon(34, 1, false);
            icon.SetIcon(app.Icon);
            var label = new TextBlock { Text = app.Name, FontSize = 10, FontFamily = labelFont, FontWeight = Microsoft.UI.Text.FontWeights.Medium, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(icon);
            stack.Children.Add(label);
            var tile = new Button { Content = stack, Width = 82, Height = 88, Padding = new(3), BorderThickness = new(0), Background = new SolidColorBrush(Colors.Transparent), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            tile.Resources["ButtonBackgroundPointerOver"] = tile.Background;
            tile.Resources["ButtonBorderBrushPointerOver"] = tile.Background;
            tile.Resources["ButtonForegroundPointerOver"] = tile.Foreground;
            icon.CenterPoint = new System.Numerics.Vector3(17, 17, 0);
            if (animateHover)
                icon.ScaleTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(150) };
            tile.PointerEntered += (_, _) => icon.Scale = new System.Numerics.Vector3(1.10f, 1.10f, 1);
            tile.PointerExited += (_, _) => icon.Scale = System.Numerics.Vector3.One;
            AutomationProperties.SetName(tile, app.Name);
            tile.Click += async (_, _) =>
            {
                var owner = WinRT.Interop.WindowNative.GetWindowHandle(this);
                var opened = app.IsRunning || app.IsPinned ? service.LaunchOrActivate(app, owner) : await service.LaunchAsync(app, owner);
                if (closed) return;
                if (opened) Close();
                else { status.Text = $"Could not open {app.Name}"; status.Visibility = Visibility.Visible; }
            };
            tiles.Children.Add(tile);
            entries.Add((app, tile));
        }
        ArrangeTiles();
    }

    private void ResizeSearch()
    {
        searchMeasure.Text = search.Text;
        searchMeasure.FontFamily = search.FontFamily;
        searchMeasure.FontSize = search.FontSize;
        searchMeasure.FontWeight = search.FontWeight;
        searchMeasure.Measure(new global::Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var target = Math.Clamp(searchMeasure.DesiredSize.Width + 38, search.FocusState == FocusState.Unfocused ? 82 : 112, 260);
        var current = search.ActualWidth > 0 ? search.ActualWidth : search.Width;
        searchResize?.Stop();
        searchResize = null;
        search.Width = target;
        if (Math.Abs(current - target) < .5 ||
            !new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return;

        var animation = new DoubleAnimation
        {
            From = current,
            To = target,
            Duration = TimeSpan.FromMilliseconds(180),
            EnableDependentAnimation = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, search);
        Storyboard.SetTargetProperty(animation, "Width");
        searchResize = new Storyboard();
        searchResize.Children.Add(animation);
        searchResize.Begin();
    }
    private void ArrangeTiles()
    {

        var matches = 0;
        var query = search.Text.Trim();
        foreach (var (app, tile) in entries)
        {
            var match = app.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase);
            var slot = matches - page * Columns * Rows;
            var visible = match && slot >= 0 && slot < Columns * Rows;
            tile.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (match) matches++;
            if (!visible) continue;
            Grid.SetColumn(tile, slot % Columns);
            Grid.SetRow(tile, slot / Columns);
        }
        previous.Visibility = page > 0 ? Visibility.Visible : Visibility.Collapsed;
        next.Visibility = matches > (page + 1) * Columns * Rows ? Visibility.Visible : Visibility.Collapsed;
        status.Text = catalogLoading && matches == 0 ? "Loading applications…"
            : entries.Count == 0 ? catalogWarning ?? "No applications found" : "No matching applications";
        status.Visibility = matches == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task LoadProfileAsync(TextBlock name, TextBlock email, PersonPicture avatar)
    {
        try
        {
            var cached = await Task.Run(WindowsProfileEmail.ReadCurrentUser);
            if (closed) return;
            if (cached is not null) email.Text = cached;
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            System.Diagnostics.Debug.WriteLine("Windows account cache unavailable.");
        }
        try
        {
            var user = User.GetDefault();
            var values = await user.GetPropertiesAsync(new[] { KnownUserProperties.DisplayName, KnownUserProperties.PrincipalName });
            if (closed) return;
            if (values.TryGetValue(KnownUserProperties.DisplayName, out var display) && display is string fullName && !string.IsNullOrWhiteSpace(fullName))
                avatar.DisplayName = name.Text = fullName;
            if (values.TryGetValue(KnownUserProperties.PrincipalName, out var principal) && principal is string address && WindowsProfileEmail.IsAddress(address))
            {
                email.Text = address;
                email.Visibility = Visibility.Visible;
            }
            var picture = await user.GetPictureAsync(UserPictureSize.Size64x64);
            if (closed || picture is null) return;
            using var stream = await picture.OpenReadAsync();
            if (closed) return;
            var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            await image.SetSourceAsync(stream);
            if (!closed) avatar.ProfilePicture = image;
        }
        catch (Exception error)
        {
            System.Diagnostics.Debug.WriteLine($"Launcher profile unavailable: {error.Message}");
        }
    }

    private void EntranceLoaded(object sender, RoutedEventArgs args)
    {
        root.Loaded -= EntranceLoaded;
        QueueOpeningFrame();
    }

    private void BackdropReady(object? sender, EventArgs args)
    {
        if (root.IsLoaded) QueueOpeningFrame();
    }

    private void QueueOpeningFrame()
    {
        if (closed || !waitingForFirstFrame) return;
        CompositionTarget.Rendering -= RevealOpeningFrame;
        CompositionTarget.Rendering += RevealOpeningFrame;
    }

    private void RevealOpeningFrame(object? sender, object args)
    {
        if (++openingFrames < 2) return;
        RevealOpeningContent(true);
    }

    private void RevealOpeningContent(bool animate)
    {
        if (closed || !waitingForFirstFrame) return;
        CompositionTarget.Rendering -= RevealOpeningFrame;
        openingTimeout.Stop();
        waitingForFirstFrame = false;
        host.TrySetLayeredOpacity(255);
        if (entranceContent is not null)
            ElementCompositionPreview.GetElementVisual(entranceContent).Opacity = 1;
        if (animate && new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            try { AnimateEntrance(); }
            catch (Exception error) when (OptionalComposition.IsRenderingFailure(error))
            {
                StartupDiagnostics.Write("Hub entrance animation unavailable", error);
                entranceTrack?.Dispose(); entranceTrack = null;
                entranceBatch?.Dispose(); entranceBatch = null;
                if (entranceContent is not null)
                {
                    var visual = ElementCompositionPreview.GetElementVisual(entranceContent);
                    visual.TransformMatrix = Matrix4x4.Identity;
                    visual.Opacity = 1;
                }
            }
        }
    }

    private void AnimateEntrance()
    {
        if (closed || entranceContent is null) return;
        var visual = ElementCompositionPreview.GetElementVisual(entranceContent);

        var center = new Vector3((float)root.ActualWidth / 2, (float)root.ActualHeight / 2, 0);
        var frames = new PopupCompositionFrame[25];

        for (var i = 0; i < frames.Length; i++)
        {
            var t = i / (float)(frames.Length - 1);
            var progress = 1 - MathF.Pow(1 - t, 4);

            frames[i] = new(Matrix4x4.CreateScale(.94f + .06f * progress, .94f + .06f * progress, 1, center)
                * Matrix4x4.CreateTranslation(0, 18 * (1 - progress), 0), Math.Min(1, t * 5));

        }
        var duration = TimeSpan.FromMilliseconds(480);
        entranceTrack = new(visual);

        entranceBatch = visual.Compositor.CreateScopedBatch(Microsoft.UI.Composition.CompositionBatchTypes.Animation);
        entranceTrack.Start(frames, duration);


        entranceBatch.Completed += (_, _) =>
        {
            if (closed) return;
            entranceTrack?.Dispose(); entranceTrack = null;
           
            backdrop.StopPresentationAnimation();
            visual.TransformMatrix = Matrix4x4.Identity;
            visual.Opacity = 1;
            backdrop.SetPresentationTransform(Matrix4x4.Identity, 1);
            entranceBatch?.Dispose(); entranceBatch = null;
        };
        entranceBatch.End();
    }
    public void Show(PixelRect area)
    {
        var width = (int)Math.Min(area.Width * .78, area.Height * .82 * 984 / 616);
        var height = (int)(width * 616d / 984);
        AppWindow.MoveAndResize(new(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        host.TrySetLayeredOpacity(0);
        openingFrames = 0;
        waitingForFirstFrame = true;
        openingTimeout.Start();
        root.Loaded += EntranceLoaded;
        if (new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled && entranceContent is not null)
            ElementCompositionPreview.GetElementVisual(entranceContent).Opacity = 0;
        if (root.IsLoaded) QueueOpeningFrame();
        Activate();
        host.ActivateForUserInput();

    }
}
