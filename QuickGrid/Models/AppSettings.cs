namespace QuickGrid.Models;
public sealed class AppSettings
{
    public int Rows { get; set; } = 7;
    public int Columns { get; set; } = 7;
    public string Hotkey { get; set; } = "Ctrl + Alt + Space";
    // Auto, Edge, Chrome, Firefox, Default
    public string Browser { get; set; } = "Default";
    public List<ShortcutItem> Shortcuts { get; set; } = new();
}
