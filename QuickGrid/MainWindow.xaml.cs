using System.Runtime.InteropServices;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingIcon = System.Drawing.Icon;
using DrawingSystemIcons = System.Drawing.SystemIcons;
using WpfButton = System.Windows.Controls.Button;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using QuickGrid.Models;
using QuickGrid.Services;
using Forms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfImage = System.Windows.Controls.Image;
using WpfTextBox = System.Windows.Controls.TextBox;
using WpfComboBox = System.Windows.Controls.ComboBox;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfPoint = System.Windows.Point;

namespace QuickGrid;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int HotkeyId = 0x5147, WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001, ModControl = 0x0002, ModShift = 0x0004, ModWin = 0x0008, ModNoRepeat = 0x4000;
    private static readonly HttpClient IconHttp = new() { Timeout = TimeSpan.FromSeconds(7) };
    private static readonly Dictionary<string, string> WebsiteIconCache = new(StringComparer.OrdinalIgnoreCase);

    private HwndSource? _source;
    private readonly AppSettings _settings = SettingsStore.Load();
    private Forms.NotifyIcon? _tray;
    private bool _allowClose;
    private int _selected = -1;
    private readonly List<WpfButton> _tiles = new();
    private WpfPoint _dragStart;

    public MainWindow() { InitializeComponent(); }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        _source = HwndSource.FromHwnd(helper.Handle);
        _source?.AddHook(HwndHook);
        ApplyHotkey();
        _tray = new Forms.NotifyIcon { Text = "QuickGrid", Icon = DrawingSystemIcons.Application, Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open QuickGrid", null, (_, _) => ShowLauncher());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowLauncher();
        ShortcutGrid.AllowDrop = true;
        ShortcutGrid.PreviewDragOver += Grid_PreviewDragOver;
        ShortcutGrid.Drop += Grid_Drop;
        BuildGrid();
        Hide();
    }

    private bool ApplyHotkey(bool showError = true)
    {
        var handle = new WindowInteropHelper(this).Handle;
        UnregisterHotKey(handle, HotkeyId);
        if (!TryParseHotkey(_settings.Hotkey, out uint modifiers, out uint virtualKey))
        {
            if (showError) System.Windows.MessageBox.Show("The shortcut key combination is invalid. Open Settings and record a new combination.", "QuickGrid");
            return false;
        }
        if (RegisterHotKey(handle, HotkeyId, modifiers | ModNoRepeat, virtualKey)) return true;
        if (showError) System.Windows.MessageBox.Show($"Couldn't register {_settings.Hotkey}. Another app may already be using it. Choose a different combination in Settings.", "QuickGrid");
        return false;
    }

    private static bool TryParseHotkey(string value, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;
        var parts = value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return false;
        Key? key = null;
        foreach (var part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": case "control": modifiers |= ModControl; break;
                case "alt": modifiers |= ModAlt; break;
                case "shift": modifiers |= ModShift; break;
                case "win": case "windows": modifiers |= ModWin; break;
                default:
                    if (key.HasValue || !Enum.TryParse<Key>(part, true, out var parsed)) return false;
                    key = parsed == Key.System ? null : parsed;
                    break;
            }
        }
        if (!key.HasValue || modifiers == 0) return false;
        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key.Value);
        return virtualKey != 0;
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId) { ShowLauncher(); handled = true; }
        return IntPtr.Zero;
    }

    private void ShowLauncher()
    {
        Show();
        WindowState = WindowState.Normal;
        Topmost = true;
        Activate();
        Left = (SystemParameters.WorkArea.Width - ActualWidth) / 2;
        Top = (SystemParameters.WorkArea.Height - ActualHeight) / 2;
    }

    private void Hide_Click(object sender, RoutedEventArgs e) => Hide();

    private void Window_KeyDown(object sender, WpfKeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Hide(); e.Handled = true; return; }
        if (e.Key == Key.Enter && _selected >= 0 && _selected < _tiles.Count)
        {
            OpenShortcut((ShortcutItem)_tiles[_selected].Tag);
            e.Handled = true;
            return;
        }
        int delta = e.Key switch { Key.Right => 1, Key.Left => -1, Key.Down => _settings.Columns, Key.Up => -_settings.Columns, _ => 0 };
        if (delta != 0 && _tiles.Count > 0)
        {
            _selected = Math.Clamp(_selected < 0 ? 0 : _selected + delta, 0, _tiles.Count - 1);
            _tiles[_selected].Focus();
            e.Handled = true;
        }
    }

    private void BuildGrid()
    {
        ShortcutGrid.Children.Clear();
        ShortcutGrid.RowDefinitions.Clear();
        ShortcutGrid.ColumnDefinitions.Clear();
        _tiles.Clear();
        for (int r = 0; r < _settings.Rows; r++) ShortcutGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        for (int c = 0; c < _settings.Columns; c++) ShortcutGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int r = 0; r < _settings.Rows; r++)
            for (int c = 0; c < _settings.Columns; c++)
            {
                var cell = new Border { BorderBrush = new SolidColorBrush(WpfColor.FromArgb(35, 130, 145, 165)), BorderThickness = new Thickness(.5), CornerRadius = new CornerRadius(8), Margin = new Thickness(2) };
                Grid.SetRow(cell, r); Grid.SetColumn(cell, c); ShortcutGrid.Children.Add(cell);
            }
        foreach (var item in _settings.Shortcuts)
        {
            if (item.Row < 0 || item.Column < 0 || item.Row >= _settings.Rows || item.Column >= _settings.Columns) continue;
            var b = new WpfButton { Style = (Style)FindResource("TileButton"), Tag = item, ToolTip = item.Target, Content = MakeTileContent(item), Margin = new Thickness(5), MinHeight = 54 };
            Grid.SetRow(b, item.Row); Grid.SetColumn(b, item.Column);
            Grid.SetRowSpan(b, Math.Clamp(item.RowSpan, 1, _settings.Rows - item.Row));
            Grid.SetColumnSpan(b, Math.Clamp(item.ColumnSpan, 1, _settings.Columns - item.Column));
            b.Click += (_, _) => OpenShortcut(item);
            b.PreviewMouseLeftButtonDown += (_, args) => _dragStart = args.GetPosition(this);
            b.PreviewMouseMove += Tile_PreviewMouseMove;
            b.ContextMenu = new ContextMenu();
            var edit = new MenuItem { Header = "Edit" }; edit.Click += (_, _) => EditShortcut(item);
            var del = new MenuItem { Header = "Delete" }; del.Click += (_, _) => { _settings.Shortcuts.Remove(item); SaveAndRebuild(); };
            b.ContextMenu.Items.Add(edit); b.ContextMenu.Items.Add(del);
            ShortcutGrid.Children.Add(b); _tiles.Add(b);
        }
    }

    private UIElement MakeTileContent(ShortcutItem item)
    {
        var sp = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        var icon = new WpfImage { Width = 30, Height = 30, Margin = new Thickness(0, 0, 0, 6), Source = GetShortcutIcon(item) };
        sp.Children.Add(icon);
        sp.Children.Add(new TextBlock { Text = item.Name, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxHeight = 38, Foreground = new SolidColorBrush(WpfColor.FromRgb(55, 65, 85)) });
        if (item.Kind == "Website") _ = LoadWebsiteIconAsync(item.Target, icon);
        return sp;
    }

    private async Task LoadWebsiteIconAsync(string address, WpfImage image)
    {
        try
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var siteUri) || (siteUri.Scheme != Uri.UriSchemeHttp && siteUri.Scheme != Uri.UriSchemeHttps)) return;
            string cacheKey = siteUri.GetLeftPart(UriPartial.Authority);
            string? cached;
            lock (WebsiteIconCache) WebsiteIconCache.TryGetValue(cacheKey, out cached);
            if (cached == null)
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickGrid", "WebsiteIcons");
                Directory.CreateDirectory(folder);
                string baseName = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cacheKey))).Substring(0, 20);
                foreach (var ext in new[] { ".ico", ".png", ".jpg", ".jpeg", ".bmp" })
                {
                    string candidate = Path.Combine(folder, baseName + ext);
                    if (File.Exists(candidate)) { cached = candidate; break; }
                }
                if (cached == null)
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, siteUri);
                    request.Headers.UserAgent.ParseAdd("QuickGrid/1.0");
                    using var response = await IconHttp.SendAsync(request);
                    string html = response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync() : "";
                    Uri? iconUri = FindWebsiteIcon(html, siteUri);
                    byte[]? bytes = null;
                    if (iconUri != null) bytes = await TryDownloadIcon(iconUri);
                    if (bytes == null) bytes = await TryDownloadIcon(new Uri(siteUri, "/favicon.ico"));
                    if (bytes != null)
                    {
                        string ext = GuessIconExtension(bytes);
                        cached = Path.Combine(folder, baseName + ext);
                        await File.WriteAllBytesAsync(cached, bytes);
                    }
                }
                if (cached != null) lock (WebsiteIconCache) WebsiteIconCache[cacheKey] = cached;
            }
            if (cached != null && File.Exists(cached))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.UriSource = new Uri(cached); bitmap.DecodePixelWidth = 64; bitmap.EndInit(); bitmap.Freeze();
                await Dispatcher.InvokeAsync(() => image.Source = bitmap);
            }
        }
        catch { /* Keep the generic website icon if the site blocks favicon requests. */ }
    }

    private static Uri? FindWebsiteIcon(string html, Uri baseUri)
    {
        foreach (Match tag in Regex.Matches(html, @"<link\b[^>]*>", RegexOptions.IgnoreCase))
        {
            string rel = Regex.Match(tag.Value, @"\brel\s*=\s*['""]?([^\s'"">]+)", RegexOptions.IgnoreCase).Groups[1].Value;
            if (!rel.Contains("icon", StringComparison.OrdinalIgnoreCase)) continue;
            string href = Regex.Match(tag.Value, @"\bhref\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase).Groups[1].Value;
            href = WebUtility.HtmlDecode(href);
            if (Uri.TryCreate(baseUri, href, out var result)) return result;
        }
        return null;
    }

    private static async Task<byte[]?> TryDownloadIcon(Uri uri)
    {
        try
        {
            using var response = await IconHttp.GetAsync(uri);
            if (!response.IsSuccessStatusCode) return null;
            string? type = response.Content.Headers.ContentType?.MediaType;
            if (type == null || !type.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) return null;
            byte[] data = await response.Content.ReadAsByteArrayAsync();
            return data.Length is > 0 and < 2_000_000 ? data : null;
        }
        catch { return null; }
    }

    private static string GuessIconExtension(byte[] data)
    {
        if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50) return ".png";
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8) return ".jpg";
        if (data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D) return ".bmp";
        return ".ico";
    }

    private ImageSource GetShortcutIcon(ShortcutItem item)
    {
        if (item.Kind == "Folder")
            return VectorIcon("M2,6 L9,6 L11,8 L22,8 L22,19 L2,19 Z", "#F4B942", "#C88718");
        if (item.Kind == "File")
        {
            string ext = Path.GetExtension(item.Target).ToLowerInvariant();
            if (new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic" }.Contains(ext))
                return VectorIcon("M3,3 L21,3 L21,21 L3,21 Z M4,17 L9,11 L12,14 L15,10 L20,17 Z M16,7 A1.5,1.5 0 1 0 19,7 A1.5,1.5 0 1 0 16,7", "#70B7E8", "#2875B7");
            if (new[] { ".mp4", ".m4v", ".mov", ".avi", ".mkv", ".wmv", ".webm", ".mpeg", ".mpg" }.Contains(ext))
                return VectorIcon("M3,5 Q3,3 5,3 L19,3 Q21,3 21,5 L21,19 Q21,21 19,21 L5,21 Q3,21 3,19 Z M10,8 L17,12 L10,16 Z", "#8B83D8", "#5549A8");
        }
        if (item.Kind == "Website")
            return VectorIcon("M12,1 A11,11 0 1 0 12,23 A11,11 0 1 0 12,1 M3,12 L21,12 M12,1 C6,7 6,17 12,23 M12,1 C18,7 18,17 12,23", "#315DEB", "#2446B0");
        return GetIcon(item.Target);
    }

    private static ImageSource VectorIcon(string geometry, string fill, string stroke)
    {
        var drawing = new GeometryDrawing(new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(fill)),
            new System.Windows.Media.Pen(new SolidColorBrush((WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(stroke)), 1.1), Geometry.Parse(geometry));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    private ImageSource GetIcon(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                using var ico = DrawingIcon.ExtractAssociatedIcon(path);
                if (ico != null) return Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(48, 48));
            }
        }
        catch { }
        return VectorIcon("M12,1 A11,11 0 1 0 12,23 A11,11 0 1 0 12,1 M3,12 L21,12 M12,1 C6,7 6,17 12,23 M12,1 C18,7 18,17 12,23", "#315DEB", "#2446B0");
    }

    private void Tile_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not WpfButton tile) return;
        WpfPoint current = e.GetPosition(this);
        if (Math.Abs(current.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        if (tile.Tag is ShortcutItem item)
            System.Windows.DragDrop.DoDragDrop(tile, item.Id.ToString(), System.Windows.DragDropEffects.Move);
    }

    private void Grid_PreviewDragOver(object sender, WpfDragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(string)) ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void Grid_Drop(object sender, WpfDragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(string)) || !Guid.TryParse(e.Data.GetData(typeof(string)) as string, out var id)) return;
        var item = _settings.Shortcuts.FirstOrDefault(x => x.Id == id);
        if (item == null) return;
        WpfPoint point = e.GetPosition(ShortcutGrid);
        int row = Math.Clamp((int)(point.Y / Math.Max(1, ShortcutGrid.ActualHeight) * _settings.Rows), 0, _settings.Rows - 1);
        int col = Math.Clamp((int)(point.X / Math.Max(1, ShortcutGrid.ActualWidth) * _settings.Columns), 0, _settings.Columns - 1);
        int height = Math.Max(1, item.RowSpan), width = Math.Max(1, item.ColumnSpan);
        if (row + height > _settings.Rows || col + width > _settings.Columns) return;
        bool occupied = _settings.Shortcuts.Where(x => x.Id != id).Any(x =>
            row < x.Row + Math.Max(1, x.RowSpan) && row + height > x.Row &&
            col < x.Column + Math.Max(1, x.ColumnSpan) && col + width > x.Column);
        if (occupied) return;
        item.Row = row; item.Column = col;
        SaveAndRebuild();
        e.Handled = true;
    }

    private static bool IsTelegramLink(string target) =>
        Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
        (uri.Host.Equals("t.me", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("www.t.me", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("telegram.me", StringComparison.OrdinalIgnoreCase) ||
         uri.Scheme.Equals("tg", StringComparison.OrdinalIgnoreCase));

    private static bool IsOneNoteLink(string target) =>
        target.StartsWith("onenote:", StringComparison.OrdinalIgnoreCase) ||
        (Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
         (uri.Host.EndsWith("onenote.com", StringComparison.OrdinalIgnoreCase) ||
          uri.Host.Equals("onenote.officeapps.live.com", StringComparison.OrdinalIgnoreCase)));

    private static string? FindRegisteredApp(string appName)
    {
        try
        {
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
            {
                foreach (var view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                {
                    using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(root == Microsoft.Win32.Registry.CurrentUser ? Microsoft.Win32.RegistryHive.CurrentUser : Microsoft.Win32.RegistryHive.LocalMachine, view);
                    using var key = baseKey.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{appName}");
                    var path = key?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
                }
            }
        }
        catch { }
        return null;
    }

    private string? DetectTelegram()
    {
        if (File.Exists(_settings.TelegramExePath)) return _settings.TelegramExePath;
        var registered = FindRegisteredApp("Telegram.exe");
        if (registered != null) return registered;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new[] {
            Path.Combine(local, "Programs", "Telegram Desktop", "Telegram.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Telegram Desktop", "Telegram.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Telegram Desktop", "Telegram.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private string? DetectOneNote()
    {
        if (File.Exists(_settings.OneNoteExePath)) return _settings.OneNoteExePath;
        var registered = FindRegisteredApp("ONENOTE.EXE");
        if (registered != null) return registered;
        var roots = new[] {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };
        foreach (var root in roots)
        {
            var office = Path.Combine(root, "Microsoft Office");
            if (!Directory.Exists(office)) continue;
            try
            {
                var found = Directory.GetFiles(office, "ONENOTE.EXE", SearchOption.AllDirectories).FirstOrDefault();
                if (found != null) return found;
            }
            catch { }
        }
        return null;
    }

    private bool TryOpenWithDesktopApp(string exe, string target)
    {
        if (!File.Exists(exe)) return false;
        var start = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = true };
        start.ArgumentList.Add(target);
        System.Diagnostics.Process.Start(start);
        return true;
    }

    private void OpenShortcut(ShortcutItem item)
    {
        try
        {
            if (IsTelegramLink(item.Target))
            {
                var telegram = DetectTelegram();
                if (telegram != null && TryOpenWithDesktopApp(telegram, item.Target)) { Hide(); return; }
                var answer = System.Windows.MessageBox.Show(
                    "QuickGrid couldn't find Telegram Desktop. Set Telegram.exe in Settings, or open this link in your browser?",
                    "Telegram app not found", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Target) { UseShellExecute = true });
                return;
            }
            if (IsOneNoteLink(item.Target))
            {
                var oneNote = DetectOneNote();
                if (oneNote != null && TryOpenWithDesktopApp(oneNote, item.Target)) { Hide(); return; }
                var answer = System.Windows.MessageBox.Show(
                    "QuickGrid couldn't find the OneNote desktop app. Set ONENOTE.EXE in Settings, or open this link in your browser?",
                    "OneNote app not found", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Target) { UseShellExecute = true });
                return;
            }
            if (item.Kind == "Website" && !string.Equals(_settings.Browser, "Default", StringComparison.OrdinalIgnoreCase))
            {
                string? exe = _settings.Browser switch { "Edge" => "msedge.exe", "Chrome" => "chrome.exe", "Firefox" => "firefox.exe", _ => null };
                if (exe != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, item.Target) { UseShellExecute = true });
            }
            else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Target) { UseShellExecute = true });
            Hide();
        }
        catch (Exception ex) { System.Windows.MessageBox.Show($"Couldn't open this shortcut.\n{ex.Message}", "QuickGrid"); }
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var d = new ShortcutEditor(null, _settings.Rows, _settings.Columns, _settings.Shortcuts) { Owner = this };
        if (d.ShowDialog() == true) { _settings.Shortcuts.Add(d.Result); SaveAndRebuild(); }
    }

    private void EditShortcut(ShortcutItem item)
    {
        var d = new ShortcutEditor(item, _settings.Rows, _settings.Columns, _settings.Shortcuts) { Owner = this };
        if (d.ShowDialog() == true)
        {
            var i = _settings.Shortcuts.FindIndex(x => x.Id == item.Id);
            if (i >= 0) _settings.Shortcuts[i] = d.Result;
            SaveAndRebuild();
        }
    }

    private void SaveAndRebuild() { SettingsStore.Save(_settings); BuildGrid(); }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var d = new Window { Title = "QuickGrid settings", Width = 470, Height = 650, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this, Background = WpfBrushes.White, ResizeMode = ResizeMode.CanResize };
        var p = new StackPanel { Margin = new Thickness(20) };
        p.Children.Add(new TextBlock { Text = "Grid rows", Margin = new Thickness(0, 0, 0, 4) });
        var rows = new WpfTextBox { Text = _settings.Rows.ToString(), Padding = new Thickness(7) }; p.Children.Add(rows);
        p.Children.Add(new TextBlock { Text = "Grid columns", Margin = new Thickness(0, 12, 0, 4) });
        var cols = new WpfTextBox { Text = _settings.Columns.ToString(), Padding = new Thickness(7) }; p.Children.Add(cols);
        p.Children.Add(new TextBlock { Text = "Preferred website browser", Margin = new Thickness(0, 12, 0, 4) });
        var browser = new WpfComboBox { ItemsSource = new[] { "Default", "Edge", "Chrome", "Firefox" }, SelectedItem = _settings.Browser, Padding = new Thickness(6) }; p.Children.Add(browser);
        p.Children.Add(new TextBlock { Text = "Global shortcut (click field, then press keys)", Margin = new Thickness(0, 12, 0, 4) });
        var hotkey = new WpfTextBox { Text = _settings.Hotkey, Padding = new Thickness(7), IsReadOnly = true, Focusable = true };
        hotkey.PreviewKeyDown += (_, args) =>
        {
            args.Handled = true;
            if (args.Key == Key.Escape) return;
            var key = args.Key == Key.System ? args.SystemKey : args.Key;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
            var parts = new List<string>();
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
            if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
            if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");
            if (key != Key.None && key != Key.System) parts.Add(key.ToString());
            if (parts.Count >= 2) hotkey.Text = string.Join(" + ", parts);
        };
        p.Children.Add(hotkey);
        p.Children.Add(new TextBlock { Text = "Use Ctrl, Alt, Shift or Win with a key. If another app uses the combination, choose a different one.", Foreground = WpfBrushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });

        p.Children.Add(new TextBlock { Text = "Telegram Desktop executable", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 16, 0, 4) });
        var telegramPath = new WpfTextBox { Text = _settings.TelegramExePath, Padding = new Thickness(7) };
        var telegramBrowse = new WpfButton { Content = "Browse…", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 5, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        telegramBrowse.Click += (_, _) => { var fd = new Microsoft.Win32.OpenFileDialog { Title = "Select Telegram.exe", Filter = "Telegram executable|Telegram.exe|Applications (*.exe)|*.exe" }; if (fd.ShowDialog(d) == true) telegramPath.Text = fd.FileName; };
        p.Children.Add(telegramPath); p.Children.Add(telegramBrowse);

        p.Children.Add(new TextBlock { Text = "OneNote desktop executable", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) });
        var oneNotePath = new WpfTextBox { Text = _settings.OneNoteExePath, Padding = new Thickness(7) };
        var oneNoteBrowse = new WpfButton { Content = "Browse…", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 5, 0, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        oneNoteBrowse.Click += (_, _) => { var fd = new Microsoft.Win32.OpenFileDialog { Title = "Select ONENOTE.EXE", Filter = "OneNote executable|ONENOTE.EXE|Applications (*.exe)|*.exe" }; if (fd.ShowDialog(d) == true) oneNotePath.Text = fd.FileName; };
        p.Children.Add(oneNotePath); p.Children.Add(oneNoteBrowse);
        p.Children.Add(new TextBlock { Text = "If QuickGrid cannot detect either app automatically, browse to its .exe file here. The paths are saved on this PC.", Foreground = WpfBrushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });

        var save = new WpfButton { Content = "Save settings", Padding = new Thickness(12), Margin = new Thickness(0, 18, 0, 0), Background = new SolidColorBrush(WpfColor.FromRgb(49, 93, 235)), Foreground = WpfBrushes.White };
        save.Click += (_, _) =>
        {
            if (!int.TryParse(rows.Text, out var r) || !int.TryParse(cols.Text, out var c) || r is < 1 or > 15 || c is < 1 or > 15)
            {
                System.Windows.MessageBox.Show("Choose grid dimensions from 1 to 15."); return;
            }
            if (!TryParseHotkey(hotkey.Text, out _, out _)) { System.Windows.MessageBox.Show("Choose a valid key combination with at least one modifier."); return; }
            if (!string.IsNullOrWhiteSpace(telegramPath.Text) && !File.Exists(telegramPath.Text)) { System.Windows.MessageBox.Show("The Telegram executable path does not exist."); return; }
            if (!string.IsNullOrWhiteSpace(oneNotePath.Text) && !File.Exists(oneNotePath.Text)) { System.Windows.MessageBox.Show("The OneNote executable path does not exist."); return; }
            _settings.Rows = r; _settings.Columns = c; _settings.Browser = browser.SelectedItem?.ToString() ?? "Default"; _settings.Hotkey = hotkey.Text;
            _settings.TelegramExePath = telegramPath.Text.Trim(); _settings.OneNoteExePath = oneNotePath.Text.Trim();
            SettingsStore.Save(_settings); BuildGrid();
            bool registered = ApplyHotkey(false);
            d.Close();
            if (!registered) System.Windows.MessageBox.Show($"QuickGrid saved the setting, but couldn't register {_settings.Hotkey}. It may already be in use. Reopen Settings to choose another combination.", "QuickGrid");
        };
        p.Children.Add(save); d.Content = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; d.ShowDialog();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowClose) { e.Cancel = true; Hide(); }
    }

    private void ExitApp()
    {
        _allowClose = true; _tray?.Dispose(); UnregisterHotKey(new WindowInteropHelper(this).Handle, HotkeyId);
        _source?.RemoveHook(HwndHook); System.Windows.Application.Current.Shutdown();
    }
}