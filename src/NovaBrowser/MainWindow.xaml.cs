using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;

namespace NovaBrowser;

public partial class MainWindow : Window
{
    private bool _initialized;
    private bool _shieldEnabled = true;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await InitializeBrowserAsync();
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            var profile = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NOVA", "Browser", "Profiles", "Default");
            Directory.CreateDirectory(profile);
            var environment = await CoreWebView2Environment.CreateAsync(null, profile);
            await Browser.EnsureCoreWebView2Async(environment);
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            Browser.CoreWebView2.Settings.IsPasswordAutosaveEnabled = false;
            Browser.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
            Browser.CoreWebView2.Settings.IsPinchZoomEnabled = true;
            Browser.CoreWebView2.NavigationStarting += (_, e) =>
            {
                Dispatcher.Invoke(() => AddressBox.Text = e.Uri);
                StatusText.Text = "STANDARD CONNECTION";
            };
            Browser.CoreWebView2.NavigationCompleted += (_, _) =>
                Dispatcher.Invoke(() => AddressBox.Text = Browser.Source?.ToString() ?? "");
            Browser.Source = new Uri("https://duckduckgo.com");
            _initialized = true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "BROWSER ENGINE UNAVAILABLE";
            MessageBox.Show("NØVA could not initialize the browser engine. Install or update Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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

    private void NewTab_Click(object sender, RoutedEventArgs e)
    {
        StartPanel.Visibility = Visibility.Visible;
        Browser.Visibility = Visibility.Collapsed;
        SearchBox.Text = "";
        SearchBox.Focus();
    }

    private void Shield_Click(object sender, RoutedEventArgs e)
    {
        _shieldEnabled = !_shieldEnabled;
        StatusText.Text = _shieldEnabled
            ? "SHIELD INDICATOR ONLY — FILTERS NOT YET IMPLEMENTED"
            : "PROTECTION FILTERS NOT YET IMPLEMENTED";
        MessageBox.Show("The tracker-blocking engine is not implemented in this preview. This control does not currently block trackers.",
            "NØVA Shield — Preview", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Network_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show("Network mode: Standard. Tor and proxy routing are not yet integrated. NØVA will never claim Tor protection until the route is implemented and verified.",
            "NØVA Network", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
