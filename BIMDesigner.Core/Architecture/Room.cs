using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A room (specification sections 3.7 and 13.4).
///
/// A room stores where it is, not what shape it is. Its outline, area, perimeter and volume
/// are found from the walls around it every time they are asked for, so moving a wall
/// changes the room without anyone editing the room. Storing the shape would make every
/// schedule a snapshot of the building as it was when someone last remembered to refresh.
///
/// When the walls no longer enclose the point, the room is not deleted - it is reported as
/// unenclosed, which is the thing a model-health check needs to see.
/// </summary>
public sealed class Room : Element
{
    public override BuiltInCategory Category => BuiltInCategory.Rooms;

    /// <summary>The point the room was placed at, and where its boundary is traced from.</summary>
    public Point2D Location { get; set; }

    public string Name { get; set; } = "Room";

    public string Number { get; set; } = string.Empty;

    public string Department { get; set; } = string.Empty;

    /// <summary>The dwelling it is in - a flat of a block, a house of a terrace - by name: "Flat 3". None for one in a house of one dwelling, or in a block's common parts.</summary>
    public string Dwelling { get; set; } = string.Empty;

    /// <summary>
    /// Who occupies it - an owner or a tenancy: "Unit 1", "Tenant A". Rooms of different occupancies on a storey are separate occupancies, whose
    /// escape does not pass through one another (Approved Document B Volume 2 2.17).
    /// </summary>
    public string Occupancy { get; set; } = string.Empty;

    public int OccupantCount { get; set; }

    /// <summary>Millimetres above the level. Together with the limit this gives the volume.</summary>
    public double BaseOffset { get; set; }

    /// <summary>Millimetres above the level to the top of the room's volume.</summary>
    public double UpperLimitOffset { get; set; } = 3000;

    public string FloorFinish { get; set; } = string.Empty;

    public string WallFinish { get; set; } = string.Empty;

    public string CeilingFinish { get; set; } = string.Empty;

    public string BaseFinish { get; set; } = string.Empty;

    /// <summary>The temperature it is heated to, °C, where it is set rather than taken from its use.</summary>
    public double? DesignTemperature { get; set; }

    /// <summary>Whether it is not heated at all, whatever its use.</summary>
    public bool Unheated { get; set; }

    /// <summary>
    /// The background noise in it likely to last - over 30 s, BS 5839-1 has it; NFPA 72's average ambient sound level - dB(A), where given: the fire
    /// alarm is to be heard over it (round 257).
    /// </summary>
    public double? BackgroundNoise { get; set; }

    /// <summary>Its code in the project's classification - a space's, in Uniclass its SL table: what COBie and IFC carry.</summary>
    public string ClassificationCode { get; set; } = string.Empty;

    /// <summary>Height of the room's volume, in millimetres.</summary>
    public double Height => Math.Max(0, UpperLimitOffset - BaseOffset);

    /// <summary>
    /// Traces the walls around this room as they stand now. Every quantity below is taken
    /// from the result, so none of them can be stale.
    /// </summary>
    public RoomBoundaryResult GetBoundary(BimDocument document) =>
        ModelCache.Of(document) is { } kept
            ? kept.Keep("room boundary", this, null, null, (Document: document, Room: this),
                static state => RoomBoundary.Trace(state.Document, state.Room.LevelId, state.Room.Location))
            : RoomBoundary.Trace(document, LevelId, Location);

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        // Traced once so every quantity below agrees with the others.
        var boundary = GetBoundary(document);

        // Identity data - what appears on plans, schedules and colour fills (section 13.4)
        yield return ParameterValue.Bind(RoomParameters.Name, () => Name, v => Name = v);
        yield return ParameterValue.Bind(RoomParameters.Number, () => Number, v => Number = v);
        yield return ParameterValue.Bind(RoomParameters.Department, () => Department, v => Department = v);
        yield return ParameterValue.Bind(RoomParameters.Dwelling, () => Dwelling, v => Dwelling = v?.Trim() ?? string.Empty);
        if (Dwellings.Of(this) is { Length: > 0 } dwelling)
        {
            yield return ParameterValue.ReadOnly(RoomParameters.DwellingArea, () => Dwellings.Area(document, document.All<Room>().Where(room => string.Equals(Dwellings.Of(room), dwelling, StringComparison.OrdinalIgnoreCase))));
            if (!document.ProjectInformation.ClearanceStandard.IsUs())
                yield return ParameterValue.ReadOnly(RoomParameters.DwellingSize, () => Dwellings.Verdict(document, dwelling) ?? "No bedroom with a bed in it to size it by");
        }
        yield return ParameterValue.ReadOnly(RoomParameters.Escape, () => Escape.Describe(document, this));
        yield return ParameterValue.Bind(RoomParameters.Occupancy, () => Occupancy, v => Occupancy = v);
        yield return ParameterValue.Bind(
            RoomParameters.OccupantCount,
            () => OccupantCount,
            v => { if (v >= 0) OccupantCount = v; });

        // Constraints - the vertical extent the volume is computed over
        yield return ParameterValue.BindChoice(
            RoomParameters.Level,
            () => document.FindLevel(LevelId)?.Name ?? string.Empty,
            v =>
            {
                var level = document.Levels.FirstOrDefault(l => l.Name == v);
                if (level is not null) LevelId = level.Id;
            },
            document.Levels.Select(l => l.Name).ToArray());

        yield return ParameterValue.Bind(RoomParameters.BaseOffset, () => BaseOffset, v => BaseOffset = v);
        yield return ParameterValue.Bind(
            RoomParameters.UpperLimit,
            () => UpperLimitOffset,
            v => { if (v > BaseOffset) UpperLimitOffset = v; });

        // Dimensions - all traced from the bounding walls, never stored.
        //
        // When the walls do not enclose the point there is no area, and saying so is the whole
        // point: a room that quietly reported 0.00 m² would put a real-looking number in an
        // area schedule, and that is how a wrong area reaches a client. No value at all cannot
        // be mistaken for a measurement.
        yield return ParameterValue.ReadOnly(RoomParameters.Enclosed, () => boundary.IsEnclosed);

        yield return ParameterValue.ReadOnly(
            RoomParameters.Area, () => boundary.IsEnclosed ? boundary.Area : (double?)null);

        yield return ParameterValue.ReadOnly(
            RoomParameters.Perimeter, () => boundary.IsEnclosed ? boundary.Perimeter : (double?)null);

        // Under what is over it: a ceiling, the storey above, a sloping roof - measured once; in the US at the IRC's heights.
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var ceiling = us && boundary.IsEnclosed ? RoomHeadroom.UsCeilingOf(document, this, boundary.Polygon) : RoomHeadroom.FullHeadroom;
        var space = new Lazy<RoomSpace?>(() => boundary.IsEnclosed
            ? us ? RoomHeadroom.Measure(document, this, RoomHeadroom.UsCounted, ceiling) : RoomHeadroom.Measure(document, this)
            : null);

        yield return ParameterValue.ReadOnly(RoomParameters.Volume, () => space.Value?.Volume);
        yield return ParameterValue.ReadOnly(RoomParameters.Height, () => Height);
        yield return ParameterValue.ReadOnly(RoomParameters.LowestHeadroom, () => space.Value?.Lowest);
        yield return ParameterValue.ReadOnly(RoomParameters.HighestHeadroom, () => space.Value?.Highest);
        yield return ParameterValue.ReadOnly(us ? RoomParameters.UsCountedArea : RoomParameters.CountedArea, () => space.Value?.AreaCounted);
        yield return ParameterValue.ReadOnly(us ? ceiling >= RoomHeadroom.UsCeiling ? RoomParameters.UsFullHeightArea : RoomParameters.UsWetFullHeightArea : RoomParameters.FullHeightArea,
            () => space.Value?.AreaFullHeight);
        yield return ParameterValue.ReadOnly(us ? RoomParameters.UsCeilingHeight : RoomParameters.SpaceStandard, () => space.Value is { } measured
            ? us ? RoomHeadroom.UsVerdict(measured, ceiling)
            : measured.FullHeightShare >= RoomHeadroom.FullHeightShare
                ? $"Meets it: {measured.FullHeightShare:P0} at 2.3 m or more"
                : $"Short: {measured.FullHeightShare:P0} at 2.3 m or more, 75% needed"
            : null);
        // Whether it is big enough for the beds in it, as a bedroom: only shown for one with a bed.
        if (Bedrooms.Verdict(document, this) is { } bedroom)
            yield return ParameterValue.ReadOnly(RoomParameters.BedroomSize, () => bedroom);

        // As a kitchen: its work triangle, and so on - only shown for one with a sink or a hob.
        if (Kitchens.Verdict(document, this) is { } kitchen)
            yield return ParameterValue.ReadOnly(RoomParameters.Kitchen, () => kitchen);

        // As a WC or bathroom: what is in it, and whether its WC has its basin - only for one with a WC, a bath or a shower.
        if (Bathrooms.Verdict(document, this) is { } sanitary)
            yield return ParameterValue.ReadOnly(RoomParameters.Sanitary, () => sanitary);

        // As a bedroom of a building other than a dwelling - a hotel's - what Approved Document M Volume 2 asks of it (round 104).
        if (Lodging.Verdict(document, this) is { } lodging)
            yield return ParameterValue.ReadOnly(RoomParameters.Lodging, () => lodging);

        // As a corridor or a lobby of a building other than a dwelling: its clear width and passing places, its length between its doors (round 106).
        if (Architecture.Circulation.Verdict(document, this) is { } circulation)
            yield return ParameterValue.ReadOnly(RoomParameters.Circulation, () => circulation);

        // Its audience seating, counters and hearing enhancement, in a building other than a dwelling (round 108).
        if (Architecture.Facilities.Verdict(document, this) is { } facilities)
            yield return ParameterValue.ReadOnly(RoomParameters.Facilities, () => facilities);

        // Which room for residential purposes it is part of - a hotel's bedroom and its en-suite - whose walls and floors to the rest separate (round 105).
        if (Lodging.Residence(document, this) is { } residence)
            yield return ParameterValue.ReadOnly(RoomParameters.Residence, () => residence);

        // As toilet accommodation in a building other than a dwelling: which of Approved Document T's types it is, and what it lacks.
        if (Toilets.Verdict(document, this) is { } toilet)
            yield return ParameterValue.ReadOnly(RoomParameters.Toilet, () => toilet);

        // Its extract, and in the US its lights and receptacles - only for a room that asks something of them.
        if (Architecture.Services.Verdict(document, this) is { } services)
            yield return ParameterValue.ReadOnly(RoomParameters.Services, () => services);

        // The noise its fire alarm is to be heard over, where the building has sounders or one is given (round 257).
        if (BackgroundNoise is not null || AlarmSound.Sounders(document).Count > 0)
            yield return ParameterValue.Bind(RoomParameters.BackgroundNoise,
                () => BackgroundNoise is { } noise ? $"{noise:0.#} dB(A)" : "Not given",
                v =>
                {
                    var text = (v ?? string.Empty).Trim();
                    if (text.Length == 0 || text.StartsWith("not", StringComparison.OrdinalIgnoreCase) || text.StartsWith("no", StringComparison.OrdinalIgnoreCase)) BackgroundNoise = null;
                    else if (double.TryParse(text.Replace("dB(A)", string.Empty, StringComparison.OrdinalIgnoreCase).Replace("dBA", string.Empty, StringComparison.OrdinalIgnoreCase).Trim(),
                                 System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var level) && level is > 0 and < 140)
                        BackgroundNoise = Math.Round(level, 1);
                });

        // The alarms it lacks: a smoke alarm near its door, a heat alarm, a carbon monoxide alarm by its boiler or stove.
        if (Architecture.Alarms.Verdict(document, this) is { } alarms)
            yield return ParameterValue.ReadOnly(RoomParameters.Alarms, () => alarms);

        // Its windows: an escape window where one is asked for, the air and light they let in.
        if (Architecture.WindowRules.Verdict(document, this) is { } windows)
            yield return ParameterValue.ReadOnly(RoomParameters.Windows, () => windows);

        // Its linings: how readily its walls' faces and its ceiling burn (Approved Document B Table 4.1).
        if (Combustibility.LiningVerdict(document, this) is { } linings)
            yield return ParameterValue.ReadOnly(RoomParameters.Linings, () => linings);

        // Its view out, seated in its middle, as BS EN 17037 grades it.
        yield return ParameterValue.ReadOnly(RoomParameters.ViewOut, () => Views.ViewOut.OfRoom(document, this)?.Said ?? string.Empty);

        yield return ParameterValue.ReadOnly(RoomParameters.BoundingWalls, () => boundary.BoundingWalls.Count);

        // Its heating: the temperature it is kept at, what it loses at the design conditions, and what heats it.
        string Degrees(double celsius) => us ? $"{celsius * 9 / 5 + 32:0} °F" : $"{celsius:0.#} °C";
        yield return ParameterValue.Bind(RoomParameters.DesignTemperature,
            () => Unheated ? "Unheated" : DesignTemperature is { } set ? Degrees(set) : Mep.HeatLoss.ByUse(document, this) is { } byUse ? $"By its use ({Degrees(byUse)})" : "By its use (unheated)",
            v =>
            {
                var text = (v ?? string.Empty).Trim();
                if (text.Length == 0 || text.StartsWith("by", StringComparison.OrdinalIgnoreCase)) (DesignTemperature, Unheated) = (null, false);
                else if (text.StartsWith("un", StringComparison.OrdinalIgnoreCase) || text.StartsWith("no", StringComparison.OrdinalIgnoreCase)) (DesignTemperature, Unheated) = (null, true);
                else if (double.TryParse(text.TrimEnd('C', 'F', '°', ' ', 'c', 'f'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var degrees)
                         && (us ? (degrees - 32) * 5 / 9 : degrees) is var celsius && celsius is > -20 and < 40)
                    (DesignTemperature, Unheated) = (Math.Round(celsius, 2), false);
            });
        var heat = new Lazy<Mep.RoomHeatLoss?>(() => boundary.IsEnclosed ? Mep.HeatLoss.OfRoom(document, this) : null);
        yield return ParameterValue.ReadOnly(RoomParameters.HeatLoss, () => heat.Value switch
        {
            null => "Not worked out" + (Mep.Climate.DesignOutside(document) is null ? " - no winter design temperature set" : string.Empty),
            { Heated: false } => "Not heated",
            var loss => Units.Imperial
                ? $"{Units.Watts(loss.Total, "#,0")} - {loss.Fabric * Units.BtuPerHourPerWatt:#,0} through its surfaces, {loss.Ventilation * Units.BtuPerHourPerWatt:#,0} with the air"
                : $"{loss.Total:#,0} W - {loss.Fabric:#,0} through its surfaces, {loss.Ventilation:#,0} with the air"
        });
        yield return ParameterValue.ReadOnly(RoomParameters.HeatOutput, () => heat.Value is { Heated: true } loss ? Mep.Heating.Verdict(document, this, loss) : string.Empty);

        // In the US its cooling too: what it gains at the summer design conditions.
        if (document.ProjectInformation.ClearanceStandard.IsUs())
            yield return ParameterValue.ReadOnly(RoomParameters.CoolingLoad, () => Mep.CoolingLoads.OfRoom(document, this) is { } cooling
                ? $"{Units.Watts(cooling.Sensible, "#,0")} sensible - {cooling.Envelope * Units.BtuPerHourPerWatt:#,0} through its surfaces, {cooling.Air * Units.BtuPerHourPerWatt:#,0} with the air, {cooling.Internal * Units.BtuPerHourPerWatt:#,0} from people and appliances"
                : document.ProjectInformation.SummerDesignTemperature is null ? "No summer design temperature set" : "Not cooled");

        // Finishes - what a finishes schedule reports
        yield return ParameterValue.Bind(RoomParameters.FloorFinish, () => FloorFinish, v => FloorFinish = v);
        yield return ParameterValue.Bind(RoomParameters.WallFinish, () => WallFinish, v => WallFinish = v);
        yield return ParameterValue.Bind(RoomParameters.CeilingFinish, () => CeilingFinish, v => CeilingFinish = v);
        yield return ParameterValue.Bind(RoomParameters.BaseFinish, () => BaseFinish, v => BaseFinish = v);

        yield return ParameterValue.Bind(RoomParameters.Classification, () => ClassificationCode, v => ClassificationCode = v?.Trim() ?? string.Empty);
        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }

    public override string ToString() =>
        string.IsNullOrWhiteSpace(Number) ? Name : $"{Number} {Name}";
}

public static class RoomParameters
{
    public static readonly ParameterDefinition Classification =
        new("Classification", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition Name =
        new("Name", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition Number =
        new("Number", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition Department =
        new("Department", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    /// <summary>The dwelling a room is in - "Flat 3" - and that dwelling's floor area, its rooms' together.</summary>
    public static readonly ParameterDefinition Dwelling =
        new("Dwelling", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition DwellingArea =
        new("Dwelling Area", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    /// <summary>The dwelling a room is in against the Nationally Described Space Standard: its bedrooms, bedspaces, storeys and rooms' area against Table 1.</summary>
    public static readonly ParameterDefinition DwellingSize =
        new("Dwelling Size (NDSS)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    /// <summary>Its means of escape, as Approved Document B Volume 1 has them: an inner room, a flat's walk from its entrance door, the common parts' to a stair - or in a building other than a dwelling Volume 2's: its occupants, exits and travel distances (round 109).</summary>
    public static readonly ParameterDefinition Escape =
        new("Means of Escape (AD B)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition Occupancy =
        new("Occupancy", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition OccupantCount =
        new("Occupant Count", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.IdentityData);

    public static readonly ParameterDefinition Level =
        new("Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);

    public static readonly ParameterDefinition BaseOffset =
        new("Base Offset", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);

    public static readonly ParameterDefinition UpperLimit =
        new("Upper Limit", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);

    public static readonly ParameterDefinition Enclosed =
        new("Enclosed", ParameterDataType.YesNo, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Area =
        new("Area", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Perimeter =
        new("Perimeter", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Volume =
        new("Volume", ParameterDataType.Volume, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Height =
        new("Unbounded Height", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition LowestHeadroom =
        new("Headroom (lowest)", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition HighestHeadroom =
        new("Headroom (highest)", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition CountedArea =
        new("Area over 1.5 m Headroom", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition FullHeightArea =
        new("Area over 2.3 m Headroom", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition SpaceStandard =
        new("Space Standard (75% at 2.3 m)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    // The same in the US, at the IRC's ceiling heights (R305.1).
    public static readonly ParameterDefinition UsCountedArea =
        new("Area over 5 ft Headroom", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition UsFullHeightArea =
        new("Area over 7 ft Headroom", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition UsWetFullHeightArea =
        new("Area over 6 ft 8 in Headroom", ParameterDataType.Area, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition UsCeilingHeight =
        new("Ceiling Height (IRC R305.1)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition BedroomSize =
        new("Bedroom Size", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Kitchen =
        new("Kitchen", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Sanitary =
        new("WC or Bathroom", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Lodging =
        new("Bedroom (Approved Document M Volume 2)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Facilities =
        new("Facilities (Approved Document M Volume 2)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Circulation =
        new("Corridor or Lobby (Approved Document M Volume 2)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Residence =
        new("Room for Residential Purposes (Approved Document E)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Toilet =
        new("Toilet (Approved Document T)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Services =
        new("Services", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Alarms =
        new("Alarms", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition BackgroundNoise =
        new("Background Noise", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Windows =
        new("Windows", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition Linings =
        new("Linings", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Dimensions);

    /// <summary>The room's view out, seated in its middle, as BS EN 17037 grades it.</summary>
    public static readonly ParameterDefinition ViewOut =
        new("View Out (BS EN 17037)", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition CoolingLoad =
        new("Cooling Load", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition DesignTemperature =
        new("Design Temperature", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition HeatLoss =
        new("Heat Loss", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition HeatOutput =
        new("Heated By", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Analytical);

    public static readonly ParameterDefinition BoundingWalls =
        new("Bounding Walls", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.Dimensions);

    public static readonly ParameterDefinition FloorFinish =
        new("Floor Finish", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.MaterialsAndFinishes);

    public static readonly ParameterDefinition WallFinish =
        new("Wall Finish", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.MaterialsAndFinishes);

    public static readonly ParameterDefinition CeilingFinish =
        new("Ceiling Finish", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.MaterialsAndFinishes);

    public static readonly ParameterDefinition BaseFinish =
        new("Base Finish", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.MaterialsAndFinishes);
}
