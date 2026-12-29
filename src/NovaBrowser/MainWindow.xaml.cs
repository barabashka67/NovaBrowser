using System.IO;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Wpf;

namespace NovaBrowser;

public partial class MainWindow : Window
{
    private static readonly HttpClient RuntimeHttpClient = new();

    static MainWindow()
    {
        NativeLibrary.SetDllImportResolver(typeof(MainWindow).Assembly, (libraryName, assembly, searchPath) =>
        {
            if (!string.Equals(libraryName, "nova_core", StringComparison.OrdinalIgnoreCase))
                return IntPtr.Zero;

            var target = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NOVA", "Runtime", "nova_core.dll");
            try
            {
                if (!File.Exists(target))
                {
                    using var resource = typeof(MainWindow).Assembly.GetManifestResourceStream("NovaBrowser.native.nova_core.dll");
                    if (resource is null) return IntPtr.Zero;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    var temporary = target + ".new";
                    using (var output = File.Create(temporary)) resource.CopyTo(output);
                    File.Move(temporary, target, true);
                }
                return NativeLibrary.Load(target);
            }
            catch
            {
                return IntPtr.Zero;
            }
        });
    }
    private bool _initialized;
    private readonly bool _isPrivateWindow;
    private readonly string _profileDirectory;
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

    private string ProfileDirectory => _profileDirectory;
    private string BookmarkFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOVA", "Browser", "bookmarks.json");
    private string DownloadDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "NOVA");
    private WebView2? ActiveBrowser => (BrowserTabs.SelectedItem as TabItem)?.Tag as WebView2;

    public MainWindow() : this(false) { }

    public MainWindow(bool privateMode)
    {
        _isPrivateWindow = privateMode;
        _profileDirectory = privateMode
            ? Path.Combine(Path.GetTempPath(), "NOVA", "PrivateSessions", Guid.NewGuid().ToString("N"))
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NOVA", "Browser", "Profiles", "Default");

        InitializeComponent();
        if (_isPrivateWindow)
        {
            Title = "NØVA · Private Session";
            ProfileLabel.Text = "EPHEMERAL PRIVATE PROFILE";
            StatusText.Text = "PRIVATE SESSION · TEMPORARY PROFILE";
        }
        Loaded += async (_, _) => await InitializeBrowserAsync();
    }

    private async Task<bool> EnsureWebView2RuntimeAsync()
    {
        try
        {
            _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
            return true;
        }
        catch
        {
            var installerPath = Path.Combine(Path.GetTempPath(), "NOVA-WebView2Bootstrapper.exe");
            try
            {
                using var response = await RuntimeHttpClient.GetAsync(
                    "https://go.microsoft.com/fwlink/p/?LinkId=2124703",
                    HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using (var output = File.Create(installerPath))
                    await response.Content.CopyToAsync(output);

                using var installer = Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    ArgumentList = { "/silent", "/install" },
                    UseShellExecute = true
                });
                if (installer is null) return false;
                await installer.WaitForExitAsync();

                _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "NØVA needs Microsoft WebView2 Runtime. It could not be installed automatically. Check your internet connection and try again.\n\n" + ex.Message,
                    "NØVA Browser · Web engine setup", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            finally
            {
                try { if (File.Exists(installerPath)) File.Delete(installerPath); } catch { }
            }
        }
    }

    private async Task InitializeBrowserAsync()
    {
        try
        {
            if (!await EnsureWebView2RuntimeAsync())
            {
                StatusText.Text = "WEB ENGINE SETUP REQUIRED";
                return;
            }
            Directory.CreateDirectory(ProfileDirectory);
            Directory.CreateDirectory(DownloadDirectory);
            _environment = await CoreWebView2Environment.CreateAsync(null, ProfileDirectory);
            _initialized = true;
            await CreateTabAsync();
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
            core.DownloadStarting += OnDownloadStarting;
            core.DocumentTitleChanged += (_, _) => Dispatcher.BeginInvoke(() => SetTabTitle(tab, GetPageTitle(browser)));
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
        var panel = new Grid
        {
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 246, 248)),
            Visibility = Visibility.Visible,
            Margin = new Thickness(0)
        };

        var content = new StackPanel
        {
            Width = 850,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        content.Children.Add(new TextBlock
        {
            Text = "NØVA",
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(91, 105, 117)),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        content.Children.Add(new TextBlock
        {
            Text = "A clearer way to browse.",
            FontSize = 38,
            FontWeight = FontWeights.SemiBold,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 33, 43)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 10)
        });
        content.Children.Add(new TextBlock
        {
            Text = "Search the web, open a website, or continue where you left off.",
            FontSize = 14,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(105, 117, 128)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 30)
        });

        var searchCard = new Border
        {
            Background = System.Windows.Media.Brushes.White,
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 227, 232)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(10),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 5,
                Opacity = 0.08,
                Color = System.Windows.Media.Colors.Black
            }
        };
        var searchRow = new Grid();
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var input = new TextBox
        {
            Height = 54,
            FontSize = 16,
            Padding = new Thickness(18, 13, 18, 13),
            VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(36, 49, 60)),
            Text = "Search the web or enter a website address"
        };
        input.GotKeyboardFocus += (_, _) =>
        {
            if (input.Text == "Search the web or enter a website address") input.Clear();
        };
        input.LostKeyboardFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text)) input.Text = "Search the web or enter a website address";
        };
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            if (!string.IsNullOrWhiteSpace(input.Text) && input.Text != "Search the web or enter a website address")
                NavigateIn(browser, input.Text);
            e.Handled = true;
        };
        Grid.SetColumn(input, 0);
        searchRow.Children.Add(input);

        var searchButton = new Button
        {
            Content = "Search",
            Height = 54,
            MinWidth = 112,
            Padding = new Thickness(22, 8, 22, 8),
            Margin = new Thickness(8, 0, 0, 0),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 42, 54)),
            Foreground = System.Windows.Media.Brushes.White,
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(29, 42, 54))
        };
        searchButton.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(input.Text) && input.Text != "Search the web or enter a website address")
                NavigateIn(browser, input.Text);
        };
        Grid.SetColumn(searchButton, 1);
        searchRow.Children.Add(searchButton);
        searchCard.Child = searchRow;
        content.Children.Add(searchCard);

        content.Children.Add(new TextBlock
        {
            Text = "QUICK ACCESS",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(119, 132, 143)),
            Margin = new Thickness(4, 34, 0, 12)
        });

        var quickLinks = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        AddQuickLink("YouTube", "https://www.youtube.com");
        AddQuickLink("Wikipedia", "https://www.wikipedia.org");
        AddQuickLink("GitHub", "https://github.com");
        AddQuickLink("Reddit", "https://www.reddit.com");
        content.Children.Add(quickLinks);

        content.Children.Add(new Border
        {
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(235, 240, 243)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(222, 229, 234)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 34, 0, 0),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "YOUR CONNECTION",
                        FontSize = 10,
                        FontWeight = FontWeights.Bold,
                        Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(83, 99, 112))
                    },
                    new TextBlock
                    {
                        Text = "NØVA currently uses your normal internet connection. A built-in VPN is not available in this preview.",
                        FontSize = 12,
                        Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(92, 107, 119)),
                        Margin = new Thickness(0, 5, 0, 0),
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            }
        });

        panel.Children.Add(content);
        browser.Visibility = Visibility.Collapsed;
        panel.Opacity = 0;
        panel.Loaded += (_, _) =>
        {
            var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(360))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            panel.BeginAnimation(OpacityProperty, fade);
        };
        return panel;

        void AddQuickLink(string label, string address)
        {
            var button = new Button
            {
                Content = label,
                Width = 145,
                Height = 48,
                Margin = new Thickness(5, 0, 5, 0),
                Background = System.Windows.Media.Brushes.White,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 54, 66)),
                BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 227, 232))
            };
            button.Click += (_, _) => NavigateIn(browser, address);
            quickLinks.Children.Add(button);
        }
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


    private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        var suggestedName = Path.GetFileName(e.ResultFilePath);
        if (string.IsNullOrWhiteSpace(suggestedName)) suggestedName = "download";
        var dialog = new SaveFileDialog
        {
            Title = "Save download",
            FileName = suggestedName,
            InitialDirectory = DownloadDirectory,
            AddExtension = true,
            OverwritePrompt = true,
            CheckPathExists = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            e.Cancel = true;
            return;
        }

        e.ResultFilePath = dialog.FileName;
        e.Handled = true;
        var operation = e.DownloadOperation;
        operation.StateChanged += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (operation.State == CoreWebView2DownloadState.Completed)
                StatusText.Text = $"DOWNLOAD COMPLETE · {Path.GetFileName(operation.ResultFilePath)}";
            else if (operation.State == CoreWebView2DownloadState.Interrupted)
                StatusText.Text = "DOWNLOAD INTERRUPTED";
        });
        StatusText.Text = "DOWNLOAD STARTED";
    }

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
        var sessionLabel = _isPrivateWindow ? "PRIVATE SESSION" : "LOCAL PROFILE";
        StatusText.Text = _shieldEnabled
            ? $"{sessionLabel} · TRACKER FILTER ACTIVE · {_blockedRequests} BLOCKED · VPN NOT CONNECTED"
            : $"{sessionLabel} · TRACKER FILTER OFF · VPN NOT CONNECTED";
        ShieldButton.Content = _shieldEnabled ? "Tracker filter on" : "Tracker filter off";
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
        BrowserSurface.Children.Clear();

        if (BrowserTabs.SelectedItem is TabItem selected && selected.Content is UIElement selectedSurface)
            BrowserSurface.Children.Add(selectedSurface);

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


    private List<string> LoadBookmarks()
    {
        try
        {
            if (!File.Exists(BookmarkFile)) return new List<string>();
            return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(BookmarkFile))?
                .Where(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
        }
        catch (JsonException)
        {
            StatusText.Text = "BOOKMARK FILE COULD NOT BE READ";
            return new List<string>();
        }
        catch (IOException)
        {
            StatusText.Text = "BOOKMARK FILE IS UNAVAILABLE";
            return new List<string>();
        }
    }

    private void SaveBookmarks(List<string> entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(BookmarkFile)!);
        var temporaryFile = BookmarkFile + ".tmp";
        File.WriteAllText(temporaryFile, JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryFile, BookmarkFile, true);
    }

    private void Bookmark_Click(object sender, RoutedEventArgs e)
    {
        if (_isPrivateWindow)
        {
            StatusText.Text = "BOOKMARKS DISABLED IN PRIVATE SESSION";
            return;
        }
        if (ActiveBrowser?.Source is null) return;
        try
        {
            var entries = LoadBookmarks();
            var current = ActiveBrowser.Source.ToString();
            if (!entries.Contains(current, StringComparer.OrdinalIgnoreCase)) entries.Add(current);
            SaveBookmarks(entries);
            StatusText.Text = "BOOKMARK SAVED LOCALLY";
        }
        catch (Exception ex) { MessageBox.Show("Could not save bookmark.\\n\\n" + ex.Message, "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenBookmarks_Click(object sender, RoutedEventArgs e)
    {
        if (_isPrivateWindow)
        {
            StatusText.Text = "BOOKMARKS DISABLED IN PRIVATE SESSION";
            return;
        }
        var entries = LoadBookmarks();
        var window = new Window
        {
            Owner = this,
            Title = "NØVA · Bookmarks",
            Width = 660,
            Height = 520,
            MinWidth = 480,
            MinHeight = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 33, 42)),
            Foreground = System.Windows.Media.Brushes.White
        };

        var layout = new Grid { Margin = new Thickness(22) };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        heading.Children.Add(new TextBlock { Text = "YOUR BOOKMARKS", FontSize = 19, FontWeight = FontWeights.Bold });
        heading.Children.Add(new TextBlock { Text = "Stored locally on this device.", Margin = new Thickness(0, 5, 0, 0), Foreground = System.Windows.Media.Brushes.LightGray });
        Grid.SetRow(heading, 0);
        layout.Children.Add(heading);

        var list = new ListBox
        {
            ItemsSource = entries,
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(31, 41, 51)),
            Foreground = System.Windows.Media.Brushes.White,
            BorderBrush = System.Windows.Media.Brushes.Gray,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8)
        };
        Grid.SetRow(list, 1);
        layout.Children.Add(list);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var open = new Button { Content = "OPEN", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var remove = new Button { Content = "REMOVE", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
        var close = new Button { Content = "CLOSE", MinWidth = 90 };
        open.Click += async (_, _) =>
        {
            if (list.SelectedItem is not string selected) return;
            if (ActiveBrowser is { } active) NavigateIn(active, selected);
            else await CreateTabAsync(selected);
            window.Close();
        };
        remove.Click += (_, _) =>
        {
            if (list.SelectedItem is not string selected) return;
            entries.Remove(selected);
            SaveBookmarks(entries);
            list.ItemsSource = null;
            list.ItemsSource = entries.ToList();
        };
        close.Click += (_, _) => window.Close();
        actions.Children.Add(open);
        actions.Children.Add(remove);
        actions.Children.Add(close);
        Grid.SetRow(actions, 2);
        layout.Children.Add(actions);
        window.Content = new Border
        {
            CornerRadius = new CornerRadius(18),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(25, 33, 42)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(93, 115, 132)),
            BorderThickness = new Thickness(1),
            Child = layout
        };
        window.ShowDialog();
    }

    private void OpenPrivateWindow_Click(object sender, RoutedEventArgs e)
    {
        var privateWindow = new MainWindow(true);
        privateWindow.Show();
    }

    private async Task CleanupPrivateProfileAsync()
    {
        if (!_isPrivateWindow) return;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            try
            {
                if (Directory.Exists(_profileDirectory))
                    Directory.Delete(_profileDirectory, recursive: true);
                return;
            }
            catch (IOException) { await Task.Delay(500); }
            catch (UnauthorizedAccessException) { await Task.Delay(500); }
        }
    }

    private void OpenDownloads_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(DownloadDirectory);
            Process.Start(new ProcessStartInfo { FileName = DownloadDirectory, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open the downloads folder.\\n\\n" + ex.Message, "NØVA Browser", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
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
        if (_isPrivateWindow) _ = CleanupPrivateProfileAsync();
        base.OnClosed(e);
    }
}