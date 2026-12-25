using System.Windows;
using System.Windows.Controls;
using QuickGrid.Models;

namespace QuickGrid;

public partial class ShortcutEditor : Window
{
    public ShortcutItem Result { get; private set; }
    private readonly int _rows;
    private readonly int _columns;
    private readonly List<ShortcutItem> _existing;

    public ShortcutEditor(ShortcutItem? existing, int rows, int columns, IEnumerable<ShortcutItem>? existingShortcuts = null)
    {
        InitializeComponent();
        _rows = rows;
        _columns = columns;
        _existing = (existingShortcuts ?? Enumerable.Empty<ShortcutItem>()).Where(x => existing == null || x.Id != existing.Id).ToList();
        Result = existing is null ? new ShortcutItem() : new ShortcutItem { Id = existing.Id, Name = existing.Name, Kind = existing.Kind, Target = existing.Target, Row = existing.Row, Column = existing.Column, RowSpan = existing.RowSpan, ColumnSpan = existing.ColumnSpan };
        NameBox.Text = Result.Name;
        TargetBox.Text = Result.Target;
        KindBox.SelectedIndex = Result.Kind switch { "Folder" => 1, "File" => 2, "Website" => 3, _ => 0 };
        if (existing is null)
        {
            var empty = FindFirstEmptyCell();
            Result.Row = empty.row;
            Result.Column = empty.column;
        }
        RowBox.Text = (Result.Row + 1).ToString();
        ColumnBox.Text = (Result.Column + 1).ToString();
        RowSpanBox.Text = Result.RowSpan.ToString();
        ColumnSpanBox.Text = Result.ColumnSpan.ToString();
    }

    private (int row, int column) FindFirstEmptyCell()
    {
        var occupied = new bool[_rows, _columns];
        foreach (var item in _existing)
        {
            for (int r = Math.Max(0, item.Row); r < Math.Min(_rows, item.Row + Math.Max(1, item.RowSpan)); r++)
                for (int c = Math.Max(0, item.Column); c < Math.Min(_columns, item.Column + Math.Max(1, item.ColumnSpan)); c++)
                    occupied[r, c] = true;
        }
        for (int r = 0; r < _rows; r++)
            for (int c = 0; c < _columns; c++)
                if (!occupied[r, c]) return (r, c);
        return (0, 0);
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var kind = (KindBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (kind == "Folder")
        {
            using var d = new System.Windows.Forms.FolderBrowserDialog();
            if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) TargetBox.Text = d.SelectedPath;
        }
        else
        {
            var d = new Microsoft.Win32.OpenFileDialog();
            if (d.ShowDialog() == true) TargetBox.Text = d.FileName;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text) || string.IsNullOrWhiteSpace(TargetBox.Text))
        {
            System.Windows.MessageBox.Show("Enter a name and a target."); return;
        }
        if (!int.TryParse(RowBox.Text, out var r) || !int.TryParse(ColumnBox.Text, out var c) ||
            !int.TryParse(RowSpanBox.Text, out var rs) || !int.TryParse(ColumnSpanBox.Text, out var cs) ||
            r < 1 || c < 1 || rs < 1 || cs < 1)
        {
            System.Windows.MessageBox.Show("Grid positions and spans must be positive whole numbers."); return;
        }
        if (r + rs - 1 > _rows || c + cs - 1 > _columns)
        {
            System.Windows.MessageBox.Show($"This shortcut must fit inside the {_rows} × {_columns} grid."); return;
        }
        int row = r - 1, column = c - 1;
        bool overlaps = _existing.Any(item =>
            row < item.Row + Math.Max(1, item.RowSpan) && row + rs > item.Row &&
            column < item.Column + Math.Max(1, item.ColumnSpan) && column + cs > item.Column);
        if (overlaps)
        {
            System.Windows.MessageBox.Show("That position is already occupied. Choose an empty cell."); return;
        }
        Result.Name = NameBox.Text.Trim();
        Result.Target = TargetBox.Text.Trim();
        Result.Kind = (KindBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "App";
        Result.Row = row; Result.Column = column; Result.RowSpan = rs; Result.ColumnSpan = cs;
        if (Result.Kind == "Website" && !Result.Target.Contains("://")) Result.Target = "https://" + Result.Target;
        DialogResult = true;
    }
}