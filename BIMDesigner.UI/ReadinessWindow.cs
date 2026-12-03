using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Documents;

namespace BIMDesigner.UI;

/// <summary>
/// Model Readiness (round 185): how ready the model's data is to be handed on - priced, sent as IFC or COBie, built from - check by check in five domains:
/// where it is, the structure, the enclosure, the services and its data; each so many ready of so many, and what is not. Picking a check goes to what it
/// found missing. It follows the model as it changes; Copy puts it on the clipboard, tab apart.
/// </summary>
internal sealed class ReadinessWindow : System.Windows.Window
{
    private readonly MainWindow _main;
    private readonly DataGrid _list = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, CanUserAddRows = false,
        SelectionMode = DataGridSelectionMode.Single, Margin = new Thickness(16, 0, 16, 6)
    };
    private readonly TextBlock _said = new();
    private ReadinessReport? _report;

    /// <summary>A check as a row: its domain, what is checked, so many of so many, the share, what is missing and how to put it right.</summary>
    internal sealed record Row(string Domain, string Check, string Ready, string Share, string Missing, string How, ReadinessCheck Source);

    public ReadinessWindow(MainWindow main)
    {
        _main = main;
        DialogLook.Apply(this, "Model Readiness", 1200, 560);
        MinWidth = 640;
        MinHeight = 300;

        // The two long columns share what is left and wrap, so the whole of it is read without scrolling sideways: each row as tall as its text, not the grids' usual 28.
        _list.RowHeight = double.NaN;
        _list.MinRowHeight = 28;
        var wrapped = new Style(typeof(TextBlock));
        wrapped.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        foreach (var (header, path, width, wrap) in new[]
                 {
                     ("Domain", nameof(Row.Domain), new DataGridLength(100), false), ("What is checked", nameof(Row.Check), new DataGridLength(340), true),
                     ("Ready", nameof(Row.Ready), new DataGridLength(70), false), ("Share", nameof(Row.Share), new DataGridLength(55), false),
                     ("What is missing", nameof(Row.Missing), new DataGridLength(1, DataGridLengthUnitType.Star), true), ("How to put it right", nameof(Row.How), new DataGridLength(1, DataGridLengthUnitType.Star), true)
                 })
            _list.Columns.Add(new DataGridTextColumn { Header = header, Binding = new System.Windows.Data.Binding(path), Width = width, ElementStyle = wrap ? wrapped : null });
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is Row { Source.Elements.Count: > 0 } row) _main.GoTo(row.Source.Elements);
        };

        var copy = new Button { Content = "Copy", ToolTip = "Copy the report to the clipboard, its columns tab apart, for a spreadsheet" };
        copy.Click += (_, _) => Copy();
        var close = new Button { Content = "Close", IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();

        var root = new DockPanel();
        root.Children.Add(DialogLook.Footer(_said, copy, close));
        root.Children.Add(DialogLook.Intro("How ready the model is to be handed on - priced, sent as IFC or COBie, built from - in five domains. Only what the model holds is counted. "
                                           + "Pick a check to go to what it found missing."));
        root.Children.Add(_list);
        Content = root;

        _main.History.Changed += OnHistoryChanged;
        Closed += (_, _) => _main.History.Changed -= OnHistoryChanged;
        Refresh();
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>The report as the model now stands.</summary>
    internal ReadinessReport Refresh()
    {
        _report = ModelReadiness.Of(_main.Document);
        _list.ItemsSource = Rows(_report);
        var domains = ReadinessReport.Domains.Select(domain => (domain, Share: _report.ShareOf(domain)))
            .Select(each => $"{each.domain[..1]} {(each.Share is { } share ? $"{share:0%}" : "-")}");
        DialogLook.Say(_said, $"Ready overall {_report.Overall:0%}: {string.Join(", ", domains)}.");
        return _report;
    }

    internal static IReadOnlyList<Row> Rows(ReadinessReport report) => report.Checks.Select(check => new Row(
        check.Domain, check.Name, check.Of == 0 ? "none" : $"{check.Ready} of {check.Of}", check.Of == 0 ? "-" : $"{check.Share:0%}",
        check.Missing.Count == 0 ? string.Empty : string.Join("; ", check.Missing.Take(4)) + (check.Missing.Count > 4 ? $"; and {check.Missing.Count - 4} more" : string.Empty),
        check.Ready < check.Of ? check.Why : string.Empty, check)).ToList();

    private void Copy()
    {
        if (_report is null) return;
        var lines = new[] { "Domain\tWhat is checked\tReady\tOf\tWhat is missing" }
            .Concat(_report.Checks.Select(check => $"{check.Domain}\t{check.Name}\t{check.Ready}\t{check.Of}\t{string.Join("; ", check.Missing)}"));
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, lines));
            DialogLook.Say(_said, "Copied, tab apart.");
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            DialogLook.Say(_said, "The clipboard is in use by another program - try again.");
        }
    }
}
