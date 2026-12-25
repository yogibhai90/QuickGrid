namespace QuickGrid.Models;
public sealed class ShortcutItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New shortcut";
    // App, Folder, File, Website
    public string Kind { get; set; } = "App";
    public string Target { get; set; } = "";
    public int Row { get; set; }
    public int Column { get; set; }
    public int RowSpan { get; set; } = 1;
    public int ColumnSpan { get; set; } = 1;
}
