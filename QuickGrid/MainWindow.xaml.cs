using System.Runtime.InteropServices;
using System.IO;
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
namespace QuickGrid;
public partial class MainWindow : Window
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd,int id);
    private const int HotkeyId=0x5147, WmHotkey=0x0312; private const uint MOD_ALT=0x0001, MOD_CONTROL=0x0002;
    private HwndSource? _source; private readonly AppSettings _settings=SettingsStore.Load(); private Forms.NotifyIcon? _tray; private bool _allowClose; private int _selected=-1; private List<WpfButton> _tiles=new();
    public MainWindow(){InitializeComponent();}
    private void Window_Loaded(object sender,RoutedEventArgs e)
    {
        var helper=new WindowInteropHelper(this); _source=HwndSource.FromHwnd(helper.Handle); _source?.AddHook(HwndHook);
        if(!RegisterHotKey(helper.Handle,HotkeyId,MOD_CONTROL|MOD_ALT,(uint)KeyInterop.VirtualKeyFromKey(Key.Space))) System.Windows.MessageBox.Show("Ctrl + Alt + Space could not be registered because another app may be using it. You can still open QuickGrid from the system tray.","QuickGrid");
        _tray=new Forms.NotifyIcon { Text="QuickGrid", Icon=DrawingSystemIcons.Application, Visible=true };
        var menu=new Forms.ContextMenuStrip(); menu.Items.Add("Open QuickGrid",null,(_,_)=>ShowLauncher()); menu.Items.Add("Exit",null,(_,_)=>ExitApp()); _tray.ContextMenuStrip=menu; _tray.DoubleClick+=(_,_)=>ShowLauncher();
        BuildGrid(); Hide();
    }
    private IntPtr HwndHook(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){if(msg==WmHotkey&&wParam.ToInt32()==HotkeyId){ShowLauncher();handled=true;}return IntPtr.Zero;}
    private void ShowLauncher(){Show();WindowState=WindowState.Normal;Topmost=true;Activate();Left=(SystemParameters.WorkArea.Width-ActualWidth)/2;Top=(SystemParameters.WorkArea.Height-ActualHeight)/2;}
    private void Hide_Click(object sender,RoutedEventArgs e)=>Hide();
    private void Window_KeyDown(object sender,WpfKeyEventArgs e){if(e.Key==Key.Escape){Hide();e.Handled=true;return;} if(e.Key==Key.Enter&&_selected>=0&&_selected<_tiles.Count){OpenShortcut((ShortcutItem)_tiles[_selected].Tag);e.Handled=true;return;} int delta=e.Key switch{Key.Right=>1,Key.Left=>-1,Key.Down=>_settings.Columns,Key.Up=>-_settings.Columns,_=>0};if(delta!=0&&_tiles.Count>0){_selected=Math.Clamp(_selected<0?0:_selected+delta,0,_tiles.Count-1);_tiles[_selected].Focus();e.Handled=true;}}
    private void BuildGrid()
    {
        ShortcutGrid.Children.Clear();ShortcutGrid.RowDefinitions.Clear();ShortcutGrid.ColumnDefinitions.Clear();_tiles.Clear();
        for(int r=0;r<_settings.Rows;r++)ShortcutGrid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        for(int c=0;c<_settings.Columns;c++)ShortcutGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        for(int r=0;r<_settings.Rows;r++)for(int c=0;c<_settings.Columns;c++){var cell=new Border{BorderBrush=new SolidColorBrush(WpfColor.FromArgb(35,130,145,165)),BorderThickness=new Thickness(.5),CornerRadius=new CornerRadius(8),Margin=new Thickness(2)};Grid.SetRow(cell,r);Grid.SetColumn(cell,c);ShortcutGrid.Children.Add(cell);}
        foreach(var item in _settings.Shortcuts){if(item.Row<0||item.Column<0||item.Row>=_settings.Rows||item.Column>=_settings.Columns)continue;var b=new WpfButton{Style=(Style)FindResource("TileButton"),Tag=item,ToolTip=item.Target,Content=MakeTileContent(item),Margin=new Thickness(5),MinHeight=54};Grid.SetRow(b,item.Row);Grid.SetColumn(b,item.Column);Grid.SetRowSpan(b,Math.Clamp(item.RowSpan,1,_settings.Rows-item.Row));Grid.SetColumnSpan(b,Math.Clamp(item.ColumnSpan,1,_settings.Columns-item.Column));b.Click+=(_,_)=>OpenShortcut(item);b.ContextMenu=new ContextMenu();var edit=new MenuItem{Header="Edit"};edit.Click+=(_,_)=>EditShortcut(item);var del=new MenuItem{Header="Delete"};del.Click+=(_,_)=>{_settings.Shortcuts.Remove(item);SaveAndRebuild();};b.ContextMenu.Items.Add(edit);b.ContextMenu.Items.Add(del);ShortcutGrid.Children.Add(b);_tiles.Add(b);}
    }
    private UIElement MakeTileContent(ShortcutItem item){var sp=new StackPanel{HorizontalAlignment=System.Windows.HorizontalAlignment.Center,VerticalAlignment=System.Windows.VerticalAlignment.Center};var icon=GetIcon(item.Target);sp.Children.Add(new WpfImage{Source=icon,Width=30,Height=30,Margin=new Thickness(0,0,0,6)});sp.Children.Add(new TextBlock{Text=item.Name,TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,MaxHeight=38,Foreground=new SolidColorBrush(WpfColor.FromRgb(55,65,85))});return sp;}
    private ImageSource GetIcon(string path){try{if(File.Exists(path)){using var ico=DrawingIcon.ExtractAssociatedIcon(path);if(ico!=null)return Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(48,48));}}catch{}return new DrawingImage(new GeometryDrawing(new SolidColorBrush(WpfColor.FromRgb(49,93,235)),null,Geometry.Parse("M12,1 A11,11 0 1 0 12,23 A11,11 0 1 0 12,1 M3,12 L21,12 M12,1 C6,7 6,17 12,23 M12,1 C18,7 18,17 12,23")));}
    private void OpenShortcut(ShortcutItem item){try{if(item.Kind=="Website"&&!string.Equals(_settings.Browser,"Default",StringComparison.OrdinalIgnoreCase)){string? exe=_settings.Browser switch{"Edge"=>"msedge.exe","Chrome"=>"chrome.exe","Firefox"=>"firefox.exe",_=>null};if(exe!=null)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,item.Target){UseShellExecute=true});}else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.Target){UseShellExecute=true});Hide();}catch(Exception ex){System.Windows.MessageBox.Show($"Couldn't open this shortcut.\n{ex.Message}","QuickGrid");}}
    private void Add_Click(object sender,RoutedEventArgs e){var d=new ShortcutEditor(null,_settings.Rows,_settings.Columns){Owner=this};if(d.ShowDialog()==true){_settings.Shortcuts.Add(d.Result);SaveAndRebuild();}}
    private void EditShortcut(ShortcutItem item){var d=new ShortcutEditor(item,_settings.Rows,_settings.Columns){Owner=this};if(d.ShowDialog()==true){var i=_settings.Shortcuts.FindIndex(x=>x.Id==item.Id);if(i>=0)_settings.Shortcuts[i]=d.Result;SaveAndRebuild();}}
    private void SaveAndRebuild(){SettingsStore.Save(_settings);BuildGrid();}
    private void Settings_Click(object sender,RoutedEventArgs e){var d=new Window{Title="QuickGrid settings",Width=350,Height=300,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=this,Background=WpfBrushes.White};var p=new StackPanel{Margin=new Thickness(20)};p.Children.Add(new TextBlock{Text="Grid rows",Margin=new Thickness(0,0,0,4)});var rows=new WpfTextBox{Text=_settings.Rows.ToString(),Padding=new Thickness(7)};p.Children.Add(rows);p.Children.Add(new TextBlock{Text="Grid columns",Margin=new Thickness(0,12,0,4)});var cols=new WpfTextBox{Text=_settings.Columns.ToString(),Padding=new Thickness(7)};p.Children.Add(cols);p.Children.Add(new TextBlock{Text="Preferred website browser",Margin=new Thickness(0,12,0,4)});var browser=new WpfComboBox{ItemsSource=new[]{"Default","Edge","Chrome","Firefox"},SelectedItem=_settings.Browser,Padding=new Thickness(6)};p.Children.Add(browser);var save=new WpfButton{Content="Save settings",Padding=new Thickness(12),Margin=new Thickness(0,18,0,0),Background=new SolidColorBrush(WpfColor.FromRgb(49,93,235)),Foreground=WpfBrushes.White};save.Click+=(_,_)=>{if(int.TryParse(rows.Text,out var r)&&int.TryParse(cols.Text,out var c)&&r is >=1 and <=15&&c is >=1 and <=15){_settings.Rows=r;_settings.Columns=c;_settings.Browser=browser.SelectedItem?.ToString()??"Default";SettingsStore.Save(_settings);BuildGrid();d.Close();}else System.Windows.MessageBox.Show("Choose grid dimensions from 1 to 15.");};p.Children.Add(save);d.Content=p;d.ShowDialog();}
    private void Window_Closing(object? sender,System.ComponentModel.CancelEventArgs e){if(!_allowClose){e.Cancel=true;Hide();}}
    private void ExitApp(){_allowClose=true;_tray?.Dispose();UnregisterHotKey(new WindowInteropHelper(this).Handle,HotkeyId);_source?.RemoveHook(HwndHook);System.Windows.Application.Current.Shutdown();}
}
