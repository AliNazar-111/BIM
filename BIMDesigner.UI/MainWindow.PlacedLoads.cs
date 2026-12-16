using System.Globalization;
using System.Windows;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.UI;

/// <summary>The option bar of the Point, Line and Area Load tools (round 236): nature, value, direction, offset and what it is.</summary>
public partial class MainWindow
{
    private void ShowLoadOptions()
    {
        _loadingOptions = true;
        var us = _document.ProjectInformation.ClearanceStandard.IsUs();
        var tool = Plan.ActiveTool;
        LoadOptionsTitle.Text = tool switch { PlanTool.LineLoad => "Line load", PlanTool.AreaLoad => "Area load", _ => "Point load" };
        LoadNaturePicker.ItemsSource = PlacedLoads.Natures.Select(nature => $"{PlacedLoads.NatureSaid(nature, us)} ({PlacedLoads.CaseName(nature, us)})").ToList();
        LoadNaturePicker.SelectedIndex = Math.Max(0, PlacedLoads.Natures.ToList().IndexOf(Plan.ActiveLoadNature));
        var (value, factor, unit) = LoadValue(tool);
        LoadValueBox.Text = (value * factor).ToString("0.##", CultureInfo.CurrentCulture);
        LoadUnitText.Text = unit;
        LoadWayPicker.ItemsSource = PlacedLoads.Ways.Select(way => way.Said).ToList();
        LoadWayPicker.SelectedItem = PlacedLoads.WaySaid(Plan.ActiveLoadWay);
        LoadOffsetBox.Text = LengthText(Plan.ActiveLoadOffset);
        LoadDescriptionBox.Text = Plan.ActiveLoadDescription;
        _loadingOptions = false;
    }

    /// <summary>The tool's value as kept, the factor it is shown at, and the unit it is shown in.</summary>
    private (double Value, double Factor, string Unit) LoadValue(PlanTool tool) => tool switch
    {
        PlanTool.LineLoad => (Plan.ActiveLineLoad, Units.Imperial ? Units.PoundsPerFootPerKilonewtonPerMetre : 1, Units.Imperial ? "lb/ft" : "kN/m"),
        PlanTool.AreaLoad => (Plan.ActiveAreaLoad, Units.Imperial ? Units.PoundsPerSquareFootPerKilopascal : 1, Units.Imperial ? "psf" : "kN/m²"),
        _ => (Plan.ActivePointLoad, Units.Imperial ? Units.PoundsPerKilonewton : 1, Units.Imperial ? "lb" : "kN")
    };

    private void OnLoadOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingOptions || Plan is null) return;

        if (LoadNaturePicker.SelectedIndex >= 0 && LoadNaturePicker.SelectedIndex < PlacedLoads.Natures.Count) Plan.ActiveLoadNature = PlacedLoads.Natures[LoadNaturePicker.SelectedIndex];
        var (_, factor, _) = LoadValue(Plan.ActiveTool);
        if (double.TryParse(LoadValueBox.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var shown) && double.IsFinite(shown) && shown > 0 && shown / factor <= 100_000)
        {
            var kept = shown / factor;
            switch (Plan.ActiveTool)
            {
                case PlanTool.LineLoad: Plan.ActiveLineLoad = kept; break;
                case PlanTool.AreaLoad: Plan.ActiveAreaLoad = kept; break;
                default: Plan.ActivePointLoad = kept; break;
            }
        }

        if (LoadWayPicker.SelectedItem is string way && PlacedLoads.Ways.FirstOrDefault(each => each.Said == way) is { Said: not null } chosen) Plan.ActiveLoadWay = chosen.Way;
        if (TryLength(LoadOffsetBox.Text, out var offset) && Math.Abs(offset) <= 100_000) Plan.ActiveLoadOffset = offset;
        Plan.ActiveLoadDescription = LoadDescriptionBox.Text?.Trim() ?? string.Empty;
        ShowLoadOptions();
    }
}
