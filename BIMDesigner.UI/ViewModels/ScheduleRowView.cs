using System.ComponentModel;
using System.Windows.Media;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;

namespace BIMDesigner.UI.ViewModels;

/// <summary>A schedule cell that was edited, and what it held either side of the change.</summary>
public sealed class ScheduleCellEditedEventArgs : EventArgs
{
    public ScheduleCellEditedEventArgs(ParameterValue parameter, object? oldValue, object? newValue)
    {
        Parameter = parameter;
        OldValue = oldValue;
        NewValue = newValue;
    }

    public ParameterValue Parameter { get; }

    public object? OldValue { get; }

    public object? NewValue { get; }
}

/// <summary>
/// One row of the schedule grid.
///
/// Its cells are the element's own live parameters, so typing into the table writes to the
/// model - the bidirectional editing section 6.4 asks for. A schedule is a view of the
/// building, not a report about it, and the difference shows the moment someone corrects a
/// door number in the table and expects the door to change.
/// </summary>
public sealed class ScheduleRowView : INotifyPropertyChanged
{
    private readonly ScheduleRow _row;

    /// <param name="groups">The groups the row is in, outermost first, each as the grid heads it.</param>
    /// <param name="colour">The colour a cell of the row is given by the schedule's formatting, or null.</param>
    public ScheduleRowView(ScheduleRow row, IReadOnlyList<ScheduleGridHeading>? groups = null, Func<ScheduleRow, string, ColourRgb?>? colour = null)
    {
        _row = row;
        Groups = groups ?? Array.Empty<ScheduleGridHeading>();
        Colours = new CellColours(field => colour?.Invoke(_row, field));
    }

    public Element Element => _row.Element;

    /// <summary>The linked model the row is from; null for this project's own.</summary>
    public BIMDesigner.Core.Coordination.ModelLink? Link => _row.Link;

    /// <summary>Each cell's background by its field: what conditional formatting colours it, or nothing.</summary>
    public CellColours Colours { get; private set; }

    /// <summary>The groups the row is in, outermost first: what the grid groups on, one depth each.</summary>
    public IReadOnlyList<ScheduleGridHeading> Groups { get; }

    /// <summary>
    /// Indexed by field name so the grid can bind columns it only learns about at runtime.
    /// A rejected edit leaves the model alone and the cell reverts.
    /// </summary>
    public string this[string field]
    {
        get => _row.Text(field);
        set
        {
            var cell = _row[field];
            if (cell is null || cell.IsReadOnly) return;

            var before = cell.Value;
            var accepted = cell.TrySetFromText(value);

            Refresh();

            if (accepted && !Equals(before, cell.Value))
                CellEdited?.Invoke(this, new ScheduleCellEditedEventArgs(cell, before, cell.Value));
        }
    }

    /// <summary>Raised after an edit the model accepted, so it can be recorded and redrawn.</summary>
    public event EventHandler<ScheduleCellEditedEventArgs>? CellEdited;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Tells the grid every cell may have changed - one edit can move several.</summary>
    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        Colours = new CellColours(Colours.Lookup);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Colours)));
    }

    /// <summary>A field's name as a binding path to it by index: its commas and brackets escaped.</summary>
    public static string IndexPath(string field) =>
        "[" + field.Replace("^", "^^").Replace(",", "^,").Replace("]", "^]") + "]";
}

/// <summary>
/// A group of the schedule as the grid heads it: its value and what its rows add up to, set
/// further in the deeper it is. One for each group, so two runs alike in their own field but
/// not in a level between are not run together.
/// </summary>
public sealed class ScheduleGridHeading
{
    public ScheduleGridHeading(string text, int depth)
    {
        Text = text;
        Depth = depth;
    }

    public string Text { get; }

    public int Depth { get; }

    /// <summary>How far in the heading sits.</summary>
    public System.Windows.Thickness Indent => new(Depth * 18, 0, 0, 0);

    public override string ToString() => Text;
}

/// <summary>Groups the schedule grid's rows at one depth by the group each is in there.</summary>
public sealed class ScheduleGridGrouping : System.ComponentModel.GroupDescription
{
    private readonly int _depth;

    public ScheduleGridGrouping(int depth) => _depth = depth;

    public override object? GroupNameFromItem(object item, int level, System.Globalization.CultureInfo culture) =>
        item is ScheduleRowView row && _depth < row.Groups.Count ? row.Groups[_depth] : null;

    public override bool NamesMatch(object groupName, object itemName) => ReferenceEquals(groupName, itemName);
}

/// <summary>A row's cell colours, by field - bindable as an indexer.</summary>
public sealed class CellColours
{
    private static readonly Dictionary<ColourRgb, Brush> Brushes = new();

    public CellColours(Func<string, ColourRgb?> lookup) => Lookup = lookup;

    public Func<string, ColourRgb?> Lookup { get; }

    /// <summary>The cell's background, or null to leave it as the grid draws it.</summary>
    public Brush? this[string field]
    {
        get
        {
            if (Lookup(field) is not { } colour) return null;
            if (!Brushes.TryGetValue(colour, out var brush))
            {
                brush = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));
                brush.Freeze();
                Brushes[colour] = brush;
            }

            return brush;
        }
    }
}
