using System.Windows.Media;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.UI.Controls;

/// <summary>
/// Cable trays drawn on the plan (round 186), as a run of ducts is: a click where it starts - anywhere, or a tray's end - then each point it runs to, level at its
/// offset, its underside so high over the storey; ending on another tray's end joins it there, at that tray's height. Esc or a double-click stops it.
/// </summary>
public partial class PlanView
{
    /// <summary>The cable tray type new trays are drawn in.</summary>
    public Guid ActiveCableTrayTypeId { get; set; }

    /// <summary>The size new trays are drawn at, mm - or 0 for the type's nearest to 300 wide.</summary>
    public double NewCableTrayWidth { get; set; }

    public double NewCableTrayHeight { get; set; }

    /// <summary>How high above the level a run's underside goes, mm.</summary>
    public double NewCableTrayOffset { get; set; } = 2700;

    private Point3D? _trayFrom;
    private Point2D? _trayHover;

    /// <summary>Where a click lands: a tray's end within reach, at its height, or the point clicked at the run's height.</summary>
    private (Point3D At, CableTray? End) TrayTargetAt(Point2D raw, double height)
    {
        var reach = 12 / PixelsPerMm;
        var end = OnActiveLevel<CableTray>()
            .SelectMany(tray => new[] { tray.Ends(Document!).Start, tray.Ends(Document!).End }.Select(at => (Tray: tray, At: at)))
            .Select(entry => (entry.Tray, entry.At, Distance: new Point2D(entry.At.X, entry.At.Y).DistanceTo(raw)))
            .Where(entry => entry.Distance <= reach && (_trayFrom is null || new Point2D(entry.At.X, entry.At.Y).DistanceTo(new Point2D(_trayFrom.Value.X, _trayFrom.Value.Y)) > 1))
            .OrderBy(entry => entry.Distance).FirstOrDefault();
        return end.Tray is not null ? (end.At, end.Tray) : (Point3D.On(raw, height), null);
    }

    /// <summary>A click with the Cable Tray tool: where a run starts, then each point it goes to, until it ends on another tray.</summary>
    public bool ClickCableTray(Point2D raw)
    {
        if (Document is null || Document.FindLevel(ActiveLevelId) is not { } level) return false;
        var type = Document.FindType<CableTrayType>(ActiveCableTrayTypeId) ?? Document.TypesOf<CableTrayType>().FirstOrDefault(each => Core.Documents.ProjectTemplates.Fits(Document, each));
        if (type is null) return false;

        if (_trayFrom is null)
        {
            _trayFrom = TrayTargetAt(raw, level.Elevation + NewCableTrayOffset).At;
            HintChanged?.Invoke(this, $"A {CableTrayType.Title(type.Kind).ToLowerInvariant()} from here: click where it runs to - its underside {Core.Units.FormatLength(_trayFrom.Value.Z - level.Elevation)} up - and end it on another tray's end, or Esc to stop.");
            InvalidateVisual();
            return true;
        }

        var (at, joined) = TrayTargetAt(raw, _trayFrom.Value.Z);
        var to = joined is null ? at with { Z = _trayFrom.Value.Z } : at;
        var from = _trayFrom.Value;
        if (Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2) + Math.Pow(to.Z - from.Z, 2)) < 1) return false;

        var size = NewCableTrayWidth > 0 ? CableTraySizes.Nearest(type, NewCableTrayWidth, NewCableTrayHeight) : CableTraySizes.Nearest(type, 300, 50);
        var tray = new CableTray
        {
            TypeId = type.Id, LevelId = ActiveLevelId, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
            StartOffset = from.Z - level.Elevation, EndOffset = to.Z - level.Elevation, Width = size.Width, Height = size.Height
        };
        Apply(new AddElementCommand(Document, tray, "Draw Cable Tray"));
        if (joined is not null)
        {
            _trayFrom = null;
            HintChanged?.Invoke(this, $"Cable tray joined, {Core.Units.Metres(tray.Length, "0.00")}. Click where the next run starts.");
        }
        else
        {
            _trayFrom = to;
            HintChanged?.Invoke(this, $"Cable tray {Core.Units.Metres(tray.Length, "0.00")}. Click where it goes next, or end it on another tray; Esc to stop.");
        }

        ModelChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
        return true;
    }

    private bool CancelCableTray()
    {
        if (_trayFrom is null) return false;
        _trayFrom = null;
        InvalidateVisual();
        return true;
    }

    private void CableTrayHover(Point2D at)
    {
        _trayHover = at;
        InvalidateVisual();
    }

    /// <summary>The tray the next click would draw, from where the run is to the cursor.</summary>
    private void DrawCableTrayPreview(DrawingContext dc)
    {
        if (ActiveTool != PlanTool.CableTray || _trayFrom is not { } from || _trayHover is not { } hover) return;
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x80, 0xC0, 0x84, 0x30)), Math.Max(2, (NewCableTrayWidth > 0 ? NewCableTrayWidth : 300) * PixelsPerMm)) { DashStyle = DashStyles.Dash };
        dc.DrawLine(pen, ModelToScreen(new Point2D(from.X, from.Y)), ModelToScreen(hover));
    }

    /// <summary>The cable trays on this level under a point.</summary>
    private IEnumerable<CableTray> CableTraysAt(Point2D model) =>
        OnActiveLevel<CableTray>().Where(tray => tray.Upright
            ? tray.Start.DistanceTo(model) <= Math.Max(tray.Width / 2, 0) + 5 / PixelsPerMm
            : Line2D.DistanceFromSegment(model, tray.Start, tray.End) <= Math.Max(tray.Width / 2, 5 / PixelsPerMm));
}
