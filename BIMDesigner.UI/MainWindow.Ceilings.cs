using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI;

/// <summary>
/// Reflected ceiling plans in the window (round 227): the Project Browser's Ceiling Plans, one for
/// each storey; opening one; offering them to Place on a sheet; and the Cut Plane every plan view
/// is cut at, in its Properties.
/// </summary>
public partial class MainWindow
{
    private static readonly ParameterDefinition CutPlaneParameter =
        new("Cut Plane", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Extents);

    /// <summary>Opens a storey's reflected ceiling plan.</summary>
    internal void ShowCeilingPlan(Level level)
    {
        Plan.ActiveCallout = null;
        LevelPicker.SelectedItem = level;
        Plan.ActiveCeilingPlan = true;
        ShowPlanView();
        RefreshProjectBrowser();
        RefreshProperties();
        StatusHint.Text = CeilingsSaid(level);
    }

    /// <summary>A storey's ceilings, as the status bar says them when its ceiling plan is opened.</summary>
    private string CeilingsSaid(Level level)
    {
        var ceilings = _document.All<Ceiling>().Where(ceiling => ceiling.LevelId == level.Id).ToList();
        var cut = ViewRanges.CutOf(_document, CeilingPlans.View(level.Id));
        return ceilings.Count == 0
            ? $"{CeilingPlans.Title(level)}: no ceilings yet - cut at {Core.Units.FormatLength(cut)}. Draw them with Ceiling."
            : $"{CeilingPlans.Title(level)}: {ceilings.Count} ceiling{(ceilings.Count == 1 ? string.Empty : "s")}, cut at {Core.Units.FormatLength(cut)} over the floor.";
    }

    /// <summary>The Project Browser's ceiling plans: one for each storey, with how many ceilings it has.</summary>
    private TreeViewItem CeilingPlansItem()
    {
        var plans = new TreeViewItem { Header = "Ceiling Plans", IsExpanded = Plan.ActiveCeilingPlan };
        foreach (var level in _document.Levels.OrderByDescending(level => level.Elevation))
        {
            var count = _document.All<Ceiling>().Count(ceiling => ceiling.LevelId == level.Id);
            var active = Plan.ActiveCeilingPlan && level.Id == Plan.ActiveLevelId && Plan.ActiveCallout is null;
            var item = new TreeViewItem
            {
                Header = count == 0 ? $"{level.Name}  —  no ceilings" : $"{level.Name}  —  {count} ceiling{(count == 1 ? string.Empty : "s")}",
                FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                IsSelected = active
            };
            item.MouseLeftButtonUp += (_, args) =>
            {
                ShowCeilingPlan(level);
                args.Handled = true;
            };
            plans.Items.Add(item);
        }

        return plans;
    }

    /// <summary>What Place offers of the ceiling plans: each storey's that has ceilings.</summary>
    private IEnumerable<SheetViewOption> CeilingPlanOptions() =>
        _document.Levels.OrderBy(level => level.Elevation)
            .Where(level => _document.All<Ceiling>().Any(ceiling => ceiling.LevelId == level.Id))
            .Select(level => new SheetViewOption($"Ceiling Plan: {level.Name}", CeilingPlans.View(level.Id)));

    /// <summary>
    /// A plan view's Cut Plane: how high over its floor it is cut, set by a command so it is undone
    /// as any edit is. A height the storey cannot be cut at is refused, and says why.
    /// </summary>
    private ParameterValue CutPlaneChoice(Core.Sheets.ViewReference view) =>
        ParameterValue.BindCommand<double>(CutPlaneParameter,
            () => ViewRanges.CutOf(_document, view),
            (double height, out string? message) =>
            {
                message = ViewRanges.Refusal(_document, view, height);
                if (message is not null) return null;
                var command = new SetCutHeightCommand(_document, view, height);
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => Plan.RefreshModel());
                return command;
            });
}
