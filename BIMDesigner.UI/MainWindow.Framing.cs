using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using Microsoft.Win32;

namespace BIMDesigner.UI;

/// <summary>
/// The Framing panel: frame the selected walls with studs, floors with joists and roofs with
/// rafters, list what the frames are cut from, and take a frame out again. A frame's section,
/// spacing and the rest are in Properties when it is selected - click a stud, a joist or a rafter
/// in plan, or the frame in 3D.
/// </summary>
public partial class MainWindow
{
    /// <summary>The frame of a wall, a floor or a roof, or none.</summary>
    private Element? FrameOf(Element element) => element switch
    {
        Wall wall => WallFramings.Of(_document, wall),
        Slab slab => SlabFramings.Of(_document, slab),
        _ => null
    };

    /// <summary>Whether a floor's or roof's build-up has joists or rafters in it to frame, or it is framed.</summary>
    private bool Framable(Slab slab) =>
        SlabFramings.Of(_document, slab) is not null || SlabFramings.LayerOf(_document, _document.FindType<SlabType>(slab.TypeId)) is not null;

    /// <summary>The frames selected, and those of the walls, floors and roofs selected.</summary>
    private List<Element> SelectedFrames() =>
        Plan.SelectedElements.Select(element => element is WallFraming or SlabFraming ? element : FrameOf(element)).OfType<Element>().Distinct().ToList();

    private void OnFrameWalls(object sender, RoutedEventArgs e)
    {
        var hosts = Plan.SelectedElements.Where(element => element is Wall or Floor or Roof).ToList();
        if (hosts.Count == 0)
        {
            StatusHint.Text = "Select the walls, floor or roof to frame first.";
            return;
        }

        string? WhyNot(Element host) => host is Wall wall ? WallFramings.WhyNot(_document, wall) : SlabFramings.WhyNot(_document, (Slab)host);

        // Those framed already have their frames picked out instead, to change.
        var existing = hosts.Select(FrameOf).OfType<Element>().ToList();
        var toFrame = hosts.Where(host => WhyNot(host) is null).ToList();
        if (toFrame.Count == 0 && existing.Count == 0)
        {
            StatusHint.Text = WhyNot(hosts[0]) ?? "Those cannot be framed.";
            return;
        }

        var frames = new List<Element>();
        if (toFrame.Count > 0)
        {
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                frames.AddRange(toFrame.Select(host => host is Wall wall ? (Element)WallFramings.New(_document, wall) : SlabFramings.New(_document, (Slab)host)));
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }

            var title = toFrame.All(host => host is Wall) ? "Frame Walls" : toFrame.All(host => host is Floor) ? "Frame Floors" : toFrame.All(host => host is Roof) ? "Frame Roofs" : "Frame";
            _history.Execute(new AddElementsCommand(_document, frames, title));
            AfterHistoryChange();
        }

        // The frames selected, so what they are made of - Section, Spacing, plates, noggings, ties -
        // is there in Properties to change.
        Plan.SelectMany(frames.Concat(existing).ToList());
        if (frames.Count == 0)
        {
            StatusHint.Text = "Framed already: the frame is selected - change its Spacing, Section and the rest in Properties.";
            return;
        }

        var said = new List<string>();
        if (frames.OfType<WallFraming>().ToList() is { Count: > 0 } walls)
            said.Add($"{walls.Count} {(walls.Count == 1 ? "wall" : "walls")} framed: {walls.Sum(frame => WallFramings.Layout(_document, frame).Count(member => member.IsUpright))} studs");
        foreach (var framing in frames.OfType<SlabFraming>())
        {
            var members = SlabFramings.Layout(_document, framing);
            var roof = SlabFramings.Host(_document, framing) is Roof;
            var problems = SlabFramings.Problems(_document, framing);
            said.Add($"{(roof ? "Roof" : "Floor")} framed: {members.Count} timbers, {SlabFramings.Description(_document, framing)}{(problems.Count == 0 ? string.Empty : $" - {problems[0].TrimEnd('.')}")}");
        }

        var untick = string.Join(" and ", new[] { (frames.Any(frame => frame is WallFraming), "Walls"), (frames.OfType<SlabFraming>().Any(frame => SlabFramings.Host(_document, frame) is Floor), "Floors"),
            (frames.OfType<SlabFraming>().Any(frame => SlabFramings.Host(_document, frame) is Roof), "Roofs") }.Where(each => each.Item1).Select(each => each.Item2));
        StatusHint.Text = $"{string.Join("; ", said)}. Selected - change Section, Spacing and the rest in Properties. In 3D, untick {untick} to see the frame; Cut List lists what to cut.";
    }

    private void OnRemoveFraming(object sender, RoutedEventArgs e)
    {
        var frames = SelectedFrames();
        if (frames.Count == 0)
        {
            StatusHint.Text = "Select a framed wall, floor or roof, or its frame, to take the frame out.";
            return;
        }

        _history.Execute(new DeleteElementsCommand(_document, frames));
        Plan.Select(null);
        AfterHistoryChange();
        StatusHint.Text = "Frame taken out.";
    }

    /// <summary>The cut list of the frames selected - or of the selected walls', floors' and roofs', or every frame in the project.</summary>
    private void OnCutList(object sender, RoutedEventArgs e)
    {
        var chosen = SelectedFrames();
        var frames = chosen.Count > 0 ? chosen : _document.Elements.Where(element => element is WallFraming or SlabFraming).ToList();
        if (frames.Count == 0)
        {
            StatusHint.Text = "Nothing is framed yet: select walls, a floor or a roof, and Frame them first.";
            return;
        }

        var rows = WallFramings.CutList(_document, frames.OfType<WallFraming>()).Concat(SlabFramings.CutList(_document, frames.OfType<SlabFraming>())).ToList();
        var grid = new DataGrid
        {
            ItemsSource = rows.Select(row => new
            {
                row.Member, row.Section, Length = Units.FormatLength(row.Length), row.Quantity,
                Total = Units.FormatLength(row.TotalLength), For = row.Walls
            }).ToList(),
            IsReadOnly = true, AutoGenerateColumns = true, CanUserSortColumns = true, HeadersVisibility = DataGridHeadersVisibility.Column,
            Margin = new Thickness(12, 12, 12, 6)
        };

        var totals = string.Join("    ", rows.GroupBy(row => row.Section)
            .Select(group => $"{group.Key}: {group.Sum(row => row.Quantity)} pieces, {Units.FormatLength(group.Sum(row => row.TotalLength))}"));
        var summary = new TextBlock { Text = totals, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0, 12, 8) };

        var export = new Button { Content = "Export CSV", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0) };
        var close = new Button { Content = "Close", Padding = new Thickness(18, 5, 18, 5), IsCancel = true };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(12, 0, 12, 12) };
        buttons.Children.Add(export);
        buttons.Children.Add(close);

        var layout = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        DockPanel.SetDock(summary, Dock.Bottom);
        layout.Children.Add(buttons);
        layout.Children.Add(summary);
        layout.Children.Add(grid);

        var window = new System.Windows.Window
        {
            Title = $"Cut List - {frames.Count} {(frames.Count == 1 ? "frame" : "frames")}", Content = layout, Owner = this,
            Width = 820, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = TryFindResource("Bg.Panel") as System.Windows.Media.Brush ?? Background
        };

        export.Click += (_, _) =>
        {
            var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "Cut List.csv" };
            if (dialog.ShowDialog(window) != true) return;
            File.WriteAllText(dialog.FileName, CutListCsv(rows), Encoding.UTF8);
            StatusHint.Text = $"Cut list saved to {dialog.FileName}.";
        };
        close.Click += (_, _) => window.Close();
        window.ShowDialog();
    }

    /// <summary>A cut list as comma-separated values, lengths in millimetres.</summary>
    public static string CutListCsv(IReadOnlyList<CutListRow> rows)
    {
        static string Quote(string text) => text.Contains(',') || text.Contains('"') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;

        var csv = new StringBuilder("Member,Section,Length (mm),Quantity,Total length (mm),For\r\n");
        foreach (var row in rows)
            csv.Append($"{Quote(row.Member)},{Quote(row.Section)},{row.Length:0},{row.Quantity},{row.TotalLength:0},{Quote(row.Walls)}\r\n");
        return csv.ToString();
    }
}
