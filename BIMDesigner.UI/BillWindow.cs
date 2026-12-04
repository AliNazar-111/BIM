using System.IO;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Infrastructure.Interoperability;
using Microsoft.Win32;

namespace BIMDesigner.UI;

/// <summary>
/// The bill of quantities (round 188): the model measured by NRM2, work section by work section - each item's reference, its rule, its description, quantity
/// and unit - and below it what the model holds that could not be measured. Picking an item goes to what it was measured from. It follows the model as it
/// changes; Export writes it as a workbook, unpriced, its rate and amount columns left for pricing.
/// </summary>
internal sealed class BillWindow : System.Windows.Window
{
    private readonly MainWindow _main;
    private readonly DataGrid _list = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, CanUserAddRows = false,
        SelectionMode = DataGridSelectionMode.Single, Margin = new Thickness(16, 0, 16, 6)
    };
    private readonly TextBlock _said = new();
    private readonly TextBlock _missing = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 8) };
    private Bill? _bill;

    /// <summary>An item as a row - or a work section's heading, with no quantity.</summary>
    internal sealed record Row(string Item, string Rule, string Description, string Quantity, string Unit, BillItem? Source);

    public BillWindow(MainWindow main)
    {
        _main = main;
        DialogLook.Apply(this, "Bill of Quantities - NRM2", 1100, 640);
        MinWidth = 640;
        MinHeight = 320;

        // Descriptions wrap, each row as tall as its text.
        _list.RowHeight = double.NaN;
        _list.MinRowHeight = 28;
        var wrapped = new Style(typeof(TextBlock));
        wrapped.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
        var right = new Style(typeof(TextBlock));
        right.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
        foreach (var (header, path, width, style) in new[]
                 {
                     ("Item", nameof(Row.Item), new DataGridLength(60), (Style?)null), ("NRM2 rule", nameof(Row.Rule), new DataGridLength(95), null),
                     ("Description", nameof(Row.Description), new DataGridLength(1, DataGridLengthUnitType.Star), wrapped),
                     ("Quantity", nameof(Row.Quantity), new DataGridLength(85), right), ("Unit", nameof(Row.Unit), new DataGridLength(50), null)
                 })
            _list.Columns.Add(new DataGridTextColumn { Header = header, Binding = new System.Windows.Data.Binding(path), Width = width, ElementStyle = style });
        // A work section's heading row in bold.
        var heading = new DataTrigger { Binding = new System.Windows.Data.Binding(nameof(Row.Source)), Value = null };
        heading.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
        var rows = new Style(typeof(DataGridRow), _list.TryFindResource(typeof(DataGridRow)) as Style);
        rows.Triggers.Add(heading);
        _list.RowStyle = rows;
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is Row { Source: { } item })
            {
                var elements = item.From.Select(id => _main.Document.FindElement(id)).OfType<Core.Elements.Element>().ToList();
                if (elements.Count > 0) _main.GoTo(elements);
            }
        };

        var export = new Button { Content = "Export...", ToolTip = "Write the bill as an Excel workbook, unpriced: its rate and amount columns left for pricing" };
        export.Click += (_, _) => Export();
        var close = new Button { Content = "Close", IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();

        var root = new DockPanel();
        root.Children.Add(DialogLook.Footer(_said, export, close));
        root.Children.Add(DialogLook.Intro((Core.Architecture.ClearanceStandards.IsUs(main.Document.ProjectInformation.ClearanceStandard)
                                               ? "NRM 2 is the UK's method of measurement; a US bill is usually set out by CSI MasterFormat, which is not done here - this is NRM 2's. "
                                               : string.Empty)
                                           + "The model measured by NRM 2 (RICS, 2nd edition), work section by work section: net as fixed, each quantity to the whole unit "
                                           + "and tonnes to two places, voids deducted as each section has it. Pick an item to go to what it was measured from."));
        var missing = new Expander { Header = "Not measured", Content = new ScrollViewer { Content = _missing, MaxHeight = 140, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Margin = new Thickness(16, 0, 16, 4) };
        DockPanel.SetDock(missing, Dock.Bottom);
        root.Children.Add(missing);
        root.Children.Add(_list);
        Content = root;

        _main.History.Changed += OnHistoryChanged;
        Closed += (_, _) => _main.History.Changed -= OnHistoryChanged;
        Refresh();
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>The bill as the model now stands.</summary>
    internal Bill Refresh()
    {
        _bill = BillOfQuantities.Of(_main.Document);
        _list.ItemsSource = Rows(_bill);
        _missing.Text = _bill.NotMeasured.Count == 0 ? "Everything the model holds was measured." : string.Join(Environment.NewLine, _bill.NotMeasured.Select(note => $"- {note}"));
        DialogLook.Say(_said, $"{_bill.Count} item{(_bill.Count == 1 ? string.Empty : "s")} in {_bill.Sections.Count} work section{(_bill.Sections.Count == 1 ? string.Empty : "s")}; "
                              + (_bill.NotMeasured.Count == 0 ? "everything measured." : $"{_bill.NotMeasured.Count} thing{(_bill.NotMeasured.Count == 1 ? string.Empty : "s")} not measured."));
        return _bill;
    }

    internal static IReadOnlyList<Row> Rows(Bill bill) => bill.Sections.SelectMany(section =>
        new[] { new Row(string.Empty, $"/{section.Number:00}", $"WORK SECTION {section.Number}: {section.Title.ToUpperInvariant()}", string.Empty, string.Empty, null) }
            .Concat(section.Items.Select(item => new Row(item.Reference, item.Rule, item.Description, item.Said, item.UnitSaid, item)))).ToList();

    private void Export()
    {
        var dialog = new SaveFileDialog { Title = "Export Bill of Quantities", Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = $"{_main.Document.ProjectInformation.Name} bill of quantities.xlsx" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            using var file = File.Create(dialog.FileName);
            BillReports.WriteXlsx(file, _main.Document);
            DialogLook.Say(_said, $"Saved {Path.GetFileName(dialog.FileName)}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { DialogLook.Say(_said, exception.Message); }
    }
}
