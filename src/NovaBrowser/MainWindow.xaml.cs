using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace NovaBrowser;

public partial class MainWindow : Window
{
    private bool _initialized;
    private bool _shieldEnabled = true;
    private int _blockedRequests;
    private CoreWebView2Environment? _environment;
    private readonly HashSet<string> _trackerHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "doubleclick.net", "google-analytics.com", "googletagmanager.com", "connect.facebook.net",
        "facebook.net", "pixel.facebook.com", "analytics.twitter.com", "ads-twitter.com",
        "static.ads-twitter.com", "scorecardresearch.com", "quantserve.com", "hotjar.com",
        "segment.io", "api.segment.io", "amplitude.com", "cdn.amplitude.com", "mixpanel.com",
        "api.mixpanel.com", "clarity.ms", "bat.bing.com", "adnxs.com", "adsrvr.org",
        "taboola.com", "outbrain.com", "criteo.com", "branch.io"
    };

    [DllImport("nova_core", EntryPoint = "nova_should_block_host", CallingConvention = CallingConvention.Cdecl)]
    private static extern byte NovaShouldBlockHost([MarshalAs(UnmanagedType.LPUTF8Str)] string host);

    private bool ShouldBlockHost(string host)
    {
        try { return NovaShouldBlockHost(host) != 0; }
        catch (DllNotFoundException) { return IsKnownTrackerFallback(host); }
        catch (EntryPointNotFoundException) { return IsKnownTrackerFallback(host); }
        catch (BadImageFormatException) { return IsKnownTrackerFallback(host); }
    }

    private bool IsKnownTrackerFallback(string host) =>
        _trackerHosts.Any(domain => host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                                    host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));

    private string ProfileDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOVA", "Browser", "Profiles", "Default");
    private string BookmarkFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOVA", "Browser", "bookmarks.json");
    private WebView2? ActiveBrowser => (BrowserTabs.SelectedItem as TabItem)?.Tag as WebView2;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeBrowserAsync();
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            Directory.CreateDirectory(ProfileDirectory);
            _environment = await CoreWebView2Environment.CreateAsync(null, ProfileDirectory);
            _initialized = true;
            await CreateTabAsync("https://duckduckgo.com");
            UpdateStatus();
        }
        catch (Exception ex)
        {
            StatusText.Text = "BROWSER ENGINE UNAVAILABLE";
            MessageBox.Show("NØVA could not initialize WebView2. Install or update Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task CreateTabAsync(string? initialUrl = null)
    {
        if (_environment is null) return;
        var browser = new WebView2();
        var surface = new Grid();
        var start = BuildStartPage(browser);
        surface.Children.Add(browser);
        surface.Children.Add(start);
        var tab = new TabItem { Tag = browser, Content = surface, Header = MakeTabHeader("New tab") };
        BrowserTabs.Items.Add(tab);
        tab.Header = MakeClosableTabHeader(tab, "New tab");
        BrowserTabs.SelectedItem = tab;
        try
        {
            await browser.EnsureCoreWebView2Async(_environment);
            var core = browser.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsPinchZoomEnabled = true;
            core.Settings.IsStatusBarEnabled = false;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
            core.NavigationStarting += (_, e) => Dispatcher.Invoke(() =>
            {
                if (BrowserTabs.SelectedItem == tab) AddressBox.Text = e.Uri;
                SetTabTitle(tab, "Loading…");
                UpdateStatus();
            });
            core.NavigationCompleted += (_, _) => Dispatcher.Invoke(() =>
            {
                if (BrowserTabs.SelectedItem == tab) AddressBox.Text = browser.Source?.ToString() ?? "";
                SetTabTitle(tab, GetPageTitle(browser));
                UpdateStatus();
            });
            if (!string.IsNullOrWhiteSpace(initialUrl)) NavigateIn(browser, initialUrl);
        }
        catch (Exception ex)
        {
            SetTabTitle(tab, "Unavailable");
            MessageBox.Show("This tab could not initialize.\n\n" + ex.Message, "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private UIElement BuildStartPage(WebView2 browser)
    {
        var panel = new Grid { Background = System.Windows.Media.Brushes.Transparent, Visibility = Visibility.Visible };
        var stack = new StackPanel { Width = 620, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new TextBlock { Text = "NØVA", FontFamily = new System.Windows.Media.FontFamily("Barlow Condensed"), FontSize = 76, FontWeight = FontWeights.ExtraBold, HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(new TextBlock { Text = "PRIVATE BY DESIGN. SECURE BY DEFAULT.", FontSize = 10, Foreground = System.Windows.Media.Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,0,0,34) });
        var input = new TextBox { Height = 54, FontSize = 16, Padding = new Thickness(20,14,20,14), VerticalContentAlignment = VerticalAlignment.Center };
        input.Text = "Search privately or enter an address";
        input.GotKeyboardFocus += (_, _) => { if (input.Text.StartsWith("Search privately")) input.Clear(); };
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { NavigateIn(browser, input.Text); e.Handled = true; } };
        stack.Children.Add(input);
        stack.Children.Add(new TextBlock { Text = "DUCKDUCKGO · LOCAL PROFILE · TRACKER DOMAIN FILTER", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0,24,0,0), Foreground = System.Windows.Media.Brushes.Gray, FontSize = 10 });
        panel.Children.Add(stack);
        browser.Visibility = Visibility.Collapsed;
        return panel;
    }

    private static FrameworkElement MakeTabHeader(string title)
    {
        var grid = new StackPanel { Orientation = Orientation.Horizontal };
        grid.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 150, TextTrimming = TextTrimming.CharacterEllipsis });
        return grid;
    }

    private FrameworkElement MakeClosableTabHeader(TabItem tab, string title)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 145, TextTrimming = TextTrimming.CharacterEllipsis });
        var close = new Button { Content = "×", Width = 20, Height = 20, Padding = new Thickness(0), Margin = new Thickness(8, 0, 0, 0), ToolTip = "Close tab" };
        close.Click += (_, _) => CloseTab(tab);
        panel.Children.Add(close);
        return panel;
    }

    private void CloseTab(TabItem tab)
    {
        if (tab.Tag is WebView2 view) view.Dispose();
        BrowserTabs.Items.Remove(tab);
        if (BrowserTabs.Items.Count == 0) _ = CreateTabAsync();
    }

    private static string GetPageTitle(WebView2 browser)
    {
        try { return string.IsNullOrWhiteSpace(browser.CoreWebView2.DocumentTitle) ? "New tab" : browser.CoreWebView2.DocumentTitle; }
        catch { return "New tab"; }
    }

    private void SetTabTitle(TabItem tab, string title) => tab.Header = MakeClosableTabHeader(tab, title);

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!_shieldEnabled || !Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri)) return;
        var host = uri.Host;
        if (!ShouldBlockHost(host)) return;
        e.Response = _environment!.CreateWebResourceResponse(null, 403, "Blocked by NØVA Shield", "Content-Type: text/plain");
        Interlocked.Increment(ref _blockedRequests);
        Dispatcher.BeginInvoke(UpdateStatus);
    }

    private void UpdateStatus()
    {
        if (!_initialized) return;
        StatusText.Text = _shieldEnabled
            ? $"SHIELD ON · {_blockedRequests} TRACKING REQUESTS BLOCKED · STANDARD ROUTE"
            : "SHIELD OFF · STANDARD ROUTE";
        ShieldButton.Content = _shieldEnabled ? "SHIELD ON" : "SHIELD OFF";
    }

    private static string NormalizeAddress(string input)
    {
        input = input.Trim();
        if (string.IsNullOrWhiteSpace(input)) return "https://duckduckgo.com";
        if (Uri.TryCreate(input, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)) return uri.ToString();
        if (!input.Contains(' ') && input.Contains('.') && Uri.TryCreate("https://" + input, UriKind.Absolute, out var host)) return host.ToString();
        return "https://duckduckgo.com/?q=" + Uri.EscapeDataString(input);
    }

    private void NavigateIn(WebView2 browser, string input)
    {
        if (browser.CoreWebView2 is null) return;
        var target = NormalizeAddress(input);
        browser.Visibility = Visibility.Visible;
        if (browser.Parent is Grid grid && grid.Children.Count > 1) grid.Children[1].Visibility = Visibility.Collapsed;
        browser.CoreWebView2.Navigate(target);
        if (BrowserTabs.SelectedItem is TabItem tab && ReferenceEquals(tab.Tag, browser)) AddressBox.Text = target;
    }

    private void BrowserTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != BrowserTabs) return;
        var browser = ActiveBrowser;
        AddressBox.Text = browser?.Source?.ToString() ?? string.Empty;
        UpdateStatus();
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var control = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

        if (control && e.Key == Key.L)
        {
            AddressBox.Focus();
            AddressBox.SelectAll();
            e.Handled = true;
        }
        else if (control && e.Key == Key.T)
        {
            await CreateTabAsync();
            e.Handled = true;
        }
        else if (control && e.Key == Key.W)
        {
            if (BrowserTabs.SelectedItem is TabItem tab) CloseTab(tab);
            e.Handled = true;
        }
        else if (control && e.Key == Key.Tab)
        {
            if (BrowserTabs.Items.Count > 1)
            {
                var next = (BrowserTabs.SelectedIndex + (shift ? BrowserTabs.Items.Count - 1 : 1)) % BrowserTabs.Items.Count;
                BrowserTabs.SelectedIndex = next;
            }
            e.Handled = true;
        }
        else if (control && e.Key == Key.R)
        {
            ActiveBrowser?.Reload();
            e.Handled = true;
        }
        else if (control && e.Key == Key.D)
        {
            Bookmark_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ActiveBrowser?.CoreWebView2?.Stop();
            e.Handled = true;
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && e.Key == Key.Left)
        {
            Back_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && e.Key == Key.Right)
        {
            Forward_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void AddressBox_KeyDown(object sender, KeyEventArgs e)
    { if (e.Key == Key.Enter && ActiveBrowser is { } browser) { NavigateIn(browser, AddressBox.Text); e.Handled = true; } }

    private async void NewTab_Click(object sender, RoutedEventArgs e) => await CreateTabAsync();
    private void Back_Click(object sender, RoutedEventArgs e) { if (ActiveBrowser?.CanGoBack == true) ActiveBrowser.GoBack(); }
    private void Forward_Click(object sender, RoutedEventArgs e) { if (ActiveBrowser?.CanGoForward == true) ActiveBrowser.GoForward(); }
    private void Reload_Click(object sender, RoutedEventArgs e) => ActiveBrowser?.Reload();
    private void Stop_Click(object sender, RoutedEventArgs e) => ActiveBrowser?.CoreWebView2?.Stop();

    private async void Home_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveBrowser is null) return;
        var browser = ActiveBrowser;
        browser.Visibility = Visibility.Collapsed;
        if (browser.Parent is Grid grid && grid.Children.Count > 1) grid.Children[1].Visibility = Visibility.Visible;
        AddressBox.Text = "";
        await Task.CompletedTask;
    }

    private void Shield_Click(object sender, RoutedEventArgs e) { _shieldEnabled = !_shieldEnabled; UpdateStatus(); }

    private void Bookmark_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveBrowser?.Source is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BookmarkFile)!);
            var entries = File.Exists(BookmarkFile) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(BookmarkFile)) ?? new() : new List<string>();
            var current = ActiveBrowser.Source.ToString();
            if (!entries.Contains(current, StringComparer.OrdinalIgnoreCase)) entries.Add(current);
            var temporaryFile = BookmarkFile + ".tmp";
            File.WriteAllText(temporaryFile, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporaryFile, BookmarkFile, true);
            StatusText.Text = "BOOKMARK SAVED LOCALLY";
        }
        catch (Exception ex) { MessageBox.Show("Could not save bookmark.\n\n" + ex.Message, "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async void ClearData_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized || ActiveBrowser?.CoreWebView2 is null) return;
        var answer = MessageBox.Show("Clear cookies, cached files, browsing history and site storage for this NØVA profile? This signs you out of websites.", "Clear browsing data", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            foreach (TabItem tab in BrowserTabs.Items)
                if (tab.Tag is WebView2 view && view.CoreWebView2 is not null)
                    view.CoreWebView2.Stop();

            await ActiveBrowser.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile);
            _blockedRequests = 0;
            UpdateStatus();
            MessageBox.Show("Browsing data for this profile has been cleared.", "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show("Could not clear browsing data.\n\n" + ex.Message, "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (TabItem tab in BrowserTabs.Items)
            if (tab.Tag is WebView2 view) view.Dispose();
        base.OnClosed(e);
    }
}