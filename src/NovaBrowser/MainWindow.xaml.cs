using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;

namespace NovaBrowser;

public partial class MainWindow : Window
{
    private bool _initialized;
    private bool _shieldEnabled = true;
    private int _blockedRequests;
    private readonly HashSet<string> _trackerHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "doubleclick.net", "google-analytics.com", "googletagmanager.com",
        " googletagmanager.com", "connect.facebook.net", "facebook.net",
        "pixel.facebook.com", "analytics.twitter.com", "ads-twitter.com",
        "static.ads-twitter.com", "scorecardresearch.com", "quantserve.com",
        "hotjar.com", "segment.io", "api.segment.io", "amplitude.com",
        "cdn.amplitude.com", "mixpanel.com", "api.mixpanel.com",
        "clarity.ms", "bat.bing.com", "adnxs.com", "adsrvr.org",
        "taboola.com", "outbrain.com", "criteo.com", "branch.io"
    };

    private string ProfileDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NOVA", "Browser", "Profiles", "Default");

    private string BookmarkFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NOVA", "Browser", "bookmarks.json");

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
            var environment = await CoreWebView2Environment.CreateAsync(null, ProfileDirectory);
            await Browser.EnsureCoreWebView2Async(environment);
            var core = Browser.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsPinchZoomEnabled = true;
            core.Settings.IsStatusBarEnabled = false;

            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnWebResourceRequested;
            core.NavigationStarting += (_, e) =>
            {
                Dispatcher.Invoke(() =>
                {
                    AddressBox.Text = e.Uri;
                    StatusText.Text = _shieldEnabled
                        ? $"SHIELD ON · {_blockedRequests} BLOCKED"
                        : "SHIELD OFF · STANDARD CONNECTION";
                });
            };
            core.NavigationCompleted += (_, _) =>
                Dispatcher.Invoke(() =>
                {
                    AddressBox.Text = Browser.Source?.ToString() ?? "";
                    UpdateStatus();
                });

            Browser.Source = new Uri("https://duckduckgo.com");
            _initialized = true;
            UpdateStatus();
        }
        catch (Exception ex)
        {
            StatusText.Text = "BROWSER ENGINE UNAVAILABLE";
            MessageBox.Show("NØVA could not initialize the browser engine. Install or update Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        if (!_shieldEnabled || !Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out var uri))
            return;

        var host = uri.Host;
        if (!_trackerHosts.Any(domain =>
                host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)))
            return;

        e.Response = Browser.CoreWebView2.Environment.CreateWebResourceResponse(
            null, 403, "Blocked by NØVA Shield", "Content-Type: text/plain");
        Interlocked.Increment(ref _blockedRequests);
        Dispatcher.BeginInvoke(UpdateStatus);
    }

    private void UpdateStatus()
    {
        if (!_initialized) return;
        StatusText.Text = _shieldEnabled
            ? $"SHIELD ON · {_blockedRequests} TRACKING REQUESTS BLOCKED · STANDARD ROUTE"
            : "SHIELD OFF · STANDARD ROUTE";
    }

    private static string NormalizeAddress(string input)
    {
        input = input.Trim();
        if (string.IsNullOrWhiteSpace(input)) return "https://duckduckgo.com";
        if (Uri.TryCreate(input, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return uri.ToString();
        if (!input.Contains(' ') && input.Contains('.') &&
            Uri.TryCreate("https://" + input, UriKind.Absolute, out var host))
            return host.ToString();
        return "https://duckduckgo.com/?q=" + Uri.EscapeDataString(input);
    }

    private void Navigate(string value)
    {
        if (!_initialized) return;
        StartPanel.Visibility = Visibility.Collapsed;
        Browser.Visibility = Visibility.Visible;
        var target = NormalizeAddress(value);
        AddressBox.Text = target;
        Browser.CoreWebView2.Navigate(target);
    }

    private void AddressBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Navigate(AddressBox.Text); e.Handled = true; }
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Navigate(SearchBox.Text); e.Handled = true; }
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    { if (_initialized && Browser.CanGoBack) Browser.GoBack(); }

    private void Forward_Click(object sender, RoutedEventArgs e)
    { if (_initialized && Browser.CanGoForward) Browser.GoForward(); }

    private void Reload_Click(object sender, RoutedEventArgs e)
    { if (_initialized) Browser.Reload(); }

    private void Stop_Click(object sender, RoutedEventArgs e)
    { if (_initialized) Browser.CoreWebView2.Stop(); }

    private void Home_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;
        StartPanel.Visibility = Visibility.Visible;
        Browser.Visibility = Visibility.Collapsed;
        SearchBox.Text = "";
        SearchBox.Focus();
    }

    private void NewTab_Click(object sender, RoutedEventArgs e) => Home_Click(sender, e);

    private void Shield_Click(object sender, RoutedEventArgs e)
    {
        _shieldEnabled = !_shieldEnabled;
        ShieldButton.Content = _shieldEnabled ? "SHIELD ON" : "SHIELD OFF";
        UpdateStatus();
    }

    private void Bookmark_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized || Browser.Source is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BookmarkFile)!);
            var entries = File.Exists(BookmarkFile)
                ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(BookmarkFile)) ?? new()
                : new List<string>();
            var current = Browser.Source.ToString();
            if (!entries.Contains(current, StringComparer.OrdinalIgnoreCase))
                entries.Add(current);
            File.WriteAllText(BookmarkFile, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
            StatusText.Text = "BOOKMARK SAVED LOCALLY";
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not save bookmark.\n\n" + ex.Message, "NØVA Browser",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void ClearData_Click(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;
        var answer = MessageBox.Show(
            "Clear cookies, cached files, browsing history and site storage for this NØVA profile? This will sign you out of websites.",
            "Clear browsing data", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            await Browser.CoreWebView2.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.All);
            _blockedRequests = 0;
            UpdateStatus();
            MessageBox.Show("Browsing data for this profile has been cleared.", "NØVA Browser",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not clear all browsing data.\n\n" + ex.Message, "NØVA Browser",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Network_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Current route: Standard (direct). Tor routing is not integrated in this build. The browser will not label a connection as Tor or anonymous until routing and leak tests are implemented.",
            "NØVA Network", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
