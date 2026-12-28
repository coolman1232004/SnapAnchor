using System.Data;
using System.Windows;
using SnapAnchor.Services;

namespace SnapAnchor.Windows;

public partial class TableWindow : Window
{
    private readonly DataTable _data = new();

    internal TableWindow(string tsv)
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        var rows = tsv.ReplaceLineEndings("\n").Split('\n').Select(row => row.Split('\t')).ToArray();
        for (var i = 1; i <= rows.Max(row => row.Length); i++) _data.Columns.Add(i.ToString());
        foreach (var row in rows) _data.Rows.Add(row.Cast<object>().ToArray());
        Cells.ItemsSource = _data.DefaultView;
    }

    internal string SerializeCells() => string.Join(Environment.NewLine, _data.DefaultView.Cast<DataRowView>()
        .Select(row => string.Join("\t", row.Row.ItemArray.Select(cell => RecognitionTools.SafeCell(cell?.ToString() ?? "")))));

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (!Cells.CommitEdit() || !Cells.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true)) return;
        try { ClipboardWriter.SetText(SerializeCells()); Status.Text = LocalizationService.Current("Copied"); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
}
