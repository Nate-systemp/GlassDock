using System.Runtime.InteropServices;
using System.Text.Json;
using GlassDock.App.Controls;
using GlassDock.Core.Applications;
using GlassDock.Core.Settings;
using GlassDock.Windows.Applications;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace GlassDock.App.Desktop;

public sealed partial class SettingsWindow
{
    private void RefreshCustomIconApps()
    {
        var previous = (CustomIconAppBox.SelectedItem as DockApplication)?.Id;
        var apps = applicationService.GetPinnedApplications();
        CustomIconAppBox.ItemsSource = apps;
        CustomIconAppBox.SelectedItem = apps.FirstOrDefault(app => app.Id == previous) ?? apps.FirstOrDefault();
        UpdateCustomIconSelection();
    }

    private void UpdateCustomIconSelection()
    {
        if (closed) return;
        var app = CustomIconAppBox.SelectedItem as DockApplication;
        var choice = app is null ? null : settingsSession.Current.CustomAppIcons.GetValueOrDefault(app.Identity.Key);
        BrowseAppIconsButton.IsEnabled = app is not null;
        ImportAppIconButton.IsEnabled = app is not null;
        OriginalAppIconButton.IsEnabled = app is not null && choice?.UseOriginal != true;
        ClearAppIconButton.IsEnabled = choice is not null;
        CustomIconCredit.Text = app is null ? "Pin an app to choose its icon here." :
            choice is null ? "Using Doky’s automatic icon." :
            choice.UseOriginal ? "Using the original Windows icon." :
            choice.Imported ? "Using an imported PNG." :
            choice.Creator.Length == 0 ? "Selected from macOSicons.com." : $"macOSicons.com · {choice.Creator}";
    }

    private void RefreshCustomIconAppsClick(object sender, RoutedEventArgs e) => RefreshCustomIconApps();

    private void CustomIconAppChanged(object sender, SelectionChangedEventArgs e) => UpdateCustomIconSelection();

    private async void AppIconStyleChanged(object sender, SelectionChangedEventArgs e)
    {
        if (populating || !shellReady || saving || closed || AppIconStyleBox.SelectedIndex < 0) return;
        var style = (AppIconStyle)AppIconStyleBox.SelectedIndex;
        if (style == settingsSession.Current.AppIconStyle) return;
        await SaveRecoverySettingsAsync(settingsSession.Current with { AppIconStyle = style }, "App icon style saved.");
        if (!closed) Populate(settingsSession.Current);
    }

    private async void ClearAppIconClick(object sender, RoutedEventArgs e)
    {
        if (saving || closed || CustomIconAppBox.SelectedItem is not DockApplication app) return;
        var current = settingsSession.Current;
        var selections = new Dictionary<string, CustomAppIcon>(current.CustomAppIcons, StringComparer.Ordinal);
        if (!selections.Remove(app.Identity.Key, out var old)) return;
        await SaveRecoverySettingsAsync(current with { CustomAppIcons = selections }, $"Automatic icon restored for {app.Name}.");
        DeleteUnusedIcon(old.Asset);
    }

    private async void OriginalAppIconClick(object sender, RoutedEventArgs e)
    {
        if (saving || closed || CustomIconAppBox.SelectedItem is not DockApplication app || !CanAddIconPreference(app)) return;
        var current = settingsSession.Current;
        var selections = new Dictionary<string, CustomAppIcon>(current.CustomAppIcons, StringComparer.Ordinal);
        var previous = selections.GetValueOrDefault(app.Identity.Key);
        selections[app.Identity.Key] = new(Guid.Empty, "", UseOriginal: true);
        await SaveRecoverySettingsAsync(current with { CustomAppIcons = selections }, $"Original icon saved for {app.Name}.");
        if (previous is not null) DeleteUnusedIcon(previous.Asset);
    }

    private bool CanAddIconPreference(DockApplication app)
    {
        if (settingsSession.Current.CustomAppIcons.Count < 64 ||
            settingsSession.Current.CustomAppIcons.ContainsKey(app.Identity.Key)) return true;
        SetStatus("Remove an icon preference before adding another. Doky can save up to 64.", false);
        return false;
    }

    private async void ImportAppIconClick(object sender, RoutedEventArgs e)
    {
        if (saving || closed || CustomIconAppBox.SelectedItem is not DockApplication app || !CanAddIconPreference(app)) return;
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
            picker.FileTypeFilter.Add(".png");
            var result = await picker.PickSingleFileAsync();
            if (result is null || closed || saving || shutdown.IsRequested) return;
            await using var file = File.OpenRead(result.Path);
            if (file.Length is < 1 or > 1024 * 1024)
                throw new InvalidDataException("Choose a PNG no larger than 1 MB.");
            var bytes = new byte[(int)file.Length];
            await file.ReadExactlyAsync(bytes, shutdown.CancellationToken);
            await SaveSelectedIconAsync(app, bytes, "", imported: true);
        }
        catch (OperationCanceledException) when (shutdown.IsRequested) { }
        catch (InvalidDataException error) { if (!closed) SetStatus(error.Message, false); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException or InvalidOperationException)
        { if (!closed) SetStatus("Couldn’t open that PNG.", false); }
    }

    private async void BrowseAppIconsClick(object sender, RoutedEventArgs e)
    {
        if (saving || closed || CustomIconAppBox.SelectedItem is not DockApplication app || !CanAddIconPreference(app)) return;
        try
        {
            var result = await ChooseMacIconAsync(app.Name);
            if (result is { } choice)
                await SaveSelectedIconAsync(app, choice.Png, choice.Icon.Creator, imported: false);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException)
        { if (!closed) SetStatus("Couldn’t open the icon browser.", false); }
    }

    private async Task SaveSelectedIconAsync(DockApplication app, byte[] png, string creator, bool imported)
    {
        if (closed || saving || shutdown.IsRequested || !CanAddIconPreference(app)) return;
        try
        {
            saving = true;
            Guid asset;
            try { asset = await CustomAppIconFiles.SaveAsync(png, shutdown.CancellationToken); }
            finally { saving = false; }
            if (closed || shutdown.IsRequested) { CustomAppIconFiles.Delete(asset); return; }

            var current = settingsSession.Current;
            var selections = new Dictionary<string, CustomAppIcon>(current.CustomAppIcons, StringComparer.Ordinal);
            var previous = selections.GetValueOrDefault(app.Identity.Key);
            selections[app.Identity.Key] = new(asset, creator, Imported: imported);
            await SaveRecoverySettingsAsync(current with { AppIconStyle = AppIconStyle.Custom, CustomAppIcons = selections },
                $"Custom icon saved for {app.Name}.");
            if (!closed && !shutdown.IsRequested)
            {
                DeleteUnusedIcon(asset);
                if (previous is not null) DeleteUnusedIcon(previous.Asset);
            }
        }
        catch (OperationCanceledException) when (shutdown.IsRequested) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or COMException or InvalidOperationException)
        {
            if (!closed) SetStatus("Doky couldn’t save that icon. The previous icon is still available.", false);
        }
    }

    private void DeleteUnusedIcon(Guid asset)
    {
        if (asset != Guid.Empty && !closed && !shutdown.IsRequested &&
            !settingsSession.Current.CustomAppIcons.Values.Any(icon => icon.Asset == asset))
            CustomAppIconFiles.Delete(asset);
    }

    private async Task<(MacIconResult Icon, byte[] Png)?> ChooseMacIconAsync(string appName)
    {
        using var catalog = new MacIconCatalog();
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(shutdown.CancellationToken);
        var token = lifetime.Token;
        var query = new TextBox { Header = "App name", Text = appName.Length <= 100 ? appName : appName[..100], MaxLength = 100 };
        var key = new PasswordBox { Header = "Your macOSicons API key", MaxLength = 512 };
        var search = new Button { Content = "Search", HorizontalAlignment = HorizontalAlignment.Left };
        var status = new TextBlock { Text = "Search by app name to preview available icons.", TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("SecondaryBrush") };
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var results = new StackPanel { Spacing = 6 };
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new HyperlinkButton { Content = "Get a free macOSicons API key",
            NavigateUri = new("https://macosicons.com/developers"), Padding = new(0) });
        content.Children.Add(key);
        content.Children.Add(query);
        content.Children.Add(search);
        content.Children.Add(status);
        content.Children.Add(new ScrollViewer { MaxHeight = 230, Content = results, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        content.Children.Add(new TextBlock { Text = "Icons belong to their creators. Keep the credit and don’t resell them.",
            FontSize = 12, Foreground = Brush("SecondaryBrush"), TextWrapping = TextWrapping.Wrap });
        var dialog = new ContentDialog { XamlRoot = SettingsRoot.XamlRoot, RequestedTheme = SettingsRoot.RequestedTheme,
            Title = "Choose an app icon", Content = content, PrimaryButtonText = "Use icon", CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close, IsPrimaryButtonEnabled = false };
        (MacIconResult Icon, byte[] Png)? selected = null;
        Button? selectedRow = null;
        search.Click += async (_, _) =>
        {
            if (!search.IsEnabled) return;
            search.IsEnabled = false;
            dialog.IsPrimaryButtonEnabled = false;
            selected = null;
            selectedRow = null;
            results.Children.Clear();
            status.Text = "Searching macOSicons…";
            try
            {
                var matches = await catalog.SearchAsync(query.Text, key.Password, token);
                token.ThrowIfCancellationRequested();
                foreach (var match in matches.OrderByDescending(m => m.AppName.Equals(query.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        var png = await catalog.DownloadAsync(match.Image, token);
                        var preview = await CustomAppIconFiles.DecodePngAsync(png, 96, token);
                        token.ThrowIfCancellationRequested();
                        var image = new AdaptiveAppIcon(46, 1, showTile: false);
                        image.SetIcon(preview);
                        var labels = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                        labels.Children.Add(new TextBlock { Text = match.AppName, TextTrimming = TextTrimming.CharacterEllipsis });
                        labels.Children.Add(new TextBlock { Text = match.Creator.Length == 0 ? "macOSicons.com" : $"macOSicons.com · {match.Creator}",
                            FontSize = 12, Foreground = Brush("SecondaryBrush"), TextTrimming = TextTrimming.CharacterEllipsis });
                        var row = new Grid { ColumnSpacing = 10 };
                        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
                        Grid.SetColumn(labels, 1);
                        row.Children.Add(image);
                        row.Children.Add(labels);
                        var button = new Button { Content = row, HorizontalAlignment = HorizontalAlignment.Stretch,
                            HorizontalContentAlignment = HorizontalAlignment.Stretch };
                        AutomationProperties.SetName(button, labels.Children.OfType<TextBlock>().Last().Text + ", " + match.AppName);
                        button.Click += (_, _) =>
                        {
                            if (selectedRow is not null) selectedRow.ClearValue(Control.BackgroundProperty);
                            selectedRow = button;
                            button.Background = Brush("SelectionBrush");
                            selected = (match, png);
                            dialog.IsPrimaryButtonEnabled = true;
                        };
                        results.Children.Add(button);
                    }
                    catch (Exception error) when (!token.IsCancellationRequested &&
                        error is (IOException or InvalidDataException or HttpRequestException or COMException or OperationCanceledException)) { }
                }
                status.Text = results.Children.Count == 0
                    ? "No available previews. Try a different app name."
                    : "Select an icon, then choose Use icon. Refine the app name to see different matches.";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (InvalidDataException error) { status.Text = error.Message; }
            catch (Exception error) when (error is HttpRequestException or IOException or JsonException or OperationCanceledException)
            { if (!token.IsCancellationRequested) status.Text = "Couldn’t reach macOSicons. Try again."; }
            finally { if (!token.IsCancellationRequested) search.IsEnabled = true; }
        };
        dialog.Closed += (_, _) => lifetime.Cancel();
        try
        {
            return await dialog.ShowAsync() == ContentDialogResult.Primary ? selected : null;
        }
        finally
        {
            key.Password = "";
            results.Children.Clear();
        }
    }
}
