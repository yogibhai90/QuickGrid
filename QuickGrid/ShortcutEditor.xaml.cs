using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using QuickGrid.Models;
namespace QuickGrid;
public partial class ShortcutEditor : Window
{
    public ShortcutItem Result { get; private set; }
    public ShortcutEditor(ShortcutItem? existing, int rows, int columns)
    {
        InitializeComponent();
        Result = existing is null ? new ShortcutItem() : new ShortcutItem { Id=existing.Id, Name=existing.Name, Kind=existing.Kind, Target=existing.Target, Row=existing.Row, Column=existing.Column, RowSpan=existing.RowSpan, ColumnSpan=existing.ColumnSpan };
        NameBox.Text=Result.Name; TargetBox.Text=Result.Target;
        KindBox.SelectedIndex = Result.Kind switch { "Folder"=>1, "File"=>2, "Website"=>3, _=>0 };
        RowBox.Text=(Result.Row+1).ToString(); ColumnBox.Text=(Result.Column+1).ToString(); RowSpanBox.Text=Result.RowSpan.ToString(); ColumnSpanBox.Text=Result.ColumnSpan.ToString();
    }
    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var kind=(KindBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if(kind=="Folder") { using var d=new System.Windows.Forms.FolderBrowserDialog(); if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK) TargetBox.Text=d.SelectedPath; }
        else { var d=new Microsoft.Win32.OpenFileDialog(); if(d.ShowDialog()==true) TargetBox.Text=d.FileName; }
    }
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if(string.IsNullOrWhiteSpace(NameBox.Text)||string.IsNullOrWhiteSpace(TargetBox.Text)){System.Windows.MessageBox.Show("Enter a name and a target.");return;}
        if(!int.TryParse(RowBox.Text,out var r)||!int.TryParse(ColumnBox.Text,out var c)||!int.TryParse(RowSpanBox.Text,out var rs)||!int.TryParse(ColumnSpanBox.Text,out var cs)||r<1||c<1||rs<1||cs<1){System.Windows.MessageBox.Show("Grid positions and spans must be positive whole numbers.");return;}
        Result.Name=NameBox.Text.Trim(); Result.Target=TargetBox.Text.Trim(); Result.Kind=(KindBox.SelectedItem as ComboBoxItem)?.Content?.ToString()??"App"; Result.Row=r-1; Result.Column=c-1; Result.RowSpan=rs; Result.ColumnSpan=cs;
        if(Result.Kind=="Website"&&!Result.Target.Contains("://")) Result.Target="https://"+Result.Target;
        DialogResult=true;
    }
}
