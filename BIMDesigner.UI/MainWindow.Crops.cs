using System.Windows.Threading;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;

namespace BIMDesigner.UI;

/// <summary>
/// Crop regions and scope boxes in the window (round 228): each plan's Crop View, Crop Region
/// Visible and Scope Box, in its Properties.
/// </summary>
public partial class MainWindow
{
    private static readonly ParameterDefinition CropViewParameter =
        new("Crop View", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Extents);

    private static readonly ParameterDefinition CropShownParameter =
        new("Crop Region Visible", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Extents);

    private static readonly ParameterDefinition ScopeBoxParameter =
        new("Scope Box", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Extents);

    /// <summary>A plan's crop, in its Properties: whether it is cropped, whether its box shows, and the scope box it is set to.</summary>
    private IEnumerable<ParameterValue> CropChoices(ViewReference view)
    {
        if (!ViewCrops.Croppable(view)) yield break;

        yield return ParameterValue.BindFlagCommand(CropViewParameter,
            () => _document.ViewSettings.CropOf(view) is { Active: true },
            (bool on, out string? message) => Cropping(() => ViewCrops.Crop(_document, view, on), out message));

        yield return ParameterValue.BindFlagCommand(CropShownParameter,
            () => _document.ViewSettings.CropOf(view) is { Shown: true },
            (bool shown, out string? message) => Cropping(() => ViewCrops.Show(_document, view, shown), out message));

        // The boxes reaching the plan's storey, by name.
        var boxes = ScopeBoxes.On(_document, view.TargetId).ToList();
        var names = new[] { "None" }.Concat(boxes.Select(box => box.Name)).Distinct(StringComparer.Ordinal).ToList();
        yield return ParameterValue.BindChoiceCommand(ScopeBoxParameter,
            () => ViewCrops.BoxOf(_document, view)?.Name ?? "None",
            (string name, out string? message) =>
                Cropping(() => new SetViewScopeBoxCommand(_document, view, boxes.FirstOrDefault(box => box.Name == name)?.Id), out message),
            names);
    }

    /// <summary>A crop change made, or refused with why; the plan redrawn after it.</summary>
    private IUndoableCommand? Cropping(Func<IUndoableCommand> make, out string? message)
    {
        try
        {
            var command = make();
            message = null;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                Plan.RefreshModel();
                RefreshProperties();
            });
            return command;
        }
        catch (ArgumentException refused)
        {
            message = refused.ParamName is { } name ? refused.Message.Replace($" (Parameter '{name}')", string.Empty) : refused.Message;
            return null;
        }
    }
}
