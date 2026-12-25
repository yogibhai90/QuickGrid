using System.Windows;
using System.IO;
namespace QuickGrid;
public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
        DispatcherUnhandledException += (_, args) => { Log(args.Exception); System.Windows.MessageBox.Show("QuickGrid encountered an error. Details were saved to the log.", "QuickGrid", MessageBoxButton.OK, MessageBoxImage.Error); args.Handled = true; };
        base.OnStartup(e);
    }
    internal static void Log(Exception? ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickGrid");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "QuickGrid.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
        }
        catch { }
    }
}
