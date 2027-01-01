using System.Collections.ObjectModel;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Schedules;

namespace BIMDesigner.Core.Documents;

/// <summary>The unit of a map grid's axes.</summary>
public enum MapUnit
{
    Metre,
    Foot,
    UsSurveyFoot
}

/// <summary>Project-wide information (specification section 7).</summary>
public sealed class ProjectInformation
{
    public string Name { get; set; } = "Untitled Project";
    public string Number { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string BuildingType { get; set; } = string.Empty;

    /// <summary>Whose rules the clear space round fittings is checked against: Approved Document M, or the ADA.</summary>
    public ClearanceStandard ClearanceStandard { get; set; } = ClearanceStandard.ApprovedDocumentM;

    /// <summary>What it is shown and typed in: metric, or feet and inches - a US project's.</summary>
    public UnitSystem Units { get; set; } = UnitSystem.Metric;

    /// <summary>
    /// Whether the building has a sprinkler system throughout - BS 9251 in England, IRC P2904 in
    /// the US. It lets a side near the boundary have more windows (Approved Document B 11.21), and
    /// a US house be built nearer its lot line (IRC Table R302.1(2)).
    /// </summary>
    public bool Sprinklered { get; set; }

    /// <summary>
    /// Whether a US building other than a home is designed with automatic fire detection throughout - NFPA 72's total coverage (17.5.3.1), a detector
    /// in every room - by its owner's choice or its authority's, more than the IBC asks (round 250).
    /// </summary>
    public bool DetectionThroughout { get; set; }

    /// <summary>
    /// A material change of use into homes in England (regulation 5(a), (b) or (g)), or none for a new building - what regulation 6 then asks
    /// of it (round 145); and what the building was used for before.
    /// </summary>
    public MaterialChange MaterialChange { get; set; }

    public string PreviousUse { get; set; } = string.Empty;

    /// <summary>
    /// Whether a building other than a dwelling is designed for phased evacuation (Approved Document B Volume 2 3.19 to 3.22): the fire floor
    /// first, then two floors at a time - its stairs sized by Table 3.3, approached through protected lobbies, every floor a compartment floor,
    /// an L3 alarm at least. Off, simultaneous evacuation: every storey at once, by Table 3.2.
    /// </summary>
    public bool PhasedEvacuation { get; set; }

    /// <summary>
    /// Whether a wheelchair user dwelling is wheelchair accessible - M4(3)(2)(b), fitted out for a wheelchair user from the start, where the
    /// local planning authority allocates or nominates who lives there - rather than wheelchair adaptable, M4(3)(2)(a), easily made so
    /// (Approved Document M 0.5, 3.33, 3.34, 3.42, 3.43; round 168). Read only under M4(3).
    /// </summary>
    public bool WheelchairAccessible { get; set; }

    /// <summary>
    /// How many people work in a building other than a home at any one time - a restaurant's, a shop's or a gym's staff, its customers not
    /// counted - for the toilets and washbasins the Workplace Regulations ask (L24 Table 1); 0 to count one for each desk (round 170).
    /// </summary>
    public int PeopleAtWork { get; set; }

    /// <summary>How many pupils a school takes, for the toilets and washbasins the Department for Education's advice reckons adequate; 0 to take 30 a classroom (round 194).</summary>
    public int Pupils { get; set; }

    /// <summary>
    /// Whether members are checked for imposed loads reduced by the area each carries and the floors over it: BS EN 1991-1-1 6.3.1.2(10) and (11) with the UK National Annex, or ASCE 7-16 4.7.
    /// Reducing them is allowed, not asked; off, they are taken whole.
    /// </summary>
    public bool ReduceImposedLoads { get; set; }

    /// <summary>
    /// Whether planning permission makes Approved Document G's optional requirement a condition: the
    /// dwelling's water use 110 litres a person a day at most rather than 125 (regulation 36(2)(b)).
    /// </summary>
    public bool WaterOptionalRequirement { get; set; }

    /// <summary>What the ground under the building is - Approved Document A's type of ground and the IRC's class of soil in one - what its footings are sized for.</summary>
    public GroundType Ground { get; set; } = GroundType.FirmClay;

    /// <summary>How much a clay ground shrinks as it dries: what takes Approved Document A's footings down from 0.45 m to 0.75, 0.9 or 1.0 m.</summary>
    public ClayShrinkage ClayShrinkage { get; set; }

    /// <summary>The frost line for a US house, mm below the ground - its jurisdiction's, from Table R301.2; none set at 0.</summary>
    public double FrostDepth { get; set; }

    /// <summary>How deep the topsoil is that is stripped where the building, its foundations and its pads go, and where the ground is regraded, mm, from the site survey; none at 0 (round 252).</summary>
    public double TopsoilDepth { get; set; }

    /// <summary>How far below the ground as it was the groundwater was found, mm, from the site investigation: what is dug below it is wet. None found at 0 (round 252).</summary>
    public double GroundwaterDepth { get; set; }

    /// <summary>How far below the ground as it was rock was found, mm, from the site investigation: what is dug below it is broken up. None found at 0 (round 260).</summary>
    public double RockDepth { get; set; }

    /// <summary>The ground snow load for a US house, psf - its jurisdiction's, from Table R301.2: what its roof and footings are sized for.</summary>
    public double GroundSnowLoad { get; set; } = 20;

    /// <summary>The site's mapped MCER spectral acceleration at short periods, g, from the ASCE hazard tool or the maps: Ss. None for a project with no seismic design.</summary>
    public double SeismicSs { get; set; }

    /// <summary>The same at a period of 1 s, g: S1.</summary>
    public double SeismicS1 { get; set; }

    /// <summary>The site's class by what it stands on, ASCE 7-16 Chapter 20: D where nothing is known of it.</summary>
    public Architecture.SiteClass SiteClass { get; set; } = Architecture.SiteClass.D;

    /// <summary>The building's risk category, ASCE 7-16 Table 1.5-1, I to IV: II for most.</summary>
    public int RiskCategory { get; set; } = 2;

    /// <summary>The class of execution control of its masonry, 1 or 2, the UK National Annex to BS EN 1996-1-1 Table NA.1: 1 where a site has the supervision and testing that class asks, 2 otherwise - the worse, unless set.</summary>
    public int MasonryExecutionClass { get; set; } = 2;

    /// <summary>A US building's type of construction, IBC Chapter 6, from which Table 601 rates its frame, bearing walls and floors in fire; none set for a house under the IRC.</summary>
    public Architecture.ConstructionType ConstructionType { get; set; } = Architecture.ConstructionType.NotSet;

    /// <summary>What stands on the ground behind a retaining wall, kN/m²: a garden, a drive, a road. 5 to start.</summary>
    public double RetainedSurcharge { get; set; } = 5;

    /// <summary>The angle of friction of what a retaining wall holds back, degrees, from a site investigation. None for what is typical of the ground.</summary>
    public double RetainedFriction { get; set; }

    /// <summary>How steeply the ground behind a retaining wall rises away from it, degrees; level to start.</summary>
    public double RetainedSlope { get; set; }

    /// <summary>How high water may stand behind a retaining wall, mm above the underside of its base, where nothing drains it: none to start, the wall drained.</summary>
    public double RetainedWater { get; set; }

    /// <summary>Whether a US project's earthquake is to be worked by the modal response spectrum analysis of ASCE 7-16 12.9.1 even where Table 12.6-1 permits the equivalent lateral force procedure.</summary>
    public bool SeismicModal { get; set; }

    /// <summary>
    /// The snow zone a UK site is in on the National Annex's map (NA to BS EN 1991-1-3 Figure NA.1),
    /// 1 to 5: what its ground snow load is worked from with its altitude (Equation NA.1).
    /// </summary>
    public double SnowZone { get; set; } = 1;

    /// <summary>
    /// The water's static pressure where it comes in, psi - a US house's, from its water supplier:
    /// what IRC Table P2903.7 sizes its pipes by. 40 to start, the least P2903.3 lets a supply have.
    /// </summary>
    public double WaterPressure { get; set; } = 40;

    /// <summary>
    /// The wind pressure on the cladding, kPa, where it is given rather than worked out from the
    /// site: what a curtain wall's mullions are checked to with no basic wind speed set.
    /// </summary>
    public double WindPressure { get; set; } = 1.0;

    /// <summary>
    /// The site's basic wind speed: in England the map's, m/s (BS EN 1991-1-4 UK National Annex
    /// Figure NA.1); in the US the design wind speed, mph (ASCE 7 Figure 26.5-1 for its risk
    /// category). None set at 0, and the wind pressure is as given.
    /// </summary>
    public double BasicWindSpeed { get; set; }

    /// <summary>How high the site is above sea level, m.</summary>
    public double SiteAltitude { get; set; }

    /// <summary>What lies upwind of the site.</summary>
    public WindTerrain Terrain { get; set; } = WindTerrain.OpenCountry;

    /// <summary>For a UK building's heat loss, the place whose design temperature it is worked to - the nearest of CIBSE Guide A's.</summary>
    public Mep.HeatingLocation HeatingLocation { get; set; } = Mep.HeatingLocation.London;

    /// <summary>For a US house's heat loss, the winter design temperature, °F - its jurisdiction's, from IRC Table R301.2; none set where null.</summary>
    public double? WinterDesignTemperature { get; set; }

    /// <summary>
    /// For a US house's cooling load: the summer design dry bulb and its mean coincident wet bulb,
    /// °F - the 1% values of the nearest climate station's design data - none set where null.
    /// </summary>
    public double? SummerDesignTemperature { get; set; }

    public double? SummerWetBulb { get; set; }

    /// <summary>The summer's mean daily range, °F: how far the day's temperature swings from its peak.</summary>
    public double DailyRange { get; set; } = 20;

    /// <summary>The site's latitude, degrees north - how high the summer sun stands on its windows.</summary>
    public double Latitude { get; set; } = 40;

    /// <summary>How far true north is turned from up the plan, degrees clockwise: 0 where up the plan is north.</summary>
    public double TrueNorth { get; set; }

    /// <summary>
    /// The line the planning drawings' mapping is credited with, under the location plan: an Ordnance
    /// Survey map's copyright notice and licence number, as its reseller gives it.
    /// </summary>
    public string PlanningMapNote { get; set; } = string.Empty;

    /// <summary>
    /// The engineer's own notes for the structural calculations: the design basis taken, what was assumed, what is to be
    /// confirmed on site - each paragraph a blank line apart - put in them after their status.
    /// </summary>
    public string EngineerNotes { get; set; } = string.Empty;

    /// <summary>Who checked the structural calculations, and who approved them, as their status table names them.</summary>
    public string CheckedBy { get; set; } = string.Empty;

    public string ApprovedBy { get; set; } = string.Empty;

    /// <summary>Where a US house's heating and cooling ducts run, their insulation (R, h·ft²·°F/Btu) and whether sealed to 5% of the fan's flow - none outside what is conditioned to start.</summary>
    public Mep.DuctRun DuctRun { get; set; } = Mep.DuctRun.ConditionedSpace;

    public double DuctInsulation { get; set; } = 8;

    public bool DuctsSealed { get; set; } = true;

    /// <summary>
    /// How airtight the building is, m³/h of air through each m² of its envelope at 50 Pa - its
    /// design figure, or as tested; at most 8 for a new dwelling (Approved Document L Table 4.1).
    /// </summary>
    public double AirPermeability { get; set; } = Mep.HeatLoss.LimitingAirPermeability;

    /// <summary>What its energy rating takes that the model does not say.</summary>
    public Energy.EnergySettings Energy { get; } = new();

    /// <summary>How its renderings are made: the place, date and time the sun is worked out for, the sky, size and quality.</summary>
    public Rendering.RenderSettings Render { get; } = new();

    /// <summary>How its daylight is worked out: the day its sunlight is counted on, the light outside, how finely.</summary>
    public Energy.DaylightSettings Daylight { get; } = new();

    /// <summary>
    /// Where the model's origin is in the coordinates other programs set the building out in - a national
    /// grid's - mm east and north of theirs: set when an IFC set out kilometres from its origin is
    /// brought to it, and given back in the IFC and BCF it writes, so they line up with the original.
    /// </summary>
    public Geometry.Vector2D SurveyOffset { get; set; }

    /// <summary>
    /// The map grid the project is set out on - a projected coordinate reference system, by its EPSG code: "EPSG:27700",
    /// British National Grid, in England - written to the IFC as its IfcProjectedCRS; none named, the IFC is not tied to a map.
    /// </summary>
    public string MapCrs { get; set; } = string.Empty;

    /// <summary>
    /// Where the model's origin is on that grid, metres east and north - its survey point; none set, the survey offset's
    /// (see <see cref="Georeference.Origin"/>).
    /// </summary>
    public double? MapEasting { get; set; }

    public double? MapNorthing { get; set; }

    /// <summary>How far the grid's north is turned from up the plan, degrees clockwise; none set, true north's.</summary>
    public double? GridNorth { get; set; }

    /// <summary>
    /// Whether levels and spot elevations are labelled above the datum - the site's altitude added, "+15.500 AOD" - not from the
    /// project's 0 (round 176).
    /// </summary>
    public bool LevelsAboveDatum { get; set; }

    /// <summary>The unit the map grid's eastings and northings are in: the metre, or - a US State Plane grid's - the foot or the US survey foot (round 180).</summary>
    public MapUnit MapUnit { get; set; }

    /// <summary>The year the building was built, or is to be; none set where null (round 180).</summary>
    public int? YearOfConstruction { get; set; }

    /// <summary>Whether the building is listed - a listed building in England, a landmark in the US (round 180).</summary>
    public bool Listed { get; set; }
}

/// <summary>
/// One project: its elements, the types they are built from, the levels they sit on and the
/// materials those types are made of.
///
/// This is the single source the plan view, and later the section, elevation, 3D view,
/// schedules and IFC export all read. Nothing owns a private copy of the model.
/// </summary>
public sealed class BimDocument
{
    private readonly Dictionary<Guid, ElementType> _types = new();
    private readonly Dictionary<Guid, Material> _materials = new();
    private readonly ObservableCollection<Level> _levels = new();

    /// <summary>Every element by its id, kept in step with <see cref="Elements"/>: a level asks where its floor is far too often to search.</summary>
    private readonly Dictionary<Guid, Element> _byId = new();

    /// <summary>Every element of each kind, kept until the elements change: asked for on every wall drawn, and looked for among them all once.</summary>
    private readonly Dictionary<Type, Array> _ofKind = new();

    public BimDocument()
    {
        Elements.CollectionChanged += (_, change) =>
        {
            _ofKind.Clear();
            if (change.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
            {
                _byId.Clear();
                foreach (var element in Elements) _byId[element.Id] = element;
                return;
            }

            foreach (Element gone in change.OldItems ?? Array.Empty<Element>()) _byId.Remove(gone.Id);
            foreach (Element added in change.NewItems ?? Array.Empty<Element>())
            {
                _byId[added.Id] = added;

                // Drawn while a design option is being worked on, it is part of that option - the
                // first time it comes in, not when an undo brings back what was there already.
                if (_seen.Add(added.Id) && EditingDesignOption is { } option && added.DesignOptionId is null && !Views.Phasing.IsAnnotation(added.Category))
                    added.DesignOptionId = option;
            }
        };

        // A level standing on a floor is told where that floor's top is.
        _levels.CollectionChanged += (_, change) =>
        {
            foreach (Level added in change.NewItems ?? Array.Empty<Level>()) added.FloorTop = FloorTop;
        };
    }

    /// <summary>The top of a floor or flat roof a level stands on, or null where it is gone.</summary>
    private double? FloorTop(Guid id) => _byId.GetValueOrDefault(id) is Slab slab ? slab.GetTopElevation(this) : null;

    /// <summary>An element by its id, or null.</summary>
    public Element? FindElement(Guid id) => _byId.GetValueOrDefault(id);

    /// <summary>An element of a kind by its id, or null where there is none, or it is something else.</summary>
    public T? Find<T>(Guid id) where T : class => _byId.GetValueOrDefault(id) as T;

    /// <summary>An element of a kind by its id, or null where there is no id, no element, or it is something else.</summary>
    public T? Find<T>(Guid? id) where T : class => id is { } value ? Find<T>(value) : null;

    public ProjectInformation ProjectInformation { get; } = new();

    /// <summary>Whether, and how, the project is shared through a central model: its worksets, and the one new elements go on.</summary>
    public Worksharing Worksharing { get; } = new();

    /// <summary>
    /// What the file it was opened from held that could not be brought back - so many of a kind,
    /// and why - said once as it opens. Not saved: it is about that file, not the project.
    /// </summary>
    public List<string> OpenNotes { get; } = new();

    /// <summary>
    /// What its file held that this build does not know of - written by a newer one. Saved here, a
    /// file leaves them out; said before it is.
    /// </summary>
    public List<string> NewerFields { get; } = new();

    /// <summary>What each view leaves out. Views not listed show everything.</summary>
    public Views.ViewSettings ViewSettings { get; } = new();

    /// <summary>The {3D} view every project has: where the 3D window opens, with its camera, style and section box.</summary>
    public Views.View3D Default3D { get; } = new() { Name = "{3D}" };

    /// <summary>Everything placed in the project. Observable so views refresh themselves.</summary>
    public ObservableCollection<Element> Elements { get; } = new();

    /// <summary>The project's schedules: those it starts with, changed or not, and those made in it.</summary>
    public List<ScheduleDefinition> Schedules { get; } = new();

    /// <summary>A schedule by its id, or null.</summary>
    public ScheduleDefinition? FindSchedule(Guid id) => Schedules.FirstOrDefault(schedule => schedule.Id == id);

    /// <summary>Every element that has ever been in the project, by its id: what tells a new one from one an undo brings back.</summary>
    private readonly HashSet<Guid> _seen = new();

    /// <summary>The design option new elements go into while it is being worked on; null for the main model.</summary>
    public Guid? EditingDesignOption { get; set; }

    /// <summary>The project's view filters: what each view can hide, colour or fade by its parameters.</summary>
    public List<Views.ParameterFilter> ParameterFilters { get; } = new();

    /// <summary>The project's sets of design options.</summary>
    public List<Views.DesignOptionSet> DesignOptionSets { get; } = new();

    /// <summary>The project's own parameters, and the shared ones it has taken in.</summary>
    public List<Parameters.ProjectParameter> ProjectParameters { get; } = new();

    /// <summary>The classification its types and rooms are coded to.</summary>
    public Parameters.ClassificationTable Classification { get; } = new();

    /// <summary>The revisions of the drawings, in the order they were made: what numbers them.</summary>
    public List<Annotation.Revision> Revisions { get; } = new();

    /// <summary>A revision by its id, or null.</summary>
    public Annotation.Revision? FindRevision(Guid id) => Revisions.FirstOrDefault(revision => revision.Id == id);

    /// <summary>The project's keynotes: the keys keynote tags carry, and what they say.</summary>
    public Annotation.KeynoteTable Keynotes { get; } = new();

    /// <summary>The fill patterns of the project's own - made in it or read from a .pat file - that filled regions can be filled with.</summary>
    public List<Annotation.CustomFillPattern> FillPatterns { get; } = new();

    /// <summary>The line styles of the project's own - a weight, a colour and dashes - that detail lines and region edges can be drawn in.</summary>
    public List<Annotation.CustomLineStyle> LineStyles { get; } = new();

    /// <summary>The clash tests run on the model, each with what it found and how each clash stands.</summary>
    public List<Coordination.ClashTest> ClashTests { get; } = new();

    /// <summary>The issues raised about the model - BCF topics - its own and those brought in from other programs.</summary>
    public List<Coordination.Issue> Issues { get; } = new();

    /// <summary>The construction programme the model is built to (4D).</summary>
    public Coordination.ConstructionSchedule Construction { get; } = new();

    /// <summary>The additions the cost plan carries on its building works (5D).</summary>
    public Coordination.CostSettings CostSettings { get; } = new();

    /// <summary>The handover: the day the home was handed over, whether it is let or a building of flats, and the maintenance done since.</summary>
    public Handover.HandoverSettings Handover { get; } = new();

    public ObservableCollection<Level> Levels => _levels;

    public IReadOnlyCollection<Material> Materials => _materials.Values;

    public IReadOnlyCollection<ElementType> ElementTypes => _types.Values;

    public IEnumerable<Wall> Walls => All<Wall>();

    public IEnumerable<Opening> Openings => All<Opening>();

    /// <summary>
    /// Every element of a kind, in the order they were placed - as they are whenever it is looked
    /// through, like the elements themselves, so one kept and looked through again after a change sees it.
    /// </summary>
    public IEnumerable<T> All<T>() where T : class
    {
        foreach (var element in Kept<T>()) yield return element;
    }

    /// <summary>Every element of a kind as they are now: the list is not changed by changes after it, which make a new one.</summary>
    public IReadOnlyList<T> Kept<T>() where T : class
    {
        if (_ofKind.TryGetValue(typeof(T), out var kept)) return (T[])kept;

        var now = Elements.OfType<T>().ToArray();
        _ofKind[typeof(T)] = now;
        return now;
    }

    // ---- lookups ---------------------------------------------------------------

    public Level? FindLevel(Guid id) => _levels.FirstOrDefault(level => level.Id == id);

    public Material? FindMaterial(Guid id) => _materials.GetValueOrDefault(id);

    public T? FindType<T>(Guid id) where T : ElementType => _types.GetValueOrDefault(id) as T;

    public IEnumerable<T> TypesOf<T>() where T : ElementType => _types.Values.OfType<T>();

    /// <summary>The wall type an element uses, or the first available type as a fallback.</summary>
    public WallType? GetWallType(Wall wall)
    {
        // A curtain wall joins, bounds rooms and is drawn round as the thin wall its mullions make.
        if (FindType<CurtainWallType>(wall.TypeId) is { } curtain) return curtain.Body;

        // A stacked wall is drawn in plan as the tier the plan cuts through.
        if (FindType<StackedWallType>(wall.TypeId) is { } stacked)
            return stacked.TierAt(this, wall.GetHeight(this), StackedWallType.PlanCutHeight)
                   ?? TypesOf<WallType>().FirstOrDefault();

        return FindType<WallType>(wall.TypeId) ?? TypesOf<WallType>().FirstOrDefault();
    }

    /// <summary>
    /// The wall type a type id is drawn as in plan: itself, or for a stacked type the tier a
    /// wall of the given height is cut through. What the wall tool previews with.
    /// </summary>
    public WallType? PlanWallType(Guid typeId, double height = 3000) =>
        FindType<StackedWallType>(typeId) is { } stacked
            ? stacked.TierAt(this, height, StackedWallType.PlanCutHeight)
            : FindType<CurtainWallType>(typeId)?.Body ?? FindType<WallType>(typeId);

    /// <summary>Whether a wall is a curtain wall.</summary>
    public bool IsCurtainWall(Wall wall) => FindType<CurtainWallType>(wall.TypeId) is not null;

    /// <summary>
    /// Every construction a wall is built of, with the elevations it runs between: one for an
    /// ordinary wall, one per tier for a stacked wall. What the 3D model, sections and
    /// quantities build from.
    /// </summary>
    public IReadOnlyList<(WallType Type, double Bottom, double Top)> GetWallTiers(Wall wall)
    {
        var bottom = wall.GetBaseElevation(this);
        var height = wall.GetHeight(this);

        if (FindType<StackedWallType>(wall.TypeId) is { } stacked)
            return stacked.Layout(this, height).Select(tier => (tier.Type, bottom + tier.Bottom, bottom + tier.Top)).ToList();

        return GetWallType(wall) is { } type
            ? new[] { (type, bottom, bottom + height) }
            : Array.Empty<(WallType, double, double)>();
    }

    // ---- content ---------------------------------------------------------------

    public void AddLevel(Level level) => _levels.Add(level);

    /// <summary>
    /// Adds a level, keeping the collection ordered by elevation.
    ///
    /// The order is what every level picker and the project browser show, and a storey list
    /// that is not in height order is one nobody can read.
    /// </summary>
    public void InsertLevel(Level level)
    {
        var index = 0;
        while (index < _levels.Count && _levels[index].Elevation <= level.Elevation) index++;

        _levels.Insert(index, level);
    }

    public void InsertLevel(int index, Level level) =>
        _levels.Insert(Math.Clamp(index, 0, _levels.Count), level);

    public bool RemoveLevel(Level level) => _levels.Remove(level);

    public int IndexOfLevel(Level level) => _levels.IndexOf(level);

    public void AddMaterial(Material material) => _materials[material.Id] = material;

    public bool RemoveMaterial(Material material) => _materials.Remove(material.Id);

    public void AddType(ElementType type) => _types[type.Id] = type;

    public bool RemoveType(ElementType type) => _types.Remove(type.Id);

    /// <summary>The project's types made these, in this order: how an undo puts back what was taken out, each where it was in the lists.</summary>
    public void ReplaceTypes(IEnumerable<ElementType> types)
    {
        var ordered = types.ToList();
        _types.Clear();
        foreach (var type in ordered) _types[type.Id] = type;
    }

    /// <summary>The project's materials made these, in this order.</summary>
    public void ReplaceMaterials(IEnumerable<Material> materials)
    {
        var ordered = materials.ToList();
        _materials.Clear();
        foreach (var material in ordered) _materials[material.Id] = material;
    }

    /// <summary>
    /// The library's types and materials purged from the project, by kind and name: those the
    /// library does not bring back as the project opens, as it does what a project has never had.
    /// </summary>
    public HashSet<string> PurgedLibrary { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The elements built from a type - what editing it changes, and what stops it being deleted.</summary>
    public IEnumerable<Element> ElementsOfType(ElementType type) => Elements.Where(element => element.TypeId == type.Id);

    public void Add(Element element) => Elements.Add(element);

    public bool Remove(Element element) => Elements.Remove(element);

    /// <summary>
    /// Adds template types for any category the project has none of, along with whatever
    /// materials those types need.
    ///
    /// A project saved before a category existed would otherwise have no way to use it: the
    /// tool is enabled, the type list is empty, and nothing can be placed. Categories that
    /// already have types are left alone - this fills gaps, it does not impose a template on
    /// a project that has made its own choices.
    /// </summary>
    /// <summary>Library families saved under an older name: the old name, the new, and the size it had then.</summary>
    private static readonly (string Old, string Renamed, double Width, double Depth)[] RenamedFamilies =
    {
        ("Bed - Double", "Bed - King 1500 x 2000", 1500, 2000),
        ("Bed - Single", "Bed - Single 900 x 1900", 900, 1900)
    };

    public void EnsureDefaultTypes()
    {
        var template = CreateDefault();
        var present = _types.Values.Select(type => type.Category).ToHashSet();

        // Curtain walls share their category with walls, so a project from before they existed
        // has walls but no curtain wall types to draw one with.
        var hasCurtain = _types.Values.OfType<CurtainWallType>().Any();

        // Doors and windows are the library a project draws from, and that library grows: a
        // project made before sliding windows or curtain wall doors existed should still be
        // able to place one. They come in by name, so a project keeps its own types and gains
        // only what it has never had.
        var known = _types.Values.OfType<OpeningType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Families the library has renamed since: the old "Bed - Double" was a king's 1500 x 2000.
        // One left at the size it was saved at takes its new name, so it is not added again beside itself.
        foreach (var (old, renamed, width, depth) in RenamedFamilies)
            if (_types.Values.OfType<ComponentType>().FirstOrDefault(type => string.Equals(type.Name, old, StringComparison.OrdinalIgnoreCase)) is { } family &&
                Math.Abs(family.Width - width) < 0.5 && Math.Abs(family.Depth - depth) < 0.5 &&
                !_types.Values.OfType<ComponentType>().Any(type => string.Equals(type.Name, renamed, StringComparison.OrdinalIgnoreCase)))
                family.Name = renamed;

        // Component families are a library in the same way, and one that grows: a project made
        // before a family existed should still be able to place it, while keeping its own.
        var families =_types.Values.OfType<ComponentType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var columnTypes = _types.Values.OfType<ColumnType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Fascias, gutters and soffits are a library too, added to as it grows - and so are
        // roofs: a project made when the only roof was a flat one gains a pitched build-up.
        var roofEdgeTypes = _types.Values.Where(type => type is FasciaType or GutterType or SoffitType or EaveType)
            .Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roofTypes = _types.Values.OfType<RoofType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wallTypeNames = _types.Values.OfType<WallType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roofWindowTypes = _types.Values.OfType<RoofWindowType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var footingTypes = _types.Values.OfType<FootingType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mullionTypes = _types.Values.OfType<MullionType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var curtainTypes = _types.Values.OfType<CurtainWallType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var chimneyTypes = _types.Values.OfType<ChimneyType>().Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var type in template.ElementTypes.Where(type => !PurgedLibrary.Contains(Purging.KeyOf(type)) && type switch
                 {
                     // A curtain wall type framed in mullion types comes by name, as they do.
                     CurtainWallType curtain => !hasCurtain || curtain.InteriorVertical is not null && !curtainTypes.Contains(curtain.Name),
                     MullionType => !mullionTypes.Contains(type.Name),
                     OpeningType opening => !known.Contains(opening.Name),
                     ComponentType component => !families.Contains(component.Name),
                     ColumnType column => !columnTypes.Contains(column.Name),
                     FasciaType or GutterType or SoffitType or EaveType => !roofEdgeTypes.Contains(type.Name),
                     RoofType => !roofTypes.Contains(type.Name),
                     CeilingType { Name: "Ceiling - Plasterboard under 270mm Mineral Wool" or "Ceiling - Soffit Board, uPVC 10mm" or "Ceiling - Acoustic Mineral Fibre Tile 15mm" or "Ceiling - Acoustic Tile Class A 20mm" or "Ceiling - Two Layers Plasterboard under 200mm Mineral Wool" } => !_types.Values.Any(own => string.Equals(own.Name, type.Name, StringComparison.OrdinalIgnoreCase)),
                     WallType { Log: not null } or WallType { Name: "Stud Wall - Acoustic 125mm" or "Timber Frame - Brick Clad 315mm" or "Timber Frame - Siding 183mm" or "Party Wall - Cavity Blockwork 300mm" or "Party Wall - Dense Cavity Blockwork 300mm" or "Separating Wall - Dense Blockwork 215mm"
                         or "Townhouse Area Separation Wall - 2 hr Gypsum Liner Panels" or "Unit Separation Wall - 2x4 Studs, 5/8 in Type X Each Side, 1 hr"
                         or "Wood Frame 2x6 - Board and Batten" or "Wood Frame 2x6 - Cedar Shingles" or "Wood Frame 2x6 - Stucco"
                         or "Half-Timbered - Render on Block 330mm" or "Demising Wall - Staggered Studs, 5/8 in Type X Each Side, 1 hr, STC 51"
                         or "Stone Wall - Rubble 500mm" or "Stone Wall - Rubble 500mm, Insulated Lining" or "Block Wall - Dense 100mm"
                         or "Cavity Wall - Brick on Medium Dense Block 315mm" or "Stud Wall - Two Layers Each Side 130mm, Rw 56" } => !wallTypeNames.Contains(type.Name),
                     StairType { Name: "Stair - Wood, 7 3/4 in Rise, 10 in Tread" or "Stair - Concrete Pan, 7 in Rise, 11 in Tread" } => !_types.Values.Any(own => string.Equals(own.Name, type.Name, StringComparison.OrdinalIgnoreCase)),
                     FloorType { Name: "Floor - Separating Slab, Floating 278mm" or "Floor - 2x10 Joists, 5/8 in Type X Ceiling, 1 hr" } => !_types.Values.Any(own => string.Equals(own.Name, type.Name, StringComparison.OrdinalIgnoreCase)),
                     RoofWindowType => !roofWindowTypes.Contains(type.Name),
                     FootingType => !footingTypes.Contains(type.Name),
                     ChimneyType => !chimneyTypes.Contains(type.Name),
                     // The US's copper tube sizes came later: a project from before gains their pipe types by name.
                     Mep.PipeType { Material: Mep.PipeMaterial.CopperTypeL or Mep.PipeMaterial.PexCts or Mep.PipeMaterial.PvcDwv or Mep.PipeMaterial.SteelSchedule40 } => !_types.Values.OfType<Mep.PipeType>().Any(own => string.Equals(own.Name, type.Name, StringComparison.OrdinalIgnoreCase)),
                     // And the US's ducts in inches.
                     Mep.DuctType { Inches: true } => !_types.Values.OfType<Mep.DuctType>().Any(own => string.Equals(own.Name, type.Name, StringComparison.OrdinalIgnoreCase)),
                     // Feet and inches came later: a project from before gains the style by name.
                     Annotation.DimensionType { Units: Annotation.DimensionUnits.FeetAndInches } => !_types.Values.OfType<Annotation.DimensionType>().Any(own => own.Units == Annotation.DimensionUnits.FeetAndInches),
                     _ => !present.Contains(type.Category)
                 }))
        {
            foreach (var materialId in MaterialsUsedBy(type).ToList())
            {
                if (_materials.ContainsKey(materialId) || template.FindMaterial(materialId) is not { } material) continue;

                // The project's own material of that name, where it has one, rather than a second
                // "Timber, Softwood" beside it.
                if (_materials.Values.FirstOrDefault(own => string.Equals(own.Name, material.Name, StringComparison.OrdinalIgnoreCase)) is { } same &&
                    RepointMaterial(type, materialId, same.Id))
                    continue;

                AddMaterial(material);
            }

            AddType(type);
        }

        // A curtain wall type come from the library puts the project's own mullion types of the
        // names it framed in on its lines, where the project had them already.
        foreach (var curtain in _types.Values.OfType<CurtainWallType>())
        {
            Guid? Own(Guid? slot) =>
                slot is { } id && id != Guid.Empty && FindType<MullionType>(id) is null &&
                template.FindType<MullionType>(id) is { } library &&
                _types.Values.OfType<MullionType>().FirstOrDefault(own => string.Equals(own.Name, library.Name, StringComparison.OrdinalIgnoreCase)) is { } same
                    ? same.Id
                    : slot;
            (curtain.InteriorVertical, curtain.BorderVerticalStart, curtain.BorderVerticalEnd) =
                (Own(curtain.InteriorVertical), Own(curtain.BorderVerticalStart), Own(curtain.BorderVerticalEnd));
            (curtain.InteriorHorizontal, curtain.BorderHorizontalBottom, curtain.BorderHorizontalTop) =
                (Own(curtain.InteriorHorizontal), Own(curtain.BorderHorizontalBottom), Own(curtain.BorderHorizontalTop));
            curtain.TakeDepth(this);
        }

        // A library family saved while it was still a plain box - the wardrobe was one - or as
        // something it is not - a wall unit drawn as open shelves - takes the shape the library
        // has given it since, keeping its size, material and everything else.
        foreach (var own in _types.Values.OfType<ComponentType>().Where(type => type.Form is ComponentForm.Box or ComponentForm.Shelving))
            if (template.TypesOf<ComponentType>().FirstOrDefault(type => string.Equals(type.Name, own.Name, StringComparison.OrdinalIgnoreCase)) is { } shaped &&
                shaped.Form != own.Form && (own.Form == ComponentForm.Box || shaped.Form == ComponentForm.WallUnit))
                own.Form = shaped.Form;

        // Finishes to paint with: a project made before Paint gains them, by name.
        foreach (var finish in FinishMaterials())
            if (!PurgedLibrary.Contains(Purging.KeyOf(finish)) && !_materials.Values.Any(own => string.Equals(own.Name, finish.Name, StringComparison.OrdinalIgnoreCase)))
                AddMaterial(finish);
    }

    /// <summary>
    /// Paints and tiles, for Paint to put on a wall's face: a white emulsion and three colours, a
    /// masonry paint for outside, wall tiles plain and mosaic.
    /// </summary>
    private static IEnumerable<Material> FinishMaterials()
    {
        Material Finish(string name, string colour, decimal cost) => new(name)
        {
            Density = 1300, ThermalConductivity = 0.5, SurfaceColour = ColourRgb.FromHex(colour), CutColour = ColourRgb.FromHex(colour),
            CostPerCubicMetre = cost
        };

        yield return Finish("Paint, White Emulsion", "F2F0EA", 0m);
        yield return Finish("Paint, Terracotta", "B5573A", 0m);
        yield return Finish("Paint, Sage Green", "9AAE8F", 0m);
        yield return Finish("Paint, Charcoal", "3C3F44", 0m);
        yield return Finish("Paint, Masonry, Off-White", "E8E2D2", 0m);
        yield return Finish("Ceramic Tile, White Gloss", "F4F6F7", 0m);
        yield return Finish("Ceramic Tile, Blue Mosaic", "3E6E9E", 0m);
    }

    /// <summary>Points a type that refers to a material by itself at another; false for a type it cannot be done for here.</summary>
    private static bool RepointMaterial(ElementType type, Guid from, Guid to)
    {
        switch (type)
        {
            case SoffitType soffit when soffit.MaterialId == from:
                soffit.MaterialId = to;
                return true;
            case FootingType footing when footing.MaterialId == from || footing.StemMaterialId == from:
                if (footing.MaterialId == from) footing.MaterialId = to;
                if (footing.StemMaterialId == from) footing.StemMaterialId = to;
                return true;
            case ColumnType column when column.MaterialId == from:
                column.MaterialId = to;
                return true;
            case EaveType eave when eave.MaterialId == from || eave.SoffitMaterialId == from:
                if (eave.MaterialId == from) eave.MaterialId = to;
                if (eave.SoffitMaterialId == from) eave.SoffitMaterialId = to;
                return true;
            case MullionType mullion when mullion.MaterialId == from:
                mullion.MaterialId = to;
                return true;
            case FasciaType fascia when fascia.MaterialId == from:
                fascia.MaterialId = to;
                return true;
            case GutterType gutter when gutter.MaterialId == from:
                gutter.MaterialId = to;
                return true;
            case SlabEdgeType slabEdge when slabEdge.MaterialId == from:
                slabEdge.MaterialId = to;
                return true;
            case RoofWindowType roofWindow when roofWindow.FrameMaterialId == from || roofWindow.GlassMaterialId == from:
                if (roofWindow.FrameMaterialId == from) roofWindow.FrameMaterialId = to;
                if (roofWindow.GlassMaterialId == from) roofWindow.GlassMaterialId = to;
                return true;
            case RoofType glazing when glazing.GlazingBarMaterialId == from:
                glazing.GlazingBarMaterialId = to;
                return true;
            default:
                return false;
        }
    }

    /// <summary>The materials a type's layers refer to, if it is a layered build-up.</summary>
    private static IEnumerable<Guid> MaterialsUsedBy(ElementType type) => type switch
    {
        WallType wall => wall.Structure.Layers.Select(layer => layer.MaterialId),
        CurtainWallType curtain => new[] { curtain.GlassMaterialId, curtain.SolidMaterialId, curtain.MullionMaterialId },
        WallSweepType sweep => new[] { sweep.MaterialId },
        FasciaType fascia => new[] { fascia.MaterialId },
        GutterType gutter => new[] { gutter.MaterialId },
        SlabEdgeType slabEdge => new[] { slabEdge.MaterialId },
        SoffitType soffit => new[] { soffit.MaterialId },
        EaveType eave => new[] { eave.MaterialId, eave.SoffitMaterialId },
        MullionType mullion => new[] { mullion.MaterialId },
        FootingType footing => new[] { footing.MaterialId, footing.StemMaterialId },
        RoofWindowType roofWindow => new[] { roofWindow.FrameMaterialId, roofWindow.GlassMaterialId },
        ColumnType column => new[] { column.MaterialId },
        RoofType roof => roof.Structure.Layers.Select(layer => layer.MaterialId).Append(roof.GlazingBarMaterialId),
        SlabType slab => slab.Structure.Layers.Select(layer => layer.MaterialId),
        _ => Array.Empty<Guid>()
    };

    /// <summary>
    /// A new project from the default template (specification section 12.2): a ground floor
    /// and first floor, a small material palette, and three wall types that between them
    /// exercise single-layer and multi-layer assemblies.
    /// </summary>
    public static BimDocument CreateDefault()
    {
        var document = new BimDocument();

        var ground = new Level { Name = "Ground Floor", Elevation = 0 };
        var first = new Level { Name = "First Floor", Elevation = 3000 };
        document.AddLevel(ground);
        document.AddLevel(first);

        var concrete = new Material("Concrete, Cast In Situ")
        {
            Density = 2400,
            ThermalConductivity = 2.3,
            SurfaceColour = ColourRgb.FromHex("9E9E9E"),
            CutColour = ColourRgb.FromHex("8A8A8A"),
            CostPerCubicMetre = 120m
        };
        var brick = new Material("Brick, Common")
        {
            Density = 1900,
            ThermalConductivity = 0.77,
            SurfaceColour = ColourRgb.FromHex("A8563C"),
            CutColour = ColourRgb.FromHex("9C4F37"),
            CostPerCubicMetre = 180m
        };
        var block = new Material("Concrete Block")
        {
            Density = 1400,
            ThermalConductivity = 0.51,
            SurfaceColour = ColourRgb.FromHex("9A9E93"),
            CutColour = ColourRgb.FromHex("8B8F85"),
            CostPerCubicMetre = 95m
        };
        var insulation = new Material("Rigid Insulation")
        {
            Density = 32,
            ThermalConductivity = 0.022,
            SurfaceColour = ColourRgb.FromHex("E8D24B"),
            CutColour = ColourRgb.FromHex("D8C23B"),
            CostPerCubicMetre = 210m
        };
        var cavity = new Material("Air Cavity")
        {
            Density = 1.2,
            ThermalConductivity = 0.025,
            SurfaceColour = ColourRgb.FromHex("B4BBC3"),
            CutColour = ColourRgb.FromHex("A3ABB5")
        };
        var plaster = new Material("Cement Plaster")
        {
            Density = 1900,
            ThermalConductivity = 0.72,
            SurfaceColour = ColourRgb.FromHex("D6D2C8"),
            CutColour = ColourRgb.FromHex("C6C2B8"),
            CostPerCubicMetre = 140m
        };
        var plasterboard = new Material("Gypsum Plasterboard")
        {
            Density = 800,
            ThermalConductivity = 0.25,
            SurfaceColour = ColourRgb.FromHex("E4E0D6"),
            CutColour = ColourRgb.FromHex("D4D0C6"),
            CostPerCubicMetre = 160m
        };

        // Aircrete block, light and warm, for the inner leaf of an outside wall; mineral wool for
        // a stud wall's insulation and its sound.
        var aircrete = new Material("Aircrete Block")
        {
            Density = 600,
            ThermalConductivity = 0.11,
            SurfaceColour = ColourRgb.FromHex("C9CBC4"),
            CutColour = ColourRgb.FromHex("B9BBB4"),
            CostPerCubicMetre = 110m
        };
        var mineralWool = new Material("Mineral Wool Insulation")
        {
            Density = 30,
            ThermalConductivity = 0.035,
            SurfaceColour = ColourRgb.FromHex("D9C38A"),
            CutColour = ColourRgb.FromHex("C9B37A"),
            CostPerCubicMetre = 60m
        };

        foreach (var material in new[] { concrete, brick, block, insulation, cavity, plaster, plasterboard, aircrete, mineralWool })
            document.AddMaterial(material);
        foreach (var finish in FinishMaterials()) document.AddMaterial(finish);

        // A garden's or a cut's: concrete cast with its base, checked for standing on the Foundations tab and in Warnings.
        // Its rating by BS EN 1992-1-2 Table 5.4: 250 thick, its bars taken 35 in - 25 cover and a 20 bar - loaded to 0.7 and exposed on one side, 120 minutes (round 183).
        var retaining = new WallType("Retaining - Concrete 250mm", CompoundStructure.Single(concrete.Id, 250))
        { FireRating = FireRatings.Minutes(FireRatings.ConcreteWall(250, 35, heavilyLoaded: true, bothSides: false)),
            Function = WallFunction.Retaining,
            TypeMark = "RW1",
            AssemblyCode = "B2010",
            Cost = 180m
        };

        // A single structural layer - the simplest assembly.
        var generic = new WallType("Generic - 200mm", CompoundStructure.Single(concrete.Id, 200))
        {
            Function = WallFunction.Interior,
            TypeMark = "W1",
            AssemblyCode = "B2010",
            FireRating = "60 min",
            AcousticRating = 45,
            Cost = 85m,
            CoarseScaleFillColour = ColourRgb.FromHex("8A93A1")
        };

        // Exterior cavity wall: brick outer leaf, cavity, insulation, an aircrete block inner leaf,
        // plaster - 0.25 W/m²K, inside the 0.26 Approved Document L allows a new dwelling's wall.
        var exterior = new WallType("Exterior - Brick on Block 330mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, brick.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 25, wraps: false),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50, wraps: false),
            new MaterialLayer(LayerFunction.Structure, aircrete.Id, 140),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 15)))
        {
            Function = WallFunction.Exterior,
            TypeMark = "EW1",
            AssemblyCode = "B2010",
            FireRating = "120 min",
            AcousticRating = 53,
            ThermalResistance = 4.05,
            HeatTransferCoefficient = 0.25,
            Cost = 165m,

            // Closed at its head and round its openings by insulated cavity closers: two leaves of brick and block, no cavity barriers asked (Diagram 5.3).
            Cavity = CavityClosing.Closers,
            CoarseScaleFillColour = ColourRgb.FromHex("A8846E"),

            // The brick returns round an exposed end, as brickwork does, rather than leaving
            // the cavity and the blockwork on show at a corner.
            WrapAtEnds = WallWrapping.Exterior
        };

        // Lightweight partition: board, stud zone, board.
        var partition = new WallType("Interior - Partition 125mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5),
            new MaterialLayer(LayerFunction.Structure, cavity.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            Function = WallFunction.Interior,
            TypeMark = "P1",
            AssemblyCode = "C1010",
            FireRating = "30 min",
            AcousticRating = 38,
            Cost = 48m,
            CoarseScaleFillColour = ColourRgb.FromHex("BFBAAE"),

            // The board returns round an end rather than showing the stud zone.
            WrapAtEnds = WallWrapping.Exterior
        };

        // Doors and windows, sized to the metric ranges used on drawings.
        var singleDoor = new DoorType("Single - 900 x 2100", 900, 2100)
        {
            TypeMark = "D1",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Swing,
            LeafCount = 1,
            PanelMaterial = "Timber, Painted",
            LeafDesign = DoorLeafDesign.Panelled,
            FrameMaterial = "Timber",
            FireRating = "30 min",
            AcousticRating = 29,
            Cost = 320m
        };

        var doubleDoor = new DoorType("Double - 1800 x 2100", 1800, 2100)
        {
            TypeMark = "D2",
            AssemblyCode = "C1020",
            Operation = DoorOperation.DoubleSwing,
            LeafCount = 2,
            PanelMaterial = "Timber, Painted",
            LeafDesign = DoorLeafDesign.Panelled,
            FrameMaterial = "Timber",
            FireRating = "60 min",
            AcousticRating = 32,
            Cost = 640m
        };

        // A twin slider: one leaf fixed, the other running across it. Used exactly where
        // there is no spare wall for a panel to park on.
        var twinSlider = new DoorType("Sliding Twin - 1800 x 2100", 1800, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D3",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Sliding,
            LeafCount = 2,
            PanelMaterial = "Oak, Glazed",
            LeafDesign = DoorLeafDesign.Glazed,
            FrameMaterial = "Oak",
            AcousticRating = 26,
            Cost = 720m
        };

        var singleSlider = new DoorType("Sliding - 900 x 2100", 900, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D4",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Sliding,
            LeafCount = 1,
            PanelMaterial = "Timber, Painted",
            LeafDesign = DoorLeafDesign.Flush,
            FrameMaterial = "Timber",
            AcousticRating = 24,
            Cost = 410m
        };

        // The designs door families come in, as Revit's library shows them: a glazed French pair,
        // a single glazed door with glazing bars, a louvred bi-fold closet door, and a panelled
        // front door under an arched sunburst light.
        var frenchDoor = new DoorType("French Double - 1500 x 2100", 1500, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D5",
            AssemblyCode = "C1020",
            Operation = DoorOperation.DoubleSwing,
            LeafCount = 2,
            LeafDesign = DoorLeafDesign.FrenchGlazed,
            GlazingRows = 4,
            PanelMaterial = "Pine, Glazed",
            FrameMaterial = "Pine",
            Function = DoorFunction.Exterior,
            HeatTransferCoefficient = 1.4,
            Cost = 980m
        };

        var glazedDoor = new DoorType("Single Glazed - 800 x 2100", 800, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D6",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Swing,
            LeafDesign = DoorLeafDesign.FrenchGlazed,
            GlazingRows = 4,
            PanelMaterial = "Pine, Glazed",
            FrameMaterial = "Pine",
            Cost = 520m
        };

        var bifold = new DoorType("Bi-fold Louvred - 1600 x 2100", 1600, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D7",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Folding,
            LeafCount = 2,
            LeafDesign = DoorLeafDesign.Louvred,
            PanelMaterial = "Pine",
            FrameMaterial = "Pine",
            Thickness = 60,
            Cost = 460m
        };

        var entrance = new DoorType("Entrance Arched Light - 1000 x 2300", 1000, 2300)
        {
            TypeMark = "D8",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Swing,
            LeafDesign = DoorLeafDesign.ArchedTopLight,
            PanelMaterial = "Walnut",
            FrameMaterial = "Walnut",
            Function = DoorFunction.Exterior,
            HeatTransferCoefficient = 1.4,
            FireRating = "30 min",
            TrimWidth = 90,
            Cost = 1450m
        };

        // Curtain wall doors: the glass doors that replace a panel of a curtain wall, as Revit's
        // library has them. One clear pane in a slim anodised frame, no architrave - the
        // mullions round the panel are the frame - and full storey height.
        var curtainSingle = new DoorType("Curtain Wall Sgl Glass - 1000 x 2200", 1000, 2200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "CD1",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Swing,
            LeafDesign = DoorLeafDesign.FullGlass,
            CurtainPanel = true,
            PanelMaterial = "Aluminium, Anodised",
            FrameMaterial = "Aluminium, Anodised",
            Function = DoorFunction.Exterior,
            Thickness = 50,
            TrimWidth = 0,
            Cost = 1850m
        };

        var curtainDouble = new DoorType("Curtain Wall Dbl Glass - 1800 x 2200", 1800, 2200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "CD2",
            AssemblyCode = "C1020",
            Operation = DoorOperation.DoubleSwing,
            LeafCount = 2,
            LeafDesign = DoorLeafDesign.FullGlass,
            CurtainPanel = true,
            PanelMaterial = "Aluminium, Anodised",
            FrameMaterial = "Aluminium, Anodised",
            Function = DoorFunction.Exterior,
            Thickness = 50,
            TrimWidth = 0,
            Cost = 3200m
        };

        // The sliding entrance of a shop or a lobby: two leaves running apart on one track.
        var curtainSlider = new DoorType("Curtain Wall Sliding Glass - 1800 x 2200", 1800, 2200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "CD3",
            AssemblyCode = "C1020",
            Operation = DoorOperation.Sliding,
            LeafCount = 2,
            LeafDesign = DoorLeafDesign.FullGlass,
            CurtainPanel = true,
            PanelMaterial = "Aluminium, Anodised",
            FrameMaterial = "Aluminium, Anodised",
            Function = DoorFunction.Exterior,
            Thickness = 50,
            TrimWidth = 0,
            Cost = 4100m
        };

        // Doors the rules ask for: a front door giving the 850 clear Approved Document M asks of an
        // external door (M4(2) 2.20); a fire door, FD30S and self-closing, for between a house and
        // its garage (Approved Document B 5.6); a wide internal door giving a wheelchair user's 850
        // (M4(3) 3.24); a sectional garage door; and the US's 36 x 80 in exterior door, 32 in clear
        // by 78 in, its egress door (IRC R311.2).
        var frontDoor = new DoorType("Front Door - 1000 x 2100", 1000, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D9", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.HalfGlazed,
            PanelMaterial = "Composite", FrameMaterial = "Composite", Function = DoorFunction.Exterior, HeatTransferCoefficient = 1.4,
            Cost = 1100m, Description = "850 clear and more, for Approved Document M's principal entrance"
        };
        var fireDoor = new DoorType("Fire Door FD30S - 900 x 2100", 900, 2100)
        {
            TypeMark = "D10", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Timber", FireRating = "30 min (FD30S)", SelfClosing = true,
            HardwareSet = "Overhead closer, intumescent strips and smoke seals", Cost = 480m
        };
        var wideDoor = new DoorType("Single - 1000 x 2100", 1000, 2100)
        {
            TypeMark = "D11", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.Panelled,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Timber", FireRating = "30 min", Cost = 360m,
            Description = "850 clear and more, for a wheelchair user's dwelling"
        };
        // A passenger lift's landing door: power-operated, sliding, 800 clear (Approved Document M Volume 2 3.34e).
        var liftDoor = new DoorType("Lift Landing Door - Sliding 900 x 2100", 900, 2100)
        {
            TypeMark = "D18", AssemblyCode = "D1010", Operation = DoorOperation.Sliding, LeafCount = 1, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Stainless Steel", FrameMaterial = "Steel", FireRating = "E 30", Cost = 2400m,
            Description = "A lift's landing door, power-operated and sliding, 800 clear: Approved Document M Volume 2 3.34e"
        };
        // Doors on escape routes in buildings other than homes (Approved Document B Volume 2 5.9 to 5.15): a pair of fire exit doors with panic
        // bars to BS EN 1125, for a crowd or the public; an automatic sliding entrance, its leaves parting and failing safe open; an FD30S with a
        // vision panel, to divide a corridor. A lift's landing doors are power-operated too.
        var panicDoor = new DoorType("Fire Exit Double - Panic Bars 1800 x 2100", 1800, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D19", AssemblyCode = "C1020", Operation = DoorOperation.DoubleSwing, LeafCount = 2, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Steel", FrameMaterial = "Steel", Function = DoorFunction.Exterior, HeatTransferCoefficient = 1.6, SelfClosing = true,
            Fastening = DoorFastening.PanicBar, HardwareSet = "Push bars to BS EN 1125, overhead closers", Cost = 1900m,
            Description = "A pair of fire exit doors with panic bars to BS EN 1125: Approved Document B Volume 2 5.9"
        };
        var autoEntrance = new DoorType("Automatic Sliding Entrance - 2000 x 2200", 2000, 2200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D20", AssemblyCode = "C1020", Operation = DoorOperation.Sliding, LeafCount = 2, LeafDesign = DoorLeafDesign.FullGlass,
            PanelMaterial = "Glass, Toughened", FrameMaterial = "Aluminium", Function = DoorFunction.Exterior, HeatTransferCoefficient = 1.6,
            Automatic = true, Fastening = DoorFastening.None, Cost = 7800m,
            Description = "An automatic bi-parting sliding entrance, failing safe open when the power fails: Approved Document B Volume 2 5.15a"
        };
        var visionDoor = new DoorType("Fire Door FD30S Vision Panel - 1000 x 2100", 1000, 2100)
        {
            TypeMark = "D21", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.HalfGlazed,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Timber", FireRating = "30 min (FD30S)", SelfClosing = true,
            HardwareSet = "Overhead closer, intumescent strips and smoke seals, fire-resisting glass", Cost = 620m,
            Description = "A fire door with a vision panel, dividing a corridor on an escape route: Approved Document B Volume 2 2.26, 5.14a"
        };
        liftDoor.Automatic = true;

        // Into a firefighting lobby from the accommodation: E 60 Sa, self-closing (Approved Document B Volume 2 Diagram 17.1, round 116).
        var fd60 = new DoorType("Fire Door FD60S - 1000 x 2100", 1000, 2100)
        {
            TypeMark = "D22", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Hardwood", FireRating = "60 min (FD60S)", SelfClosing = true,
            HardwareSet = "Overhead closer, intumescent strips and smoke seals", Cost = 780m,
            Description = "A fire door E 60 Sa, into a firefighting lobby from the accommodation: Approved Document B Volume 2 Diagram 17.1"
        };
        // Healthcare premises' (Health Building Note 00-04, round 201): a general traffic lift's landing door 1100 clear and 2000 high (6.29), a
        // trolley or bed lift's 1370 and 2100 (6.30); a pair of fire doors into a ward, 1620 clear with both leaves open for a bed turning in off a
        // corridor (8.19), glazed to see who comes the other way (8.56).
        var hbnLiftDoor = new DoorType("Lift Landing Door - Sliding 1200 x 2100, HBN 00-04", 1200, 2100)
        {
            TypeMark = "D23", AssemblyCode = "D1010", Operation = DoorOperation.Sliding, LeafCount = 1, LeafDesign = DoorLeafDesign.Flush, Automatic = true,
            PanelMaterial = "Stainless Steel", FrameMaterial = "Steel", FireRating = "E 30", Cost = 2900m,
            Description = "A general traffic lift's landing door in healthcare premises, power-operated and sliding, 1100 clear and 2050 high: Health Building Note 00-04 6.29"
        };
        var bedLiftDoor = new DoorType("Lift Landing Door - Sliding 1500 x 2200, Bed Lift", 1500, 2200)
        {
            TypeMark = "D24", AssemblyCode = "D1010", Operation = DoorOperation.Sliding, LeafCount = 1, LeafDesign = DoorLeafDesign.Flush, Automatic = true,
            PanelMaterial = "Stainless Steel", FrameMaterial = "Steel", FireRating = "E 30", Cost = 3600m,
            Description = "A trolley or bed lift's landing door, power-operated and sliding, 1400 clear and 2150 high: Health Building Note 00-04 6.30"
        };
        var bedDoor = new DoorType("Bed Door - Double 1800 x 2100, FD30S Vision Panels", 1800, 2100)
        {
            TypeMark = "D25", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafCount = 2, LeafDesign = DoorLeafDesign.HalfGlazed,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Hardwood", FireRating = "30 min (FD30S)", SelfClosing = true,
            HardwareSet = "Swing-free closers on the fire alarm, intumescent strips and smoke seals, acoustic seals round the leaves and a drop seal, fire-resisting glass, kick plates",
            AcousticRating = 32, Cost = 1450m,
            Description = "A pair of fire doors into a ward or bedroom, 1620 clear with both leaves open for a bed turning in off a corridor: Health Building Note 00-04 8.19, 8.26, 8.56"
        };
        // Into a consulting, examination or treatment room, an office or a bedroom off a corridor (Health Technical Memorandum 08-01, round 202): a
        // solid-core leaf, 21 kg/m² at least, sealed all round, a drop seal at its threshold - Rw 35 (2.73, 2.75); no vision panel, for privacy.
        var acousticDoor = new DoorType("Acoustic Door - 1000 x 2100, FD30S Rw 35 Seals", 1000, 2100)
        {
            TypeMark = "D26", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Timber, Solid Core", FrameMaterial = "Hardwood", FireRating = "30 min (FD30S)", SelfClosing = true, AcousticRating = 35,
            HardwareSet = "Overhead closer, intumescent strips and smoke seals, acoustic perimeter seals, a drop seal at the threshold", Cost = 860m,
            Description = "A solid-core doorset sealed all round, into a consulting room, an office or a bedroom off a corridor: Health Technical Memorandum 08-01 2.73, 2.75"
        };

        // Into a critical care single-bed room (round 205): a door and a half - an unequal pair - for a bed and bulky equipment, glazed for
        // observation and sealed tight to keep air from passing (Health Building Note 04-02 4.16, 6.5, 6.7).
        var isolationDoor = new DoorType("Isolation Door - Unequal Pair 1500 x 2100, FD30S Sealed", 1500, 2100)
        {
            TypeMark = "D27", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafCount = 2, LeafDesign = DoorLeafDesign.HalfGlazed,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Hardwood", FireRating = "30 min (FD30S)", SelfClosing = true,
            HardwareSet = "Overhead closer on the main leaf, flush bolts on the half leaf, intumescent strips and smoke seals, perimeter and drop seals, fire-resisting glass, kick plates",
            Cost = 1380m,
            Description = "A door and a half - a 1000 leaf and a 500 one - into a critical care single-bed room from its lobby, wide enough for its bed and bulky equipment, sealed tight: Health Building Note 04-02 6.5, 6.7"
        };

        var garageDoor = new DoorType("Garage Door - Sectional 2400 x 2100", 2400, 2100)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D12", AssemblyCode = "C1020", Operation = DoorOperation.Overhead, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Steel, Insulated", FrameMaterial = "Steel", Function = DoorFunction.Exterior, Thickness = 60, Cost = 1600m
        };
        var usExterior = new DoorType("Exterior Door - 36 x 80 in", 965, 2083)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D13", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafDesign = DoorLeafDesign.HalfGlazed,
            PanelMaterial = "Fiberglass", FrameMaterial = "Timber", Function = DoorFunction.Exterior, HeatTransferCoefficient = 1.7,
            Cost = 900m, Description = "32 in clear by 78 in: the IRC's egress door"
        };

        // The US's inside doors, in its stock sizes: a 30 in for a bathroom or closet, a 32 in for a bedroom.
        var usInterior30 = new DoorType("Interior Door - 30 x 80 in", 762, 2032)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D14", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafCount = 1, LeafDesign = DoorLeafDesign.Panelled,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Timber", Cost = 240m
        };
        var usInterior32 = new DoorType("Interior Door - 32 x 80 in", 813, 2032)
        { FireRating = FireRatings.NotRated,
            TypeMark = "D15", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafCount = 1, LeafDesign = DoorLeafDesign.Panelled,
            PanelMaterial = "Timber, Painted", FrameMaterial = "Timber", Cost = 260m
        };

        // Between a US house and its garage: solid, 20 minutes, self-closing and self-latching (IRC R302.5.1).
        var usGarageEntry = new DoorType("Garage Entry Door - 36 x 80 in, 20 min", 914, 2032)
        {
            TypeMark = "D16", AssemblyCode = "C1020", Operation = DoorOperation.Swing, LeafCount = 1, LeafDesign = DoorLeafDesign.Flush,
            PanelMaterial = "Steel, Solid Core", FrameMaterial = "Steel", FireRating = "20 min", SelfClosing = true,
            HardwareSet = "Spring hinges and a latching lockset", Cost = 520m
        };

        // Glass in a door is safety glass, as it is sold: Approved Document K and the IRC ask it.
        foreach (var door in new[] { singleDoor, doubleDoor, twinSlider, singleSlider, frenchDoor, glazedDoor, bifold, entrance, curtainSingle, curtainDouble, curtainSlider, frontDoor, usExterior, usInterior30, usInterior32, usGarageEntry, panicDoor, autoEntrance, visionDoor, bedDoor })
            door.SafetyGlazing = Doors.Glazed(door);

        var casement = new WindowType("Casement - 1200 x 1200", 1200, 1200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W1",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Casement,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.4,
            SolarHeatGainCoefficient = 0.55,
            Cost = 410m
        };

        var picture = new WindowType("Fixed - 2400 x 1500", 2400, 1500)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W2",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Fixed,
            GlazingType = "Double glazed, low-E, toughened",
            FrameMaterial = "Aluminium, thermally broken",
            HeatTransferCoefficient = 1.6,
            SolarHeatGainCoefficient = 0.48,
            Cost = 890m,
            SafetyGlazing = true
        };

        // The rest of the window library: one of each way a window opens, and the divided
        // lights that tell a Georgian sash from a sheet of glass.
        var casementDouble = new WindowType("Casement Double - 1800 x 1350", 1800, 1350)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W3",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Casement,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "Timber, Painted",
            HeatTransferCoefficient = 1.5,
            Cost = 620m
        };

        var georgian = new WindowType("Casement Georgian - 900 x 1500", 900, 1500)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W4",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Casement,
            GlazingRows = 3,
            GlazingColumns = 2,
            GlazingType = "Double glazed",
            FrameMaterial = "Timber, Painted",
            HeatTransferCoefficient = 1.4,
            Cost = 540m
        };

        var awning = new WindowType("Awning - 1200 x 600", 1200, 600)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W5",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Awning,
            GlazingType = "Double glazed",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.5,
            Cost = 280m
        };

        var hopper = new WindowType("Hopper - 900 x 600", 900, 600)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W6",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Hopper,
            GlazingType = "Double glazed, obscured",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.6,
            Cost = 240m
        };

        var slidingWindow = new WindowType("Sliding - 1800 x 1200", 1800, 1200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W7",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Sliding,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "Aluminium, thermally broken",
            HeatTransferCoefficient = 1.4,
            Cost = 700m
        };

        var tiltAndTurn = new WindowType("Tilt and Turn - 1000 x 1400", 1000, 1400)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W8",
            AssemblyCode = "B2020",
            Operation = WindowOperation.TiltAndTurn,
            GlazingType = "Triple glazed",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.1,
            Cost = 660m
        };

        var doubleHung = new WindowType("Double Hung - 900 x 1500", 900, 1500)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W9",
            AssemblyCode = "B2020",
            Operation = WindowOperation.DoubleHung,
            GlazingRows = 2,
            GlazingColumns = 2,
            GlazingType = "Double glazed",
            FrameMaterial = "Timber, Painted",
            HeatTransferCoefficient = 1.4,
            Cost = 720m
        };

        var louvred = new WindowType("Louvred - 600 x 1200", 600, 1200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W10",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Louvred,
            GlazingType = "Single glazed, obscured",
            FrameMaterial = "Aluminium, Anodised",
            HeatTransferCoefficient = 4.2,
            SolarHeatGainCoefficient = 0.7,
            Cost = 310m,
            Description = "Single glazed louvres: for a store or a porch, not a heated room"
        };

        var bay = new WindowType("Bay - 2400 x 1500", 2400, 1500)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W11",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Bay,
            GlazingRows = 2,
            GlazingType = "Double glazed, low-E, toughened",
            FrameMaterial = "Timber, Painted",
            HeatTransferCoefficient = 1.4,
            Cost = 2100m,
            SafetyGlazing = true
        };

        var rooflight = new WindowType("Fixed Light - 600 x 600", 600, 600)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W12",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Fixed,
            GlazingType = "Double glazed",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.6,
            Cost = 180m
        };

        // Windows divided into lights by mullions and a transom: a three-light casement with its
        // outer lights side-hung, a pair with top-hung fanlights over, a fixed light with a fanlight
        // to open for air, and two double-hung windows mulled side by side as the US has them.
        var threeLight = new WindowType("Casement 3-Light - 1770 x 1200", 1770, 1200)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W13",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Casement,
            Lights = 3,
            LightPattern = "OFO",
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.4,
            Cost = 690m
        };
        var fanlights = new WindowType("Casement 2-Light, Top-Hung Fanlights - 1200 x 1350", 1200, 1350)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W14",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Casement,
            Lights = 2,
            LightPattern = "OF",
            TransomHeight = 950,
            Fanlight = FanlightOperation.TopHung,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.4,
            Cost = 640m
        };
        var fixedFanlight = new WindowType("Fixed with Top-Hung Fanlight - 900 x 1500", 900, 1500)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W15",
            AssemblyCode = "B2020",
            Operation = WindowOperation.Fixed,
            TransomHeight = 1100,
            Fanlight = FanlightOperation.TopHung,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "uPVC",
            HeatTransferCoefficient = 1.4,
            Cost = 420m
        };
        // The US's stock windows in inches: a vinyl double hung, and a casement for a kitchen or a bathroom.
        var usDoubleHung = new WindowType("Double Hung - 36 x 60 in", 914, 1524)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W17", AssemblyCode = "B2020", Operation = WindowOperation.DoubleHung, GlazingRows = 2, GlazingColumns = 1,
            GlazingType = "Double glazed, low-E", FrameMaterial = "Vinyl", HeatTransferCoefficient = 1.6, Cost = 520m
        };
        // An egress casement (round 143): 30 x 48 in, its sash clear 25 x 43 in, 7.4 sq ft - an emergency escape and rescue opening by IRC
        // R310.2.1, for a bedroom or a basement.
        var usEgressCasement = new WindowType("Casement - 30 x 48 in, Egress", 762, 1219)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W20", AssemblyCode = "B2020", Operation = WindowOperation.Casement,
            GlazingType = "Double glazed, low-E", FrameMaterial = "Vinyl", HeatTransferCoefficient = 1.6, Cost = 520m
        };
        var usCasement = new WindowType("Casement - 24 x 48 in", 610, 1219)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W18", AssemblyCode = "B2020", Operation = WindowOperation.Casement,
            GlazingType = "Double glazed, low-E", FrameMaterial = "Vinyl", HeatTransferCoefficient = 1.6, Cost = 430m
        };

        var twinDoubleHung = new WindowType("Double Hung Twin - 60 x 60 in", 1524, 1524)
        { FireRating = FireRatings.NotRated,
            TypeMark = "W16",
            AssemblyCode = "B2020",
            Operation = WindowOperation.DoubleHung,
            Lights = 2,
            LightPattern = "OO",
            MullionWidth = 76,
            GlazingType = "Double glazed, low-E",
            FrameMaterial = "Vinyl",
            HeatTransferCoefficient = 1.4,
            Cost = 980m
        };

        // Horizontal build-ups, layered from the upper surface downward. The ground floor: a
        // flowing screed on 100 of PIR on the slab - 0.17 W/m²K on the ground under a house, inside
        // the 0.18 Approved Document L allows.
        var screedFloor = new FloorType("Floor - Screed on Slab 250mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plaster.Id, 50),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 100),
            new MaterialLayer(LayerFunction.Structure, concrete.Id, 100)))
        {
            TypeMark = "F1",
            AssemblyCode = "B1010",
            Function = SlabFunction.Structural,
            FireRating = "90 min",
            AcousticRating = 52,
            HeatTransferCoefficient = 0.17,
            Cost = 145m,
            CoarseScaleFillColour = ColourRgb.FromHex("8E8E8E")
        };

        var timberFloor = new FloorType("Floor - Timber 220mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plasterboard.Id, 20),
            new MaterialLayer(LayerFunction.Structure, cavity.Id, 180),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 20)))
        {
            TypeMark = "F2",
            AssemblyCode = "B1010",
            Function = SlabFunction.Structural,
            FireRating = "30 min",
            AcousticRating = 40,
            Cost = 88m,
            CoarseScaleFillColour = ColourRgb.FromHex("A89878")
        };

        var plasterboardCeiling = new CeilingType("Ceiling - Plasterboard 25mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 25)))
        {
            TypeMark = "C1",
            AssemblyCode = "C3030",
            Function = SlabFunction.Architectural,
            FireRating = "30 min",
            Cost = 34m,
            CoarseScaleFillColour = ColourRgb.FromHex("D4D0C6")
        };

        // A pitched roof's build-up: slates on timber rafters, lined underneath - light enough
        // for a dormer, which the Dormer tool gives it where the main roof is heavier.
        var slate = new Material("Roof Slate, Blue-Grey")
        {
            Density = 2700,
            ThermalConductivity = 2.2,
            SurfaceColour = ColourRgb.FromHex("59616B"),
            CutColour = ColourRgb.FromHex("4B525B"),
            CostPerCubicMetre = 2600m
        };
        var softwood = new Material("Timber, Softwood")
        {
            Density = 500,
            ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("C2A27A"),
            CutColour = ColourRgb.FromHex("B0906A"),
            CostPerCubicMetre = 650m
        };
        foreach (var material in new[] { slate, softwood }) document.AddMaterial(material);

        // A warm pitched roof: slate on rafters with PIR between them and under them - 0.16 W/m²K,
        // as Approved Document L allows a new dwelling's roof; and a loft's ceiling with mineral
        // wool laid on it, for a cold roof whose slates and rafters keep out only the weather.
        var insulatedRafters = new Material("Timber Rafters with PIR Between")
        {
            Density = 150,
            ThermalConductivity = 0.038,
            SurfaceColour = ColourRgb.FromHex("D8C690"),
            CutColour = ColourRgb.FromHex("C8B680"),
            CostPerCubicMetre = 420m
        };
        document.AddMaterial(insulatedRafters);
        var warmRoof = new RoofType("Roof - Insulated Slate on Rafters 230mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, slate.Id, 18),
            new MaterialLayer(LayerFunction.Structure, insulatedRafters.Id, 150),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "R3", AssemblyCode = "B1020", Function = SlabFunction.Structural, FireRating = "30 min",
            HeatTransferCoefficient = 0.16, Cost = 175m, CoarseScaleFillColour = ColourRgb.FromHex("7A6A58")
        };
        // Tiled roofs, warm as the slate one: clay plain tiles, laid at 35 degrees at the least, and
        // concrete interlocking tiles, at 15 (BS 5534).
        var plainTile = new Material("Roof Tile, Clay Plain")
        {
            Density = 2000, ThermalConductivity = 1.0,
            SurfaceColour = ColourRgb.FromHex("9C4E36"), CutColour = ColourRgb.FromHex("8C442E"), CostPerCubicMetre = 2200m
        };
        var interlockingTile = new Material("Roof Tile, Concrete Interlocking")
        {
            Density = 2100, ThermalConductivity = 1.5,
            SurfaceColour = ColourRgb.FromHex("5E5A57"), CutColour = ColourRgb.FromHex("504C49"), CostPerCubicMetre = 900m
        };
        document.AddMaterial(plainTile);
        document.AddMaterial(interlockingTile);
        var plainTileRoof = new RoofType("Roof - Plain Clay Tiles on Insulated Rafters 240mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plainTile.Id, 28),
            new MaterialLayer(LayerFunction.Structure, insulatedRafters.Id, 150),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "R4", AssemblyCode = "B1020", Function = SlabFunction.Structural, FireRating = "30 min",
            HeatTransferCoefficient = 0.16, Cost = 185m, CoarseScaleFillColour = ColourRgb.FromHex("8C5A44")
        };
        var interlockingRoof = new RoofType("Roof - Concrete Interlocking Tiles on Insulated Rafters 240mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, interlockingTile.Id, 28),
            new MaterialLayer(LayerFunction.Structure, insulatedRafters.Id, 150),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "R5", AssemblyCode = "B1020", Function = SlabFunction.Structural, FireRating = "30 min",
            HeatTransferCoefficient = 0.16, Cost = 150m, CoarseScaleFillColour = ColourRgb.FromHex("66615D")
        };

        var loftCeiling = new CeilingType("Ceiling - Plasterboard under 270mm Mineral Wool", new CompoundStructure(
            new MaterialLayer(LayerFunction.ThermalAir, mineralWool.Id, 270),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "C2", AssemblyCode = "C3030", Function = SlabFunction.Architectural, FireRating = "30 min", Cost = 42m,
            CoarseScaleFillColour = ColourRgb.FromHex("D9C38A")
        };

        var pitchedRoof = new RoofType("Roof - Slate on Timber Rafters 150mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, slate.Id, 18),
            new MaterialLayer(LayerFunction.Structure, softwood.Id, 120),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12)))
        {
            TypeMark = "R2",
            AssemblyCode = "B1020",
            Function = SlabFunction.Structural,
            FireRating = "30 min",
            HeatTransferCoefficient = 0.2,
            Cost = 120m,
            CoarseScaleFillColour = ColourRgb.FromHex("7A6A58")
        };

        var flatRoof = new RoofType("Roof - Warm Flat 320mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plaster.Id, 10),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 160),
            new MaterialLayer(LayerFunction.Structure, concrete.Id, 150)))
        {
            TypeMark = "R1",
            AssemblyCode = "B1020",
            Function = SlabFunction.Structural,
            FireRating = "90 min",
            HeatTransferCoefficient = 0.15,
            Cost = 195m,
            CoarseScaleFillColour = ColourRgb.FromHex("6E7A86")
        };

        // Curtain walls: a framed storefront, and a plain glass wall to divide as needed.
        var glass = new Material("Glass, Clear")
        {
            Density = 2500,
            ThermalConductivity = 1.0,
            SurfaceColour = ColourRgb.FromHex("8CC4E0"),
            CutColour = ColourRgb.FromHex("6FA9C7"),
            CostPerCubicMetre = 900m
        };
        var aluminium = new Material("Aluminium, Anodised")
        {
            Density = 2700,
            ThermalConductivity = 160,
            SurfaceColour = ColourRgb.FromHex("B8BCC2"),
            CutColour = ColourRgb.FromHex("9DA2A9"),
            CostPerCubicMetre = 9000m
        };
        var spandrel = new Material("Spandrel Panel, Insulated")
        {
            Density = 150,
            ThermalConductivity = 0.03,
            SurfaceColour = ColourRgb.FromHex("4F5B66"),
            CutColour = ColourRgb.FromHex("434E58"),
            CostPerCubicMetre = 600m
        };
        foreach (var material in new[] { glass, aluminium, spandrel }) document.AddMaterial(material);

        // Sloped glazing: a double glazed unit, 6 mm panes either side of a 16 mm cavity - 30 kg/m² of glass over
        // its 28 mm, so the unit as one layer weighs what its glass does - between aluminium bars, thermally
        // broken. Its U is the whole glazing's, bars and all, for a unit lying in a roof - worse than the same
        // unit upright, the air in it moving more - well inside Approved Document L's 2.2 for roof-lights.
        var glazingUnit = new Material("Glass, Double Glazed Unit 6-16-6")
        {
            Density = 30 / 0.028,
            ThermalConductivity = 1.0,
            SurfaceColour = ColourRgb.FromHex("8CC4E0"),
            CutColour = ColourRgb.FromHex("6FA9C7"),
            CostPerCubicMetre = 6000m
        };
        document.AddMaterial(glazingUnit);
        var slopedGlazing = new RoofType("Sloped Glazing - Aluminium Bars, Double Glazed 28mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, glazingUnit.Id, 28)))
        { FireRating = FireRatings.NotRated,
            SlopedGlazing = true, UpBarSpacing = 1000, CrossBarSpacing = 2000, GlazingBarWidth = 60, GlazingBarDepth = 150,
            GlazingBarMaterialId = aluminium.Id, SolarHeatGainCoefficient = 0.45,
            TypeMark = "R6", AssemblyCode = "B3020", Function = SlabFunction.Architectural, HeatTransferCoefficient = 1.8,
            Cost = 750m, CoarseScaleFillColour = ColourRgb.FromHex("8CC4E0")
        };

        // Roof edges: a painted board to cover the ends of the roof, and gutters to hang off it.
        var fasciaBoard = new Material("Timber Fascia, Painted White")
        {
            Density = 500,
            ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("F1F0EA"),
            CutColour = ColourRgb.FromHex("D9D5C7"),
            CostPerCubicMetre = 1400m
        };
        var gutterPlastic = new Material("PVC-U, Black")
        {
            Density = 1400,
            ThermalConductivity = 0.19,
            SurfaceColour = ColourRgb.FromHex("2E3034"),
            CutColour = ColourRgb.FromHex("24262A"),
            CostPerCubicMetre = 3000m
        };
        // Dark by default, so it reads against a light roof and a light wall; white as well.
        var fasciaDark = new Material("Fascia Board, Anthracite")
        {
            Density = 500,
            ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("3E434A"),
            CutColour = ColourRgb.FromHex("33373D"),
            CostPerCubicMetre = 1500m
        };
        foreach (var material in new[] { fasciaBoard, gutterPlastic, fasciaDark }) document.AddMaterial(material);

        // Roof windows: a frame of dark grey aluminium cladding round a double-glazed pane.
        var roofWindowFrame = new Material("Aluminium, Dark Grey")
        {
            Density = 2700,
            ThermalConductivity = 160,
            SurfaceColour = ColourRgb.FromHex("3A3F46"),
            CutColour = ColourRgb.FromHex("2F343A"),
            CostPerCubicMetre = 9000m
        };
        document.AddMaterial(roofWindowFrame);

        var roofWindow = new RoofWindowType("Roof Window - Centre Pivot 780 x 980")
        {
            Width = 780, Height = 980, Operation = RoofWindowOperation.CentrePivot,
            FrameMaterialId = roofWindowFrame.Id, GlassMaterialId = glass.Id, TypeMark = "RW1", Cost = 420m
        };
        var tallRoofWindow = new RoofWindowType("Roof Window - Centre Pivot 780 x 1400")
        {
            Width = 780, Height = 1400, Operation = RoofWindowOperation.CentrePivot,
            FrameMaterialId = roofWindowFrame.Id, GlassMaterialId = glass.Id, TypeMark = "RW2", Cost = 520m
        };
        var escapeRoofWindow = new RoofWindowType("Roof Window - Top Hung Escape 1140 x 1180")
        {
            Width = 1140, Height = 1180, Operation = RoofWindowOperation.TopHung,
            FrameMaterialId = roofWindowFrame.Id, GlassMaterialId = glass.Id, TypeMark = "RW3", Cost = 690m
        };
        var fixedRooflight = new RoofWindowType("Rooflight - Fixed 1000 x 1000")
        {
            Width = 1000, Height = 1000, Operation = RoofWindowOperation.Fixed, Upstand = 150,
            FrameMaterialId = roofWindowFrame.Id, GlassMaterialId = glass.Id, TypeMark = "RL1", Cost = 610m
        };

        var fascia = new FasciaType("Fascia - 25 mm Board, Anthracite") { Thickness = 25, MaterialId = fasciaDark.Id, TypeMark = "F1", Cost = 20m };
        var whiteFascia = new FasciaType("Fascia - 25 mm Board, White") { Thickness = 25, MaterialId = fasciaBoard.Id, TypeMark = "F2", Cost = 18m };
        var halfRound = new GutterType("Gutter - Half Round 125")
        {
            Shape = GutterShape.HalfRound, Width = 125, WallThickness = 4, MaterialId = gutterPlastic.Id, TypeMark = "G1", Cost = 14m
        };
        var soffitBoard = new SoffitType("Soffit - 12 mm Board") { Thickness = 12, MaterialId = fasciaBoard.Id, TypeMark = "S1", Cost = 22m };

        // Soffits by the air they let into the roof - solid, vented all over, vented down the
        // middle, hollow - in white uPVC, the usual board; and by what they are made of:
        // aluminium, timber, fibre cement, steel.
        var pvcWhite = new Material("PVC-U, White")
        {
            Density = 1400,
            ThermalConductivity = 0.17,
            SurfaceColour = ColourRgb.FromHex("F4F4F1"),
            CutColour = ColourRgb.FromHex("DADAD5"),
            CostPerCubicMetre = 2400m
        };
        var fibreCement = new Material("Fibre Cement Board")
        {
            Density = 1300,
            ThermalConductivity = 0.25,
            SurfaceColour = ColourRgb.FromHex("D6D3CA"),
            CutColour = ColourRgb.FromHex("B9B5AA"),
            CostPerCubicMetre = 1800m
        };
        var coatedSteel = new Material("Steel, Colour Coated")
        {
            Density = 7850,
            ThermalConductivity = 50,
            SurfaceColour = ColourRgb.FromHex("C9CDD1"),
            CutColour = ColourRgb.FromHex("9EA3A8"),
            CostPerCubicMetre = 12000m
        };
        foreach (var material in new[] { pvcWhite, fibreCement, coatedSteel }) document.AddMaterial(material);

        SoffitType Soffit(string name, string mark, double thickness, Material material, SoffitBoard board, decimal cost) =>
            new(name)
            {
                Thickness = thickness, MaterialId = material.Id, Board = board, FreeAirArea = SoffitType.TypicalFreeAirArea(board),
                TypeMark = mark, Cost = cost
            };

        var soffits = new[]
        {
            Soffit("Soffit - uPVC Solid 10 mm", "S2", 10, pvcWhite, SoffitBoard.Solid, 16m),
            Soffit("Soffit - uPVC Vented 10 mm", "S3", 10, pvcWhite, SoffitBoard.Vented, 19m),
            Soffit("Soffit - uPVC Centre Vented 10 mm", "S4", 10, pvcWhite, SoffitBoard.CentreVented, 18m),
            Soffit("Soffit - uPVC Hollow 9 mm", "S5", 9, pvcWhite, SoffitBoard.Hollow, 12m),
            Soffit("Soffit - Aluminium Vented 1 mm", "S6", 1, aluminium, SoffitBoard.Vented, 34m),
            Soffit("Soffit - Timber 18 mm", "S7", 18, softwood, SoffitBoard.Solid, 26m),
            Soffit("Soffit - Fibre Cement 9 mm", "S8", 9, fibreCement, SoffitBoard.Solid, 30m),
            Soffit("Soffit - Steel 0.7 mm, Colour Coated", "S9", 0.7, coatedSteel, SoffitBoard.Solid, 38m)
        };

        // Fascias by what they are made of - timber, uPVC, aluminium, composite, fibre cement -
        // and by the shape of their face: square, a capping board over an old fascia, ogee, round.
        var cedar = new Material("Timber, Western Red Cedar")
        {
            Density = 370, ThermalConductivity = 0.11,
            SurfaceColour = ColourRgb.FromHex("A5673F"), CutColour = ColourRgb.FromHex("8A5433"), CostPerCubicMetre = 1900m
        };
        var composite = new Material("Composite, Wood-Plastic Grey")
        {
            Density = 1300, ThermalConductivity = 0.25,
            SurfaceColour = ColourRgb.FromHex("8C857A"), CutColour = ColourRgb.FromHex("6F695F"), CostPerCubicMetre = 2600m
        };
        // What the slot between a floor's edge and a curtain wall is packed with.
        var fireStop = new Material("Fire Stop, Mineral Wool")
        {
            Density = 100, ThermalConductivity = 0.035,
            SurfaceColour = ColourRgb.FromHex("D8C98A"), CutColour = ColourRgb.FromHex("C9B874"), CostPerCubicMetre = 400m
        };
        foreach (var material in new[] { cedar, composite, fireStop }) document.AddMaterial(material);

        FasciaType Fascia(string name, string mark, FasciaProfile profile, double thickness, Material material, decimal cost) =>
            new(name) { Profile = profile, Thickness = thickness, MaterialId = material.Id, TypeMark = mark, Cost = cost };

        // Gutters by their section - K-style, half round, box, fascia gutter - and in what they
        // are made of: aluminium, copper (bright, or gone green-blue with age), vinyl,
        // galvanised steel, zinc. Each with the downpipes that go with it.
        var aluminiumWhite = new Material("Aluminium, Powder Coated White")
        {
            Density = 2700, ThermalConductivity = 160,
            SurfaceColour = ColourRgb.FromHex("F2F2EE"), CutColour = ColourRgb.FromHex("C9CBCC"), CostPerCubicMetre = 9500m
        };
        var aluminiumAnthracite = new Material("Aluminium, Powder Coated Anthracite")
        {
            Density = 2700, ThermalConductivity = 160,
            SurfaceColour = ColourRgb.FromHex("3B3F45"), CutColour = ColourRgb.FromHex("2E3136"), CostPerCubicMetre = 9500m
        };
        var copper = new Material("Copper")
        {
            Density = 8960, ThermalConductivity = 400,
            SurfaceColour = ColourRgb.FromHex("B87333"), CutColour = ColourRgb.FromHex("8E5626"), CostPerCubicMetre = 90000m
        };
        var copperPatina = new Material("Copper, Patinated")
        {
            Density = 8960, ThermalConductivity = 400,
            SurfaceColour = ColourRgb.FromHex("6FAE9C"), CutColour = ColourRgb.FromHex("8E5626"), CostPerCubicMetre = 90000m
        };
        var galvanised = new Material("Steel, Galvanised")
        {
            Density = 7850, ThermalConductivity = 50,
            SurfaceColour = ColourRgb.FromHex("A9AFB4"), CutColour = ColourRgb.FromHex("858B90"), CostPerCubicMetre = 11000m
        };
        var zinc = new Material("Zinc, Pre-Weathered")
        {
            Density = 7140, ThermalConductivity = 116,
            SurfaceColour = ColourRgb.FromHex("7F868C"), CutColour = ColourRgb.FromHex("656B70"), CostPerCubicMetre = 30000m
        };
        foreach (var material in new[] { aluminiumWhite, aluminiumAnthracite, copper, copperPatina, galvanised, zinc }) document.AddMaterial(material);

        GutterType Gutter(string name, string mark, GutterShape shape, double width, double depth, double sheet, Material material,
            DownpipeShape pipe, double pipeWidth, double pipeDepth, decimal cost) =>
            new(name)
            {
                Shape = shape, Width = width, Depth = depth, WallThickness = sheet, MaterialId = material.Id,
                DownpipeShape = pipe, DownpipeWidth = pipeWidth, DownpipeDepth = pipeDepth, TypeMark = mark, Cost = cost
            };

        var gutters = new[]
        {
            Gutter("Gutter - K-Style 125, Aluminium White", "G3", GutterShape.KStyle, 125, 100, 0.7, aluminiumWhite, DownpipeShape.Rectangular, 50, 75, 18m),
            Gutter("Gutter - K-Style 150, Aluminium White", "G4", GutterShape.KStyle, 150, 115, 0.8, aluminiumWhite, DownpipeShape.Rectangular, 75, 100, 24m),
            Gutter("Gutter - K-Style 125, Vinyl White", "G5", GutterShape.KStyle, 125, 100, 2.5, pvcWhite, DownpipeShape.Rectangular, 50, 75, 11m),
            Gutter("Gutter - K-Style 125, Galvanised Steel", "G6", GutterShape.KStyle, 125, 100, 0.8, galvanised, DownpipeShape.Rectangular, 50, 75, 20m),
            Gutter("Gutter - Half Round 150, Copper", "G7", GutterShape.HalfRound, 150, 75, 0.7, copper, DownpipeShape.Round, 76, 76, 65m),
            Gutter("Gutter - Half Round 150, Copper Patina", "G8", GutterShape.HalfRound, 150, 75, 0.7, copperPatina, DownpipeShape.Round, 76, 76, 65m),
            Gutter("Gutter - Half Round 125, Zinc", "G9", GutterShape.HalfRound, 125, 63, 0.7, zinc, DownpipeShape.Round, 76, 76, 45m),
            Gutter("Gutter - Box 200 x 150, Galvanised Steel", "G10", GutterShape.Box, 200, 150, 1.2, galvanised, DownpipeShape.Square, 100, 100, 40m),
            Gutter("Gutter - Fascia 120 x 180, Aluminium Anthracite", "G11", GutterShape.Fascia, 120, 180, 1.0, aluminiumAnthracite, DownpipeShape.Rectangular, 65, 100, 38m)
        };

        var fascias = new[]
        {
            Fascia("Fascia - Timber 25 mm, Pine", "F3", FasciaProfile.Square, 25, softwood, 14m),
            Fascia("Fascia - Timber 25 mm, Cedar", "F4", FasciaProfile.Square, 25, cedar, 24m),
            Fascia("Fascia - uPVC Square 18 mm, White", "F5", FasciaProfile.Square, 18, pvcWhite, 12m),
            Fascia("Fascia - uPVC Capping 9 mm, White", "F6", FasciaProfile.Capping, 31, pvcWhite, 9m),
            Fascia("Fascia - uPVC Ogee 18 mm, White", "F7", FasciaProfile.Ogee, 18, pvcWhite, 15m),
            Fascia("Fascia - uPVC Round 18 mm, White", "F8", FasciaProfile.Round, 18, pvcWhite, 14m),
            Fascia("Fascia - Aluminium Square, Anthracite", "F9", FasciaProfile.Square, 30, aluminiumAnthracite, 32m),
            Fascia("Fascia - Composite 25 mm, Grey", "F10", FasciaProfile.Square, 25, composite, 22m),
            Fascia("Fascia - Fibre Cement 12 mm", "F11", FasciaProfile.Square, 12, fibreCement, 18m)
        };
        // Eaves of each kind - closed, open, exposed rafter, box, abbreviated - in softwood, their
        // soffits in timber, uPVC or fibre cement: rafters 47 x 150 at 400 centres, as a cut roof
        // is framed, the boarding over open ones 18 mm.
        EaveType Eave(string name, string mark, EaveKind kind, Material soffit, SoffitBoard board, decimal cost, Action<EaveType>? more = null)
        {
            var eave = new EaveType(name)
            {
                MaterialId = softwood.Id, SoffitMaterialId = soffit.Id, Board = board, TypeMark = mark, Cost = cost,
                FreeAirArea = kind is EaveKind.Open or EaveKind.ExposedRafters ? 10000 : SoffitType.TypicalFreeAirArea(board)
            };
            eave.ChangeKind(kind);
            more?.Invoke(eave);
            return eave;
        }

        var eaves = new[]
        {
            Eave("Eave - Closed, Vented uPVC Soffit", "E1", EaveKind.Closed, pvcWhite, SoffitBoard.Vented, 38m),
            Eave("Eave - Closed, Timber Soffit", "E2", EaveKind.Closed, softwood, SoffitBoard.Solid, 44m),
            Eave("Eave - Closed, 1-Hour Fire-Rated Underside", "E3", EaveKind.Closed, fibreCement, SoffitBoard.Solid, 58m,
                eave => eave.Underside = EaveUnderside.OneHour),
            Eave("Eave - Open, Rafters 47 x 150 at 400", "E4", EaveKind.Open, softwood, SoffitBoard.Solid, 32m),
            Eave("Eave - Exposed Rafter Tails, Cove Cut", "E5", EaveKind.ExposedRafters, softwood, SoffitBoard.Solid, 46m),
            Eave("Eave - Exposed Rafter Tails, Knee Braces", "E6", EaveKind.ExposedRafters, softwood, SoffitBoard.Solid, 72m, eave =>
            {
                eave.Tail = RafterTail.Scroll;
                eave.Bracket = EaveBracket.KneeBrace;
                eave.BracketSpacing = 2400;
                eave.BracketHeight = 600;
                eave.BracketWidth = 90;
            }),
            Eave("Eave - Box Cornice, Frieze and Bed Moulding", "E7", EaveKind.Box, softwood, SoffitBoard.CentreVented, 64m),
            Eave("Eave - Box Cornice with Brackets", "E8", EaveKind.Box, softwood, SoffitBoard.CentreVented, 96m, eave =>
            {
                eave.Moulding = EaveMoulding.Ogee;
                eave.FriezeDepth = 200;
                eave.Bracket = EaveBracket.Bracket;
                eave.BracketSpacing = 900;
                eave.BracketHeight = 350;
            }),
            Eave("Eave - Box Cornice with Corbels", "E9", EaveKind.Box, softwood, SoffitBoard.CentreVented, 88m, eave =>
            {
                eave.Bracket = EaveBracket.Corbel;
                eave.BracketSpacing = 1200;
                eave.BracketHeight = 240;
                eave.BracketWidth = 100;
            }),
            Eave("Eave - Abbreviated, Frieze Board", "E10", EaveKind.Abbreviated, softwood, SoffitBoard.Solid, 30m, eave => eave.MouldingSize = 30)
        };

        var boxGutter = new GutterType("Gutter - Box 100 x 75")
        {
            Shape = GutterShape.Box, Width = 100, Depth = 75, WallThickness = 4, MaterialId = gutterPlastic.Id, TypeMark = "G2", Cost = 16m
        };

        var storefront = new CurtainWallType("Curtain Wall - Storefront 1500")
        { FireRating = FireRatings.NotRated,
            AutomaticallyEmbed = true,
            TypeMark = "CW1",
            AssemblyCode = "B2020",
            GlassMaterialId = glass.Id,
            SolidMaterialId = spandrel.Id,
            MullionMaterialId = aluminium.Id,
            Cost = 420m
        };
        var plainGlass = new CurtainWallType("Curtain Wall - Glazed")
        { FireRating = FireRatings.NotRated,
            TypeMark = "CW2",
            AssemblyCode = "B2020",
            VerticalLayout = CurtainGridLayout.None,
            HorizontalLayout = CurtainGridLayout.None,
            GlassMaterialId = glass.Id,
            SolidMaterialId = spandrel.Id,
            MullionMaterialId = aluminium.Id,
            Cost = 380m
        };

        // Mullion types to frame a curtain wall's lines with: aluminium boxes at a storefront's and
        // a stick system's sizes, one with a cover cap on its pressure plate, a round tube, steel
        // and timber, and the four corner sections for where two curtain walls meet.
        MullionType Mullion(string name, string mark, MullionShape shape, double width, double thickness, Material finish, decimal cost,
            MullionMaterial made = MullionMaterial.Aluminium, double wall = 3, double cap = 0, double leg = 0) => new(name)
        {
            Shape = shape, Width1 = width > 0 ? width / 2 : 25, Width2 = width > 0 ? width / 2 : 25, Thickness = thickness, CapDepth = cap, WallThickness = made == MullionMaterial.Timber ? 0 : wall,
            Material = made, MaterialId = finish.Id, Leg1 = leg > 0 ? leg : 100, Leg2 = leg > 0 ? leg : 100, TypeMark = mark, AssemblyCode = "B2020", Cost = cost
        };
        var mullions = new[]
        {
            Mullion("Mullion - Rectangular 50 x 100", "MU1", MullionShape.Rectangular, 50, 100, aluminium, 38m),
            Mullion("Mullion - Rectangular 50 x 150", "MU2", MullionShape.Rectangular, 50, 150, aluminium, 46m),
            Mullion("Mullion - Rectangular 65 x 200", "MU3", MullionShape.Rectangular, 65, 200, aluminium, 64m, wall: 4),
            Mullion("Mullion - Capped 50 x 150, Cover Cap 20", "MU4", MullionShape.Rectangular, 50, 130, aluminiumAnthracite, 58m, cap: 20),
            Mullion("Mullion - Circular 50", "MU5", MullionShape.Circular, 50, 50, aluminium, 42m),
            Mullion("Mullion - Steel 60 x 120", "MU6", MullionShape.Rectangular, 60, 120, galvanised, 72m, MullionMaterial.Steel, wall: 5),
            Mullion("Mullion - Timber 60 x 140", "MU7", MullionShape.Rectangular, 60, 140, softwood, 40m, MullionMaterial.Timber),
            Mullion("Mullion - L Corner 175 x 175", "MU8", MullionShape.CornerL, 0, 150, aluminium, 88m, leg: 175),
            Mullion("Mullion - V Corner 175 x 175", "MU9", MullionShape.CornerV, 0, 150, aluminium, 92m, leg: 175),
            Mullion("Mullion - Trapezoid Corner 175 x 175", "MU10", MullionShape.CornerTrapezoid, 0, 150, aluminium, 92m, leg: 175),
            Mullion("Mullion - Quad Corner 150 x 150", "MU11", MullionShape.CornerQuad, 0, 150, aluminium, 84m, leg: 150)
        };

        // A stick system: capped mullions and transoms between panels, plain boxes round its edges.
        var stickSystem = new CurtainWallType("Curtain Wall - Stick System 1500, Capped")
        { FireRating = FireRatings.NotRated,
            TypeMark = "CW3",
            AssemblyCode = "B2020",
            HorizontalSpacing = 1350,
            GlassMaterialId = glass.Id,
            SolidMaterialId = spandrel.Id,
            MullionMaterialId = aluminium.Id,
            InteriorVertical = mullions[3].Id,
            InteriorHorizontal = mullions[3].Id,
            BorderVerticalStart = mullions[1].Id,
            BorderVerticalEnd = mullions[1].Id,
            BorderHorizontalBottom = mullions[1].Id,
            BorderHorizontalTop = mullions[1].Id,
            MullionAnchors = true,
            Splices = MullionSplices.EveryFloor,
            StackJoint = 25,
            Cost = 520m
        };

        // Sweeps and reveals to place on walls one by one, and a drawn profile for a dado rail.
        var dadoProfile = new SweepProfileType("Dado Rail");
        dadoProfile.Points.AddRange(new[]
        {
            new Point2D(0, 0), new Point2D(12, 0), new Point2D(18, 8), new Point2D(18, 22), new Point2D(26, 32),
            new Point2D(26, 48), new Point2D(18, 58), new Point2D(18, 62), new Point2D(10, 70), new Point2D(0, 70)
        });
        var skirting = new WallSweepType("Skirting - 20 x 100", SweepKind.Sweep)
        {
            Profile = SweepProfile.Skirting, Depth = 20, Height = 100, MaterialId = plaster.Id
        };
        var cornice = new WallSweepType("Cornice - 80 x 150", SweepKind.Sweep)
        {
            Profile = SweepProfile.Cornice, Depth = 80, Height = 150, MaterialId = plaster.Id, Cuttable = false
        };
        var dado = new WallSweepType("Dado Rail - 26 x 70", SweepKind.Sweep)
        {
            ProfileId = dadoProfile.Id, Depth = 26, Height = 70, MaterialId = plaster.Id
        };
        var reveal = new WallSweepType("Reveal - 20 x 20", SweepKind.Reveal) { Depth = 20, Height = 20, MaterialId = brick.Id };
        var shadowGap = new WallSweepType("Shadow Gap - 10 x 10", SweepKind.Reveal) { Depth = 10, Height = 10, MaterialId = plaster.Id };

        // Architectural columns: the box-out round a structural column, and the pier or pilaster
        // that is there to be seen. Square, round and the corner one that tucks into a room.
        var columns = new[]
        {
            new ColumnType("Column - 300 x 300", ColumnShape.Rectangular, 300, 300)
                { TypeMark = "AC1", MaterialId = block.Id, Cost = 140m },
            new ColumnType("Column - 450 x 450", ColumnShape.Rectangular, 450, 450)
                { TypeMark = "AC2", MaterialId = block.Id, Cost = 190m },
            new ColumnType("Column - 300 x 600", ColumnShape.Rectangular, 300, 600)
                { TypeMark = "AC3", MaterialId = block.Id, Cost = 210m },
            new ColumnType("Column - Round 400", ColumnShape.Round, 400, 400)
                { TypeMark = "AC4", MaterialId = concrete.Id, Cost = 230m },
            new ColumnType("Column - Corner 400", ColumnShape.LShaped, 400, 400)
                { TypeMark = "AC5", MaterialId = block.Id, Cost = 175m },
            new ColumnType("Column - Oval 500 x 350", ColumnShape.Round, 500, 350)
                { TypeMark = "AC6", MaterialId = concrete.Id, Cost = 250m },
            new ColumnType("Column - Hexagonal 400", ColumnShape.Hexagonal, 400, 400)
                { TypeMark = "AC7", MaterialId = concrete.Id, Cost = 215m },
            new ColumnType("Column - Octagonal 400", ColumnShape.Octagonal, 400, 400)
                { TypeMark = "AC8", MaterialId = concrete.Id, Cost = 225m },
            new ColumnType("Column - Triangular 450", ColumnShape.Triangular, 450, 450)
                { TypeMark = "AC9", MaterialId = block.Id, Cost = 185m },

            // Shaped columns: the same section, told what to do on the way up. Each is a set of
            // numbers rather than a shape of its own, so changing a height regenerates it.
            new ColumnType("Column - Tapered 500 to 350", ColumnShape.Round, 500, 500)
            {
                TypeMark = "AC10", MaterialId = concrete.Id, Cost = 290m,
                Shaping = { TopScale = 0.7 }
            },
            new ColumnType("Column - Twisted 400", ColumnShape.Rectangular, 400, 400)
            {
                TypeMark = "AC11", MaterialId = concrete.Id, Cost = 340m,
                Shaping = { Twist = 90 }
            },
            new ColumnType("Column - Slanted 400", ColumnShape.Rectangular, 400, 400)
            {
                TypeMark = "AC12", MaterialId = concrete.Id, Cost = 320m,
                Shaping = { SlantAcross = 600 }
            },

            // Classical orders, as parameters: a plinth, a fluted and tapered shaft, a capital.
            new ColumnType("Column - Tuscan 450", ColumnShape.Round, 450, 450)
            {
                TypeMark = "CL1", MaterialId = plaster.Id, Cost = 480m,
                Shaping = { TopScale = 0.84, BaseHeight = 220, BaseSpread = 0.2, CapitalHeight = 220, CapitalSpread = 0.24 }
            },
            new ColumnType("Column - Doric 500", ColumnShape.Round, 500, 500)
            {
                TypeMark = "CL2", MaterialId = plaster.Id, Cost = 620m,
                Shaping =
                {
                    TopScale = 0.8, Flutes = 20, FluteDepth = 26,
                    BaseHeight = 180, BaseSpread = 0.16, CapitalHeight = 260, CapitalSpread = 0.28
                }
            },
            new ColumnType("Column - Ionic 500", ColumnShape.Round, 500, 500)
            {
                TypeMark = "CL3", MaterialId = plaster.Id, Cost = 760m,
                Shaping =
                {
                    TopScale = 0.82, Flutes = 24, FluteDepth = 22,
                    BaseHeight = 300, BaseSpread = 0.22, CapitalHeight = 320, CapitalSpread = 0.34
                }
            }
        };

        foreach (var column in columns) document.AddType(column);

        // Structural columns: steel universal columns at their BS EN 10365 sizes and a W8x31, a
        // square hollow section and 3 in Schedule 40 pipe - the least the IRC takes in steel -
        // timber posts, glulam and concrete.
        var structuralSteel = new Material("Steel, Structural (Primed)")
        {
            Density = 7850, ThermalConductivity = 50,
            SurfaceColour = ColourRgb.FromHex("8B3A2F"), CutColour = ColourRgb.FromHex("6E2D25"), CostPerCubicMetre = 14000m
        };
        var glulam = new Material("Timber, Glulam GL24h")
        {
            Density = 420, ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("D8B886"), CutColour = ColourRgb.FromHex("C4A06C"), CostPerCubicMetre = 1500m
        };
        document.AddMaterial(structuralSteel);
        document.AddMaterial(glulam);

        ColumnType Structural(string name, string mark, ColumnShape shape, double width, double depth, BeamMaterial made, Material finish, decimal cost,
            double flange = 0, double web = 0, double wall = 0, string fire = "", bool treated = false) =>
            new(name, shape, width, depth)
            {
                Structural = true, StructuralMaterial = made, MaterialId = finish.Id, FlangeThickness = flange, WebThickness = web,
                WallThickness = wall, FireRating = fire, PreservativeTreated = treated, TypeMark = mark, AssemblyCode = "B1010", Cost = cost
            };

        var structuralColumns = new[]
        {
            Structural("UC 152 x 152 x 23", "SC1", ColumnShape.IBeam, 152.2, 152.4, BeamMaterial.Steel, structuralSteel, 95m, 6.8, 5.8),
            Structural("UC 152 x 152 x 30", "SC2", ColumnShape.IBeam, 152.9, 157.6, BeamMaterial.Steel, structuralSteel, 120m, 9.4, 6.5),
            Structural("UC 203 x 203 x 46", "SC3", ColumnShape.IBeam, 203.6, 203.2, BeamMaterial.Steel, structuralSteel, 180m, 11.0, 7.2),
            Structural("UC 203 x 203 x 46, Intumescent 30 min", "SC4", ColumnShape.IBeam, 203.6, 203.2, BeamMaterial.Steel, structuralSteel, 230m, 11.0, 7.2, fire: "30 min"),
            Structural("SHS 100 x 100 x 5", "SC5", ColumnShape.HollowRectangular, 100, 100, BeamMaterial.Steel, structuralSteel, 70m, wall: 5),
            Structural("CHS 88.9 x 5.5 - 3 in Schedule 40 Pipe", "SC6", ColumnShape.HollowRound, 88.9, 88.9, BeamMaterial.Steel, structuralSteel, 55m, wall: 5.49),
            Structural("W8x31", "SC7", ColumnShape.IBeam, 203.1, 203.2, BeamMaterial.Steel, structuralSteel, 170m, 11.05, 7.24),
            Structural("Timber Post C24 100 x 100", "SC8", ColumnShape.Rectangular, 100, 100, BeamMaterial.Timber, softwood, 25m),
            Structural("Timber Post C24 150 x 150", "SC9", ColumnShape.Rectangular, 150, 150, BeamMaterial.Timber, softwood, 45m),
            Structural("Timber Post 4x4, Treated", "SC10", ColumnShape.Rectangular, 89, 89, BeamMaterial.Timber, softwood, 20m, treated: true),
            Structural("Timber Post 6x6, Treated", "SC11", ColumnShape.Rectangular, 140, 140, BeamMaterial.Timber, softwood, 38m, treated: true),
            Structural("Glulam GL24h 140 x 140", "SC12", ColumnShape.Rectangular, 140, 140, BeamMaterial.Glulam, glulam, 60m),
            Structural("Concrete 300 x 300", "SC13", ColumnShape.Rectangular, 300, 300, BeamMaterial.Concrete, concrete, 140m, fire: "60 min"),
            Structural("Concrete Round 300", "SC14", ColumnShape.Round, 300, 300, BeamMaterial.Concrete, concrete, 150m, fire: "60 min")
        };
        foreach (var column in structuralColumns) document.AddType(column);

        // Footings: strips of concrete under walls, blockwork on them up to the walls; pads under
        // columns, a concrete pier on each up to its column.
        FootingType Strip(string name, string mark, double width, double thickness, decimal cost) => new(name, FootingKind.Strip)
        {
            Width = width, Thickness = thickness, MaterialId = concrete.Id, StemMaterialId = block.Id, TypeMark = mark, AssemblyCode = "A1010", Cost = cost
        };
        FootingType Pad(string name, string mark, double width, double length, double thickness, decimal cost) => new(name, FootingKind.Pad)
        {
            Width = width, Length = length, Thickness = thickness, MaterialId = concrete.Id, StemMaterialId = concrete.Id, TypeMark = mark, AssemblyCode = "A1010", Cost = cost
        };
        foreach (var footing in new[]
                 {
                     Strip("Strip Footing - 450 x 225", "SF1", 450, 225, 55m),
                     Strip("Strip Footing - 600 x 225", "SF2", 600, 225, 68m),
                     Strip("Strip Footing - 750 x 300", "SF3", 750, 300, 92m),
                     Strip("Strip Footing - 900 x 300", "SF4", 900, 300, 110m),
                     Strip("Strip Footing - 1100 x 400", "SF5", 1100, 400, 150m),
                     Strip("Footing - 16 x 8 in", "SF6", 406.4, 203.2, 50m),
                     Strip("Footing - 24 x 10 in", "SF7", 609.6, 254, 70m),
                     Pad("Pad Footing - 600 x 600 x 300", "PF1", 600, 600, 300, 60m),
                     Pad("Pad Footing - 900 x 900 x 350", "PF2", 900, 900, 350, 110m),
                     Pad("Pad Footing - 1200 x 1200 x 450", "PF3", 1200, 1200, 450, 190m),
                     Pad("Pad Footing - 1500 x 1500 x 600", "PF4", 1500, 1500, 600, 290m),
                     Pad("Pad Footing - 24 x 24 x 12 in", "PF5", 609.6, 609.6, 304.8, 62m)
                 })
            document.AddType(footing);

        // The component families a project starts with: the furniture, casework, sanitaryware
        // and planting a plan is laid out with. Most stand on a level; a wall cabinet or a wall
        // light is fixed to a face, and can be moved to another with Pick New Host.
        var timber = new ColourRgb(0xB4, 0x9A, 0x74);
        var fabric = new ColourRgb(0x7F, 0x86, 0x92);
        var white = new ColourRgb(0xEC, 0xEE, 0xF0);
        var foliage = new ColourRgb(0x5E, 0x8C, 0x4E);
        var stainless = new ColourRgb(0xB8, 0xBC, 0xC0);
        var linen = new ColourRgb(0xE8, 0xDC, 0xC4);
        var enamel = new ColourRgb(0x3A, 0x3D, 0x42);

        var components = new[]
        {
            new ComponentType("Desk - 1500 x 750", BuiltInCategory.Furniture, ComponentForm.Desk, 1500, 750, 750)
                { TypeMark = "F1", Colour = timber, Cost = 240m },
            new ComponentType("Table - Dining 1800 x 900", BuiltInCategory.Furniture, ComponentForm.Table, 1800, 900, 750)
                { TypeMark = "F2", Colour = timber, Cost = 380m },
            new ComponentType("Chair - Dining", BuiltInCategory.Furniture, ComponentForm.Chair, 450, 500, 900)
                { TypeMark = "F3", Colour = timber, Cost = 85m },
            new ComponentType("Chair - Desk", BuiltInCategory.Furniture, ComponentForm.Chair, 600, 600, 950)
                { TypeMark = "F4", Colour = fabric, Cost = 150m },
            new ComponentType("Sofa - Two Seat", BuiltInCategory.Furniture, ComponentForm.Sofa, 1600, 850, 800)
                { TypeMark = "F5", Colour = fabric, Cost = 620m },

            // Beds at the sizes their mattresses are sold in - the UK's, and Approved Document M's
            // furniture schedule, which sizes the principal bedroom's bed a king - their headboards
            // a metre high and the tops of their mattresses at 550.
            new ComponentType("Bed - Single 900 x 1900", BuiltInCategory.Furniture, ComponentForm.Bed, 900, 1900, 1000)
                { TypeMark = "F7", Colour = fabric, Cost = 380m, Description = "UK single: mattress 900 x 1900" },
            new ComponentType("Bed - Small Double 1200 x 1900", BuiltInCategory.Furniture, ComponentForm.Bed, 1200, 1900, 1000)
                { TypeMark = "F14", Colour = fabric, Cost = 420m, Description = "UK small double: mattress 1200 x 1900" },
            new ComponentType("Bed - Double 1350 x 1900", BuiltInCategory.Furniture, ComponentForm.Bed, 1350, 1900, 1000)
                { TypeMark = "F6", Colour = fabric, Cost = 480m, Description = "UK double: mattress 1350 x 1900" },
            new ComponentType("Bed - King 1500 x 2000", BuiltInCategory.Furniture, ComponentForm.Bed, 1500, 2000, 1000)
                { TypeMark = "F15", Colour = fabric, Cost = 540m, Description = "UK king: mattress 1500 x 2000 - the principal bedroom's in Approved Document M" },
            new ComponentType("Bed - Super King 1800 x 2000", BuiltInCategory.Furniture, ComponentForm.Bed, 1800, 2000, 1000)
                { TypeMark = "F16", Colour = fabric, Cost = 690m, Description = "UK super king: mattress 1800 x 2000" },

            // And the US's, in inches: a twin, a full, a queen, a king and a California king.
            new ComponentType("Bed - Twin 38 x 75 in", BuiltInCategory.Furniture, ComponentForm.Bed, 965, 1905, 1100)
                { TypeMark = "F17", Colour = fabric, Cost = 380m, Description = "US twin: mattress 38 x 75 in" },
            new ComponentType("Bed - Full 54 x 75 in", BuiltInCategory.Furniture, ComponentForm.Bed, 1372, 1905, 1100)
                { TypeMark = "F18", Colour = fabric, Cost = 460m, Description = "US full: mattress 54 x 75 in" },
            new ComponentType("Bed - Queen 60 x 80 in", BuiltInCategory.Furniture, ComponentForm.Bed, 1524, 2032, 1100)
                { TypeMark = "F19", Colour = fabric, Cost = 540m, Description = "US queen: mattress 60 x 80 in" },
            new ComponentType("Bed - King 76 x 80 in", BuiltInCategory.Furniture, ComponentForm.Bed, 1930, 2032, 1100)
                { TypeMark = "F20", Colour = fabric, Cost = 720m, Description = "US king: mattress 76 x 80 in" },
            new ComponentType("Bed - California King 72 x 84 in", BuiltInCategory.Furniture, ComponentForm.Bed, 1829, 2134, 1100)
                { TypeMark = "F21", Colour = fabric, Cost = 760m, Description = "US California king: mattress 72 x 84 in" },

            // A bunk bed on 900 x 1900 mattresses, its upper bed 1000 up and guarded as EN 747
            // asks; a cot on a 600 x 1200 mattress, its rails 900 high.
            new ComponentType("Bunk Bed - 900 x 1900", BuiltInCategory.Furniture, ComponentForm.BunkBed, 1020, 2020, 1600)
                { TypeMark = "F22", Colour = timber, Cost = 450m, Description = "Two 900 x 1900 mattresses; upper bed guarded to EN 747-1" },
            new ComponentType("Cot - 600 x 1200", BuiltInCategory.Furniture, ComponentForm.Cot, 680, 1280, 900)
                { TypeMark = "F23", Colour = white, Cost = 220m, Description = "Cot to BS EN 716: mattress 600 x 1200" },
            new ComponentType("Wardrobe - 1000 x 600", BuiltInCategory.Furniture, ComponentForm.Wardrobe, 1000, 600, 2100)
                { TypeMark = "F9", Colour = timber, Cost = 420m },
            new ComponentType("Bookcase - 900 x 1800", BuiltInCategory.Furniture, ComponentForm.Shelving, 900, 300, 1800)
                { TypeMark = "F8", Colour = timber, Cost = 210m },

            // The bedroom and the living room: a triple wardrobe, 600 deep for hanging; an armchair
            // with its seat at 450; a coffee table at 420, a little under the seat; a TV unit.
            new ComponentType("Wardrobe - 1500 x 600", BuiltInCategory.Furniture, ComponentForm.Wardrobe, 1500, 600, 2100)
                { TypeMark = "F10", Colour = timber, Cost = 560m },
            new ComponentType("Armchair", BuiltInCategory.Furniture, ComponentForm.Armchair, 850, 850, 950)
                { TypeMark = "F11", Colour = fabric, Cost = 420m },
            new ComponentType("Coffee Table - 1100 x 600", BuiltInCategory.Furniture, ComponentForm.CoffeeTable, 1100, 600, 420)
                { TypeMark = "F12", Colour = timber, Cost = 180m },
            new ComponentType("TV Unit - 1600", BuiltInCategory.Furniture, ComponentForm.TelevisionUnit, 1600, 450, 500)
                { TypeMark = "F13", Colour = timber, Cost = 280m },

            // A three seat sofa and a corner one, their seats at 450; a table for four - 1200 by
            // 800, as Approved Document M sets one out - and round ones for four and for six, on
            // pedestals; a bedside table, a chest of drawers and a sideboard; a single wardrobe.
            new ComponentType("Sofa - Three Seat", BuiltInCategory.Furniture, ComponentForm.Sofa, 2100, 900, 850)
                { TypeMark = "F24", Colour = fabric, Cost = 820m },
            new ComponentType("Sofa - Corner 2600 x 1700", BuiltInCategory.Furniture, ComponentForm.CornerSofa, 2600, 1700, 850)
                { TypeMark = "F25", Colour = fabric, Cost = 1250m },
            new ComponentType("Table - Dining 1200 x 800", BuiltInCategory.Furniture, ComponentForm.Table, 1200, 800, 750)
                { TypeMark = "F26", Colour = timber, Cost = 240m, Description = "Seats four" },
            new ComponentType("Table - Round 900", BuiltInCategory.Furniture, ComponentForm.RoundTable, 900, 900, 750)
                { TypeMark = "F27", Colour = timber, Cost = 220m, Description = "Seats two to four" },
            new ComponentType("Table - Round 1200", BuiltInCategory.Furniture, ComponentForm.RoundTable, 1200, 1200, 750)
                { TypeMark = "F28", Colour = timber, Cost = 340m, Description = "Seats four to six" },
            new ComponentType("Bedside Table", BuiltInCategory.Furniture, ComponentForm.Drawers, 400, 400, 550)
                { TypeMark = "F29", Colour = timber, Cost = 90m },
            new ComponentType("Chest of Drawers - 750", BuiltInCategory.Furniture, ComponentForm.Drawers, 750, 450, 800)
                { TypeMark = "F30", Colour = timber, Cost = 260m },
            new ComponentType("Sideboard - 1600", BuiltInCategory.Furniture, ComponentForm.Drawers, 1600, 450, 850)
                { TypeMark = "F31", Colour = timber, Cost = 420m },
            new ComponentType("Wardrobe - Single 600 x 600", BuiltInCategory.Furniture, ComponentForm.Wardrobe, 600, 600, 2100)
                { TypeMark = "F32", Colour = timber, Cost = 260m },

            new ComponentType("Counter - Kitchen 1800", BuiltInCategory.Casework, ComponentForm.Counter, 1800, 650, 900)
                { TypeMark = "C1", Colour = timber, Cost = 460m },
            new ComponentType("Base Unit - 600", BuiltInCategory.Casework, ComponentForm.Counter, 600, 600, 900)
                { TypeMark = "C2", Colour = timber, Cost = 180m },
            // A US kitchen's stock base cabinets, in inches: 24 in deep, the counter on them 36 in up, 24 and 36 in wide - a 600 unit is
            // 23 5/8 in, short of the 24 in of counter the NKBA asks beside a sink (round 153).
            new ComponentType("Base Cabinet - 24 in", BuiltInCategory.Casework, ComponentForm.Counter, 610, 610, 914)
                { TypeMark = "C8", Colour = timber, Cost = 190m },
            new ComponentType("Base Cabinet - 36 in", BuiltInCategory.Casework, ComponentForm.Counter, 914, 610, 914)
                { TypeMark = "C9", Colour = timber, Cost = 260m },
            // Wall units 720 high and 350 deep with their doors, their undersides 500 over the
            // worktop; a tall larder and a tall housing with the oven at eye level, their tops
            // with the wall units'; and an island, which stands where it is put.
            new ComponentType("Wall Unit - 600", BuiltInCategory.Casework, ComponentForm.WallUnit, 600, 350, 720)
            {
                TypeMark = "C3", Colour = timber, Cost = 160m,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1400
            },
            new ComponentType("Wall Unit - 1000", BuiltInCategory.Casework, ComponentForm.WallUnit, 1000, 350, 720)
            {
                TypeMark = "C4", Colour = timber, Cost = 220m,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1400
            },
            new ComponentType("Tall Unit - Larder 600", BuiltInCategory.Casework, ComponentForm.TallUnit, 600, 600, 2120)
                { TypeMark = "C5", Colour = timber, Cost = 420m },
            new ComponentType("Tall Unit - Oven Housing 600", BuiltInCategory.Casework, ComponentForm.OvenHousing, 600, 600, 2120)
                { TypeMark = "C6", Colour = timber, Cost = 1350m, Description = "Built-in oven and microwave at eye level" },
            new ComponentType("Island - 2400 x 1000", BuiltInCategory.Casework, ComponentForm.Counter, 2400, 1000, 900)
                { TypeMark = "C7", Colour = timber, Cost = 1600m, AgainstWall = false },

            // The kitchen's appliances at the sizes UK ones come in: 600 wide to take the place of
            // a 600 unit in a run, the dishwasher, washing machine and under-counter fridge under
            // the 900 worktop - its colour or material is the worktop's - and a fridge-freezer
            // standing tall at the end of the run.
            new ComponentType("Fridge Freezer - 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Fridge, 600, 650, 1850)
                { TypeMark = "A1", Colour = white, Cost = 450m },
            new ComponentType("Fridge Freezer - American 910", BuiltInCategory.SpecialtyEquipment, ComponentForm.Fridge, 910, 740, 1790)
                { TypeMark = "A2", Colour = stainless, Cost = 1100m },
            new ComponentType("Fridge - Under Counter 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Fridge, 600, 600, 900)
                { TypeMark = "A3", Colour = timber, Cost = 260m },
            new ComponentType("Oven and Hob - 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Cooker, 600, 600, 900)
                { TypeMark = "A4", Colour = timber, Cost = 650m },
            new ComponentType("Range Cooker - 1000", BuiltInCategory.SpecialtyEquipment, ComponentForm.Cooker, 1000, 600, 900)
                { TypeMark = "A5", Colour = enamel, Cost = 1200m },
            // Gas ones: a cooker on its bayonet - its hob's four burners, its oven and grill together - and the US's
            // freestanding range at the IRC's estimate for one (Table G2413.2), its dryer at its label's input.
            new ComponentType("Cooker - Gas 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Cooker, 600, 600, 900)
                { TypeMark = "A12", Colour = timber, Cost = 600m, GasInput = 11000, Description = "Its gross heat input, hob, oven and grill together, from its maker's data" },
            new ComponentType("Range - Gas 30 in", BuiltInCategory.SpecialtyEquipment, ComponentForm.Cooker, 762, 711, 914)
                { TypeMark = "A13", Colour = stainless, Cost = 900m, GasInput = 65_000 / Units.BtuPerHourPerWatt, Description = "65,000 Btu/h, the IRC's estimate for a freestanding range - its label's where known" },
            new ComponentType("Dishwasher - 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Dishwasher, 600, 600, 900)
                { TypeMark = "A6", Colour = timber, Cost = 380m, WaterPerUse = 0.77 },
            new ComponentType("Dishwasher - Slimline 450", BuiltInCategory.SpecialtyEquipment, ComponentForm.Dishwasher, 450, 600, 900)
                { TypeMark = "A7", Colour = timber, Cost = 330m, WaterPerUse = 0.87 },
            new ComponentType("Washing Machine - 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.WashingMachine, 600, 600, 900)
                { TypeMark = "A8", Colour = timber, Cost = 400m, WaterPerUse = 6.25 },
            new ComponentType("Tumble Dryer - 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.TumbleDryer, 600, 600, 900)
                { TypeMark = "A9", Colour = timber, Cost = 420m },
            new ComponentType("Dryer - Gas 27 in", BuiltInCategory.SpecialtyEquipment, ComponentForm.TumbleDryer, 686, 762, 991)
                { TypeMark = "A14", Colour = white, Cost = 750m, GasInput = 22_000 / Units.BtuPerHourPerWatt, Description = "22,000 Btu/h, from its label" },

            // Chimney cooker hoods over the hob, at least as wide as it as Approved Document F
            // asks, hung 700 over it - the middle of its 650 to 750 - by the wall they are fixed to.
            new ComponentType("Cooker Hood - Chimney 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.CookerHood, 600, 500, 850)
            {
                TypeMark = "A10", Colour = stainless, Cost = 280m, ExtractRate = 110,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1600
            },
            new ComponentType("Cooker Hood - Chimney 1000", BuiltInCategory.SpecialtyEquipment, ComponentForm.CookerHood, 1000, 500, 850)
            {
                TypeMark = "A11", Colour = stainless, Cost = 450m, ExtractRate = 170,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1600
            },

            new ComponentType("Basin - Pedestal", BuiltInCategory.PlumbingFixtures, ComponentForm.Basin, 550, 450, 850)
                { TypeMark = "P1", Colour = white, Cost = 190m, FlowRate = 6 },
            // Basins on the wall with their rims at 850, as a pedestal basin's is; a hand-rinse
            // basin for a cloakroom; WCs with their seats at 420, close coupled and wall hung.
            new ComponentType("Basin - Wall Hung", BuiltInCategory.PlumbingFixtures, ComponentForm.Basin, 550, 420, 300)
            {
                TypeMark = "P2", Colour = white, Cost = 210m, FlowRate = 6,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 550
            },
            new ComponentType("Basin - Hand Rinse 400", BuiltInCategory.PlumbingFixtures, ComponentForm.Basin, 400, 250, 250)
            {
                TypeMark = "P11", Colour = white, Cost = 120m, FlowRate = 4,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 600
            },
            new ComponentType("WC - Close Coupled", BuiltInCategory.PlumbingFixtures, ComponentForm.Toilet, 380, 680, 780)
                { TypeMark = "P3", Colour = white, Cost = 260m, FlushVolume = 6, PartFlushVolume = 4 },
            new ComponentType("WC - Wall Hung", BuiltInCategory.PlumbingFixtures, ComponentForm.WallHungToilet, 360, 540, 1000)
                { TypeMark = "P12", Colour = white, Cost = 420m, FlushVolume = 6, PartFlushVolume = 3, Description = "Concealed cistern in a frame in the wall" },
            // A urinal bowl, hung on the wall, for men's toilets; and hand-drying for a toilet's room: a dryer on its own circuit, or towels.
            new ComponentType("Urinal - Wall Hung Bowl", BuiltInCategory.PlumbingFixtures, ComponentForm.Urinal, 360, 340, 620)
            {
                TypeMark = "P19", Colour = white, Cost = 290m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 300, Description = "Its rim about 610 above the floor, flushed from a cistern or valve; a 40 trap"
            },
            // A wheelchair-accessible toilet's fittings (Approved Document M Volume 2 Diagrams 18 to 20): a WC with its seat at 480, a finger rinse
            // basin its rim at 730 by it, and the emergency assistance alarm's pull cord.
            new ComponentType("WC - Close Coupled, 480 Seat", BuiltInCategory.PlumbingFixtures, ComponentForm.Toilet, 380, 700, 820)
                { TypeMark = "P20", Colour = white, Cost = 340m, FlushVolume = 6, PartFlushVolume = 4, SeatHeight = 480, Description = "Its pan to BS EN 997, its seat 480 high for a wheelchair-accessible toilet; its flush on the transfer side" },
            new ComponentType("Basin - Finger Rinse 350", BuiltInCategory.PlumbingFixtures, ComponentForm.Basin, 350, 250, 250)
            {
                TypeMark = "P21", Colour = white, Cost = 140m, FlowRate = 4,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 480, Description = "Its rim at 730, reachable from the WC (Approved Document M Volume 2 Diagram 19)"
            },
            new ComponentType("Passenger Lift - 8 Person, Car 1100 x 1400", BuiltInCategory.GenericModels, ComponentForm.Lift, 1100, 1400, 2200)
            {
                TypeMark = "L1", Description = "The least car Approved Document M Volume 2 (3.34c, Diagram 11) asks: a wheelchair user and a companion", Cost = 38000m
            },
            new ComponentType("Passenger Lift - 17 Person, Car 2000 x 1400", BuiltInCategory.GenericModels, ComponentForm.Lift, 2000, 1400, 2200)
            {
                TypeMark = "L2", Description = "A car a wheelchair user can turn round in, with other passengers (Approved Document M Volume 2 3.29)", Cost = 52000m
            },
            // A hospital's escape lift (round 200): a bed passenger lift's car, a patient's bed in it with its equipment and attendants (HTM 05-02 3.50, Figure 9).
            new ComponentType("Bed Passenger Lift - Car 1800 x 2700, HTM 08-02", BuiltInCategory.GenericModels, ComponentForm.Lift, 1800, 2700, 2300)
            {
                TypeMark = "L5", Description = "An escape lift for a hospital: a car 1800 wide and 2700 deep takes a patient's bed, its equipment and attendants (HTM 05-02 3.49, 3.50, Figure 9; HTM 08-02)", Cost = 98000m
            },
            new ComponentType("Firefighting Lift - Car 1100 x 1400, BS EN 81-72", BuiltInCategory.GenericModels, ComponentForm.Lift, 1100, 1400, 2200)
            {
                TypeMark = "L4", Description = "A firefighting lift to BS EN 81-72 and BS EN 81-20, in a firefighting shaft (Approved Document B Volume 2 17.2, 17.11)", Cost = 85000m
            },
            new ComponentType("Lifting Platform - Enclosed, 1100 x 1400", BuiltInCategory.GenericModels, ComponentForm.LiftingPlatform, 1100, 1400, 2000)
            {
                TypeMark = "L3", Description = "A vertical lifting platform in its enclosure, for an accompanied wheelchair user (Approved Document M Volume 2 3.43g)", Cost = 21000m
            },
            // Audience seating, counters and a hearing loop in a building other than a dwelling (Approved Document M Volume 2 3.6, 4.12, 4.16, 4.36, round 108).
            new ComponentType("Seat - Auditorium, Tip-up 500", BuiltInCategory.Furniture, ComponentForm.AudienceSeat, 500, 600, 850)
                { TypeMark = "F34", Colour = new ColourRgb(0x8B, 0x2E, 0x3A), Cost = 240m, Description = "A fixed tip-up seat for a lecture theatre, cinema or auditorium" },
            new ComponentType("Wheelchair Space - 900 x 1400", BuiltInCategory.GenericModels, ComponentForm.WheelchairSpace, 900, 1400, 2)
                { TypeMark = "F35", Colour = new ColourRgb(0x2E, 0x5E, 0xAA), Cost = 40m, Description = "A permanent wheelchair space in audience seating, its floor level (Approved Document M Volume 2 4.12g, h)" },
            new ComponentType("Refuge - Wheelchair Space 900 x 1400", BuiltInCategory.GenericModels, ComponentForm.WheelchairSpace, 900, 1400, 2)
                { TypeMark = "F41", Colour = new ColourRgb(0x2E, 0x5E, 0xAA), Cost = 1800m, Description = "A refuge by an escape stair, its 'Refuge - keep clear' sign and its emergency voice communication outstation to BS 5839-9 (Approved Document B Volume 2 3.4 to 3.8)" },
            new ComponentType("Wheelchair Space - Removable Seats 900 x 1400", BuiltInCategory.GenericModels, ComponentForm.WheelchairSpace, 900, 1400, 2)
                { TypeMark = "F36", Colour = new ColourRgb(0x5E, 0x8E, 0xCA), Cost = 40m, Description = "A wheelchair space made by taking out seats (Approved Document M Volume 2 Table 3)" },
            new ComponentType("Reception Counter - 1800 at 1050", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 1800, 700, 1050)
                { TypeMark = "F37", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 1600m, Description = "A reception counter at a standing height" },
            new ComponentType("Reception Counter - Lowered 1500 at 760, Knee Recess", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 1500, 700, 760)
                { TypeMark = "F38", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 1400m, KneeRecess = 500, Description = "Its surface at 760, a knee recess 700 high and 500 deep under it (Approved Document M Volume 2 3.6d, e)" },
            new ComponentType("Bar Counter - 2400 at 1050", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 2400, 600, 1050)
                { TypeMark = "F39", Colour = new ColourRgb(0x6B, 0x4A, 0x32), Cost = 2600m, Description = "A bar or serving counter at a standing height" },
            new ComponentType("Bar Counter - Lowered 1200 at 850", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 1200, 600, 850)
                { TypeMark = "F40", Colour = new ColourRgb(0x6B, 0x4A, 0x32), Cost = 1500m, KneeRecess = 400, Description = "The part of a bar a wheelchair user can use, at 850 (Approved Document M Volume 2 4.16b)" },
            new ComponentType("Induction Loop - Room Amplifier", BuiltInCategory.ElectricalEquipment, ComponentForm.HearingLoop, 250, 80, 300)
            {
                TypeMark = "E17", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 650m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1200,
                Description = "An audio frequency induction loop's amplifier and its loop round the room, to BS EN 60118-4 (Approved Document M Volume 2 4.36b)"
            },
            new ComponentType("Lockers - Bank of 4, 2 Tier", BuiltInCategory.Furniture, ComponentForm.Locker, 1200, 450, 1800)
                { TypeMark = "F33", Colour = new ColourRgb(0x6E, 0x7B, 0x8B), Cost = 520m, AgainstWall = true, Description = "Steel lockers, four wide and two high, 300 x 450 x 900 each" },
            new ComponentType("Emergency Assistance Alarm - Pull Cord", BuiltInCategory.ElectricalEquipment, ComponentForm.AssistanceAlarm, 90, 50, 2300)
            {
                TypeMark = "E16", Colour = white, Cost = 260m, Load = 5, AgainstWall = true,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 0,
                Description = "A toilet alarm kit: the ceiling pull switch, its red cord with two bangles to 100 above the floor, the reset by the WC and the over-door light and sounder outside"
            },
            new ComponentType("Hand Dryer - Wall Mounted", BuiltInCategory.ElectricalEquipment, ComponentForm.HandDryer, 280, 180, 300)
            {
                TypeMark = "E14", Colour = white, Cost = 320m, Load = 1100, AgainstWall = true,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1000, Description = "A high-speed warm air dryer, 1.1 kW, on a fused spur"
            },
            new ComponentType("Paper Towel Dispenser", BuiltInCategory.SpecialtyEquipment, ComponentForm.HandDryer, 300, 120, 400)
            {
                TypeMark = "E15", Colour = white, Cost = 45m, AgainstWall = true,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },
            new ComponentType("Bath - 1700 x 700", BuiltInCategory.PlumbingFixtures, ComponentForm.Bath, 1700, 700, 550)
                { TypeMark = "P4", Colour = white, Cost = 340m, Capacity = 180 },
            new ComponentType("Bath - 1800 x 800", BuiltInCategory.PlumbingFixtures, ComponentForm.Bath, 1800, 800, 560)
                { TypeMark = "P13", Colour = white, Cost = 480m, Capacity = 230 },
            // Healthcare's assisted bathroom (round 208): a variable-height bath, 800 by 2400 with the space behind for its fittings, set in the
            // middle of the room for a hoist on one side and staff on the other (Health Building Note 00-02 2.18 to 2.20, Figure 9).
            new ComponentType("Bath - Assisted, Variable Height 2400 x 800", BuiltInCategory.PlumbingFixtures, ComponentForm.Bath, 2400, 800, 700)
            {
                TypeMark = "P25", Colour = white, Cost = 9800m, Capacity = 250,
                Description = "A height-adjustable bath for an assisted bathroom, reached from both sides, a hoist transferring to it: Health Building Note 00-02 2.18 to 2.26"
            },

            // The US's: a 60 x 30 in alcove tub, and a 36 in square shower at the federal 2.5 gpm.
            new ComponentType("Bathtub - 60 x 30 in", BuiltInCategory.PlumbingFixtures, ComponentForm.Bath, 1524, 762, 508)
                { TypeMark = "P17", Colour = white, Cost = 360m, Capacity = 160 },

            // Sinks set into the worktop of their unit: a bowl and drainer in a 1000 unit, a bowl in a 600.
            new ComponentType("Sink Unit - 1000", BuiltInCategory.PlumbingFixtures, ComponentForm.Sink, 1000, 600, 900)
                { TypeMark = "P5", Colour = timber, Cost = 320m, FlowRate = 8 },
            new ComponentType("Sink Unit - 600", BuiltInCategory.PlumbingFixtures, ComponentForm.Sink, 600, 600, 900)
                { TypeMark = "P6", Colour = timber, Cost = 240m, FlowRate = 8 },
            new ComponentType("Sink Base - 36 in", BuiltInCategory.PlumbingFixtures, ComponentForm.Sink, 914, 610, 914)
                { TypeMark = "P23", Colour = timber, Cost = 330m, FlowRate = 8 },

            // Showers on a low 45 tray, an enclosure's 8 mm glass 1900 high on it: a tray on its
            // own, a corner one, a sliding door across an alcove, and a walk-in's fixed panel.
            new ComponentType("Shower Tray - 900 x 900", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 900, 900, 45)
                { TypeMark = "P7", Colour = white, Cost = 180m, FlowRate = 9 },
            new ComponentType("Shower - 36 x 36 in", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 914, 914, 45)
                { TypeMark = "P18", Colour = white, Cost = 200m, FlowRate = 9.5 },
            new ComponentType("Shower Enclosure - Corner 900 x 900", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 900, 900, 1945)
                { TypeMark = "P8", Colour = white, Cost = 520m, FlowRate = 9, Enclosure = ShowerEnclosure.Corner },
            new ComponentType("Shower Enclosure - Alcove 1200 x 800", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 1200, 800, 1945)
                { TypeMark = "P9", Colour = white, Cost = 480m, FlowRate = 9, Enclosure = ShowerEnclosure.Alcove },
            new ComponentType("Walk-in Shower - 1400 x 900", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 1400, 900, 1945)
                { TypeMark = "P10", Colour = white, Cost = 560m, FlowRate = 9, Enclosure = ShowerEnclosure.WalkIn },

            // A level-access shower, its former flush with the floor: 1200 x 1200, as Approved
            // Document M asks of a wheelchair user's bathroom.
            new ComponentType("Shower - Level Access 1200 x 1200", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 1200, 1200, 10)
                { TypeMark = "P14", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 650m, FlowRate = 9, Description = "Wet-room former, laid to fall to its drain" },

            // An electric shower over a tray: fed from the cold main, heating its own water on a circuit of
            // its own - 9.5 kW gives about 4 litres a minute at a 35 K rise in winter.
            new ComponentType("Shower - Electric 9.5 kW", BuiltInCategory.PlumbingFixtures, ComponentForm.Shower, 900, 900, 1945)
                { TypeMark = "P15", Colour = white, Cost = 690m, FlowRate = 4, Load = 9500, Enclosure = ShowerEnclosure.Corner, Description = "Electric shower over a corner enclosure" },

            // A wall light with its middle at 1700, as lights are put up - 1.6 to 1.8 m - and LED
            // lamps in all of them, past the 75 lumens a watt Approved Document L asks for.
            new ComponentType("Wall Light - Outdoor, Dusk to Dawn", BuiltInCategory.LightingFixtures, ComponentForm.WallLight, 250, 120, 250)
            {
                TypeMark = "L1E", Colour = white, Cost = 95m, Efficacy = 90, Load = 9, Lumens = 800, AutoSwitched = true,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1675,
                Description = "Diffused bulkhead light for outside an entrance, switched by a photocell from dusk to dawn (Approved Document M 2.14c, 2.20c)"
            },
            new ComponentType("Wall Light", BuiltInCategory.LightingFixtures, ComponentForm.WallLight, 300, 140, 320)
            {
                TypeMark = "L1", Colour = white, Cost = 75m, Efficacy = 90, Load = 7, Lumens = 630,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1550
            },

            // Ceiling lights hang from the ceiling over where they are put; with no ceiling, their
            // top at 2400 - the height given is their underside's.
            new ComponentType("Ceiling Light - Flush", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 350, 350, 100)
            {
                TypeMark = "L2", Colour = white, Cost = 45m, Efficacy = 90, Load = 15, Lumens = 1350,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2300
            },
            new ComponentType("Ceiling Light - Pendant", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 400, 400, 700)
            {
                TypeMark = "L3", Colour = linen, Cost = 60m, Efficacy = 80, Load = 8, Lumens = 640,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1700
            },

            // A downlight as JCC's V50 (2023 data sheet): 7.5 W, 650 lumens at 4000 K, a 60° beam; and an
            // LED batten as Philips' CoreLine BN126C: 18 W, 2500 lumens.
            new ComponentType("Downlight - Recessed", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 90, 90, 60)
            {
                TypeMark = "L4", Colour = white, Cost = 25m, Efficacy = 87, Load = 7.5, Lumens = 650, Distribution = LightDistribution.Downlight,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340
            },
            new ComponentType("Batten - LED 1200", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 1200, 60, 60)
            {
                TypeMark = "L5", Colour = white, Cost = 40m, Efficacy = 139, Load = 18, Lumens = 2500,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340
            },

            // An operating theatre's lamp and its satellite on a ceiling pendant (round 217): a task light, its 160,000 lux at the wound not
            // counted in the room's general lighting - so no lumens given.
            new ComponentType("Operating Theatre Light - Twin Head Pendant, LED", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 700, 700, 1100)
            {
                TypeMark = "L8", Colour = white, Cost = 28000m, Load = 220,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 1900,
                Description = "An operating lamp and satellite lamp on a ceiling pendant, LED, 160,000 lux at the centre of its field; fed from the secondary supply through a dedicated "
                    + "battery inverter unit lasting 3 h at least, never the Medical IT system - Health Technical Memorandum 06-01 15.82, 15.95"
            },

            // Escape lighting (Approved Document B Volume 2 5.25 to 5.28): a self-contained, non-maintained LED emergency light, three hours off
            // its battery, to BS 5266-1 and BS EN 60598-2-22 - giving no light while the mains are on - and a maintained exit sign over a door out.
            new ComponentType("Emergency Light - Non-maintained LED 3 h", BuiltInCategory.LightingFixtures, ComponentForm.EmergencyLight, 300, 110, 50)
            {
                TypeMark = "L6", Colour = white, Cost = 85m, Load = 3,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2350,
                Description = "Self-contained, non-maintained, three hours: escape lighting by Approved Document B Volume 2 Table 5.1 and BS 5266-1"
            },
            new ComponentType("Exit Sign - Running Man, Maintained", BuiltInCategory.LightingFixtures, ComponentForm.ExitSign, 360, 30, 160)
            {
                TypeMark = "L7", Colour = new ColourRgb(0x00, 0x8A, 0x3E), Cost = 95m, Load = 3,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2200,
                Description = "A maintained exit sign over a door out, to BS ISO 3864-1 and BS 5499-4: Approved Document B Volume 2 5.28"
            },

            // Radiators on the wall, 150 off the floor on their valves - double panel double
            // convectors (type 22) at their BS EN 442 outputs, as Stelrad's Compact are tested - and
            // sockets and switches on it at the heights Approved Document M sets out - between 450
            // and 1200 above the floor.
            new ComponentType("Radiator - 600 x 1000", BuiltInCategory.MechanicalEquipment, ComponentForm.Radiator, 1000, 100, 650)
            {
                TypeMark = "M1", Colour = white, Cost = 120m, HeatOutput = 1732, HeatExponent = 1.33,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 100
            },
            new ComponentType("Radiator - 600 x 1600", BuiltInCategory.MechanicalEquipment, ComponentForm.Radiator, 1600, 100, 650)
            {
                TypeMark = "M2", Colour = white, Cost = 170m, HeatOutput = 2771, HeatExponent = 1.33,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 100
            },
            new ComponentType("Socket - Double", BuiltInCategory.ElectricalFixtures, ComponentForm.Socket, 146, 12, 86)
            {
                TypeMark = "E1", Colour = white, Cost = 18m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 450
            },
            new ComponentType("Socket - Double, Unswitched, Medical IT", BuiltInCategory.ElectricalFixtures, ComponentForm.Socket, 146, 12, 86)
            {
                TypeMark = "E1M", Colour = new ColourRgb(0x2E, 0x6F, 0xC0), Cost = 34m,
                Description = "A blue unswitched double socket, marked 'Medical Equipment Only', for a Medical IT system's circuit (Health Technical Memorandum 06-01 15.27)",
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 900
            },
            new ComponentType("Switch - One Gang", BuiltInCategory.LightingDevices, ComponentForm.Switch, 86, 12, 86)
            {
                TypeMark = "E2", Colour = white, Cost = 8m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1050
            },

            // A shaver supply unit, the one socket BS 7671 lets into a bathroom's zone 2; the
            // consumer unit, its switches at 1400 - Approved Document M's 1350 to 1450; a room
            // thermostat at 1100, in M4(2)'s 900 to 1200 for heating controls.
            new ComponentType("Shaver Socket", BuiltInCategory.ElectricalFixtures, ComponentForm.ShaverSocket, 146, 40, 86)
            {
                TypeMark = "E3", Colour = white, Cost = 45m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },
            new ComponentType("Consumer Unit - 12 Way", BuiltInCategory.ElectricalEquipment, ComponentForm.ConsumerUnit, 380, 120, 300)
            {
                TypeMark = "E4", Colour = white, Cost = 180m, Ways = 12, SupplyRating = 100, ExternalImpedance = 0.35, SurgeProtection = true,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1250,
                Description = "On a 100 A main fuse, TN-C-S (Ze 0.35 Ω at most, as the networks declare)"
            },

            // A US load center: a 200 A service, 40 spaces.
            new ComponentType("Load Center - 200 A 40 Space", BuiltInCategory.ElectricalEquipment, ComponentForm.ConsumerUnit, 360, 100, 1000)
            {
                TypeMark = "E5", Colour = new ColourRgb(0x9A, 0x9E, 0xA3), Cost = 320m, Ways = 40, SupplyRating = 200,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 900
            },

            // A US home's wiring devices on their 2¾ by 4½ in plates: a duplex receptacle 15 in up, the
            // ADA's lowest reach (308.2.1); a 20 A one 42 in up, over a kitchen's countertop on its
            // small-appliance circuit (NEC 210.11(C)(1)); a single-pole switch 42 in up, its top under
            // the 48 in the ADA reaches to.
            new ComponentType("Receptacle - Duplex 15 A", BuiltInCategory.ElectricalFixtures, ComponentForm.Socket, 70, 12, 114)
            {
                TypeMark = "E11", Colour = white, Cost = 4m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 381,
                Description = "NEMA 5-15R, tamper-resistant (NEC 406.12)"
            },
            new ComponentType("Receptacle - Duplex 20 A Countertop", BuiltInCategory.ElectricalFixtures, ComponentForm.Socket, 70, 12, 114)
            {
                TypeMark = "E12", Colour = white, Cost = 7m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1067,
                Description = "NEMA 5-20R, tamper-resistant (NEC 406.12)"
            },
            new ComponentType("Switch - Single Pole", BuiltInCategory.LightingDevices, ComponentForm.Switch, 70, 12, 114)
            {
                TypeMark = "E13", Colour = white, Cost = 3m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1067
            },

            // A US tank water heater: 50 gallons, electric, two 4500 W elements that never run
            // together, on its own 240 V circuit (NEC 422.13); 22 in across and 59 in high.
            new ComponentType("Water Heater - Electric 50 gal", BuiltInCategory.MechanicalEquipment, ComponentForm.HotWaterCylinder, 559, 559, 1499)
            {
                TypeMark = "M17", Colour = white, Cost = 650m, Load = 4500, AgainstWall = true,
                Description = "Two 4500 W elements, not together; 240 V"
            },
            // And a gas one of 50 gallons, its burner under the tank and its flue up through it to a Type B vent.
            new ComponentType("Water Heater - Gas 50 gal", BuiltInCategory.MechanicalEquipment, ComponentForm.HotWaterCylinder, 559, 559, 1524)
            {
                TypeMark = "M23", Colour = white, Cost = 900m, AgainstWall = true, Capacity = 50 * Units.LitresPerGallon, GasInput = 40_000 / Units.BtuPerHourPerWatt,
                Description = "40,000 Btu/h, from its label"
            },
            new ComponentType("Room Thermostat", BuiltInCategory.MechanicalEquipment, ComponentForm.Thermostat, 86, 25, 86)
            {
                TypeMark = "M3", Colour = white, Cost = 60m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },

            // A heated towel rail; extract fans within 400 of a 2400 ceiling, as Approved Document
            // F asks (1.20), at a bathroom's 15 l/s and a kitchen's 60 l/s.
            new ComponentType("Towel Rail - 500 x 1200", BuiltInCategory.MechanicalEquipment, ComponentForm.TowelRail, 500, 100, 1200)
            {
                TypeMark = "M4", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 140m, HeatOutput = 379, HeatExponent = 1.28,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 150
            },
            new ComponentType("Extract Fan - 100 (15 l/s)", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractFan, 150, 40, 150)
            {
                TypeMark = "M5", Colour = white, Cost = 55m, ExtractRate = 15,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2150
            },
            new ComponentType("Extract Fan - 150 (60 l/s)", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractFan, 190, 50, 190)
            {
                TypeMark = "M6", Colour = white, Cost = 95m, ExtractRate = 60,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2110
            },

            // The US's bath fans, rated at 0.25 in. w.c.: the IRC's 50 cfm, and 80 for a larger bathroom.
            new ComponentType("Exhaust Fan - Bath 50 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractFan, 200, 50, 200)
            {
                TypeMark = "M18", Colour = white, Cost = 60m, ExtractRate = 50 * Mep.Ventilation.LitresPerCfm,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2150
            },
            new ComponentType("Exhaust Fan - Bath 80 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractFan, 230, 50, 230)
            {
                TypeMark = "M19", Colour = white, Cost = 90m, ExtractRate = 80 * Mep.Ventilation.LitresPerCfm,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2130
            },

            // A gas combi boiler on the wall, its controls at 1150 or so.
            new ComponentType("Boiler - Gas Combi", BuiltInCategory.MechanicalEquipment, ComponentForm.Boiler, 440, 340, 700)
            {
                TypeMark = "M7", Colour = white, Cost = 1800m, HeatOutput = 24000, GasInput = 27400,
                Description = "24 kW heating and hot water; its gross heat input from its maker's data",
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },

            // Oil boilers, burning kerosene from a tank outside: a room-sealed condensing one on its balanced flue, and an open-flued one
            // in a utility room, wanting its air from outside (Approved Document J Section 4).
            new ComponentType("Boiler - Oil Combi, Room-Sealed", BuiltInCategory.MechanicalEquipment, ComponentForm.Boiler, 450, 600, 850)
            {
                TypeMark = "M25", Colour = white, Cost = 3200m, Fuel = ApplianceFuel.Oil, Flue = ApplianceFlue.RoomSealed, HeatOutput = 26000,
                Description = "26 kW heating and hot water, condensing, burning kerosene; its flue balanced through the wall",
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 0
            },
            new ComponentType("Boiler - Oil System, Open-Flued", BuiltInCategory.MechanicalEquipment, ComponentForm.Boiler, 450, 600, 850)
            {
                TypeMark = "M26", Colour = white, Cost = 2400m, Fuel = ApplianceFuel.Oil, Flue = ApplianceFlue.OpenFlued, HotWater = BoilerHotWater.Cylinder, HeatOutput = 21000,
                Description = "21 kW heating, a cylinder's hot water through its coil, burning kerosene; its flue up a chimney, its air through a vent from outside",
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 0
            },

            // A system boiler, which heats a cylinder's hot water through its coil rather than as it is drawn.
            new ComponentType("Boiler - Gas System", BuiltInCategory.MechanicalEquipment, ComponentForm.Boiler, 440, 340, 700)
            {
                TypeMark = "M8", Colour = white, Cost = 1600m, HotWater = BoilerHotWater.Cylinder, HeatOutput = 18000, GasInput = 20600,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },

            // A heat interface unit, where a flat takes its heat from the building's heat network: its plate heat exchanger heating the hot water as it
            // is drawn. Its standing loss as tested is to be given from its PCDB record - not given, SAP's default for one is taken (round 258).
            new ComponentType("Heat Interface Unit - Instantaneous Hot Water", BuiltInCategory.MechanicalEquipment, ComponentForm.HeatInterfaceUnit, 450, 220, 650)
            {
                TypeMark = "M39", Colour = white, Cost = 1400m, HeatOutput = 40000,
                Description = "40 kW to the hot water through a plate heat exchanger; its heat meter on its front",
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100
            },

            // Gas fires on their hearths against the chimney breast: an inset radiant convector fire, and the US's
            // direct vent fireplace at the IRC's estimate for one (Table G2413.2).
            new ComponentType("Gas Fire - Inset 600", BuiltInCategory.MechanicalEquipment, ComponentForm.GasFire, 760, 300, 650)
            {
                TypeMark = "M22", Colour = new ColourRgb(0x3A, 0x3C, 0x40), Cost = 850m, GasInput = 6000,
                Description = "A radiant convector fire, 4.2 kW; its gross heat input from its maker's data"
            },
            new ComponentType("Fireplace - Gas Direct Vent 36 in", BuiltInCategory.MechanicalEquipment, ComponentForm.GasFire, 1067, 457, 1016)
            {
                TypeMark = "M24", Colour = new ColourRgb(0x3A, 0x3C, 0x40), Cost = 2400m, GasInput = 40_000 / Units.BtuPerHourPerWatt,
                Description = "40,000 Btu/h, the IRC's estimate for a direct vent gas fireplace - its label's where known"
            },

            // What the systems run from: an unvented cylinder of 210 litres, the stop valve where the
            // main comes in, and the gas meter in its box on the outside wall.
            new ComponentType("Hot Water Cylinder - Unvented 210 l", BuiltInCategory.MechanicalEquipment, ComponentForm.HotWaterCylinder, 580, 580, 1480)
            {
                TypeMark = "M9", Colour = white, Cost = 1150m, AgainstWall = true, Capacity = 210, StandingLoss = 1.45,
                Description = "Its declared heat loss from its maker's data"
            },
            new ComponentType("Stop Valve - Incoming Main", BuiltInCategory.PlumbingFixtures, ComponentForm.StopValve, 100, 80, 150)
            {
                TypeMark = "P22", Colour = new ColourRgb(0xB8, 0x8A, 0x3C), Cost = 25m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 300
            },
            new ComponentType("Gas Meter Box - Surface", BuiltInCategory.MechanicalEquipment, ComponentForm.GasMeter, 470, 240, 540)
            {
                TypeMark = "M10", Colour = white, Cost = 150m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 500
            },

            // The drainage: access to the drains - Approved Document H's rodding eye, access fitting,
            // inspection chamber and manhole (Tables 11 and 12) - where the drains go, and an air
            // admittance valve to close a stack inside the building (BS EN 12380).
            new ComponentType("Rodding Eye - 100", BuiltInCategory.Drainage, ComponentForm.DrainAccess, 150, 150, 50)
                { TypeMark = "D1", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 85m, Access = DrainAccessKind.RoddingEye },
            new ComponentType("Access Fitting - 150 x 100", BuiltInCategory.Drainage, ComponentForm.DrainAccess, 150, 100, 50)
                { TypeMark = "D2", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 140m, Access = DrainAccessKind.AccessFitting },
            new ComponentType("Inspection Chamber - 450 Plastic", BuiltInCategory.Drainage, ComponentForm.DrainAccess, 450, 450, 60)
                { TypeMark = "D3", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 320m, Access = DrainAccessKind.InspectionChamber },
            new ComponentType("Manhole - 1200 x 675 Precast", BuiltInCategory.Drainage, ComponentForm.DrainAccess, 1200, 675, 80)
                { TypeMark = "D4", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 1450m, Access = DrainAccessKind.Manhole },
            new ComponentType("Outfall - Foul Sewer", BuiltInCategory.Drainage, ComponentForm.FoulOutfall, 600, 600, 60)
                { TypeMark = "D5", Colour = new ColourRgb(0x7A, 0x5A, 0x3E), Cost = 1200m, Description = "The connection to the public foul sewer" },
            new ComponentType("Pumping Station - Package 600 l", BuiltInCategory.Drainage, ComponentForm.PumpingStation, 900, 900, 1300)
                {
                    TypeMark = "D17", Colour = new ColourRgb(0x5A, 0x62, 0x6E), Cost = 3800m, Capacity = 600, Load = 1100,
                    Description = "A package pumping station to BS EN 12050-1: a 600 l receiving chamber and a pump lifting the foul water up a 50 mm rising main"
                },
            new ComponentType("Outfall - Surface Water Sewer", BuiltInCategory.Drainage, ComponentForm.SurfaceWaterOutfall, 600, 600, 60)
                { TypeMark = "D6", Colour = new ColourRgb(0x3E, 0x6E, 0x7A), Cost = 1200m, Description = "The connection to the public surface water sewer" },
            new ComponentType("Soakaway - 1 m Crate", BuiltInCategory.Drainage, ComponentForm.Soakaway, 1000, 1000, 60)
                { TypeMark = "D7", Colour = new ColourRgb(0x5E, 0x7A, 0x52), Cost = 650m, Description = "Geocellular crates wrapped in geotextile, for up to 100 m² of roof" },
            new ComponentType("Gully - Back Inlet, Trapped 100", BuiltInCategory.Drainage, ComponentForm.Gully, 300, 300, 40)
                { TypeMark = "D8", Colour = new ColourRgb(0x4A, 0x4E, 0x53), Cost = 95m, Description = "A trapped gully with a back inlet under its grating, for a rainwater pipe or a ground floor waste" },
            new ComponentType("Air Admittance Valve - 110", BuiltInCategory.PlumbingFixtures, ComponentForm.AirAdmittanceValve, 110, 110, 170)
                { TypeMark = "P16", Colour = new ColourRgb(0x9A, 0x9E, 0xA3), Cost = 35m, Airflow = 43.2, Description = "BS EN 12380, on top of a stack inside the building; its airflow as Polypipe's SPV110" },
            new ComponentType("Air Admittance Valve - 82", BuiltInCategory.PlumbingFixtures, ComponentForm.AirAdmittanceValve, 82, 82, 150)
                { TypeMark = "P33", Colour = new ColourRgb(0x9A, 0x9E, 0xA3), Cost = 32m, Airflow = 40.1, Description = "BS EN 12380, on top of a 75 stack or a 100 one's reduced vent; its airflow as Polypipe's SPV82" },
            new ComponentType("Air Admittance Valve - 50", BuiltInCategory.PlumbingFixtures, ComponentForm.AirAdmittanceValve, 56, 56, 90)
                { TypeMark = "P34", Colour = new ColourRgb(0x9A, 0x9E, 0xA3), Cost = 14m, Airflow = 9.5, Description = "BS EN 12380, on a branch ventilating pipe; its airflow as Polypipe's PVS50" },

            // The heating's other sources and emitters: an air source heat pump's unit outside on
            // its feet against the wall, and underfloor heating - 16 mm PE-RT pipe in a 45 mm screed
            // under a floor covering of 0.10 m²K/W, at 150 and 200 mm centres - giving what Grant's
            // Uflex tables give for each kelvin of mean water temperature over the room, up to their
            // limit at BS EN 1264's warmest floor.
            new ComponentType("Heat Pump - Air Source 7 kW", BuiltInCategory.MechanicalEquipment, ComponentForm.HeatPump, 1100, 450, 980)
            {
                TypeMark = "M11", Colour = new ColourRgb(0xE4, 0xE6, 0xE8), Cost = 5500m, HeatOutput = 7000, SpaceEfficiency = 320, WaterEfficiency = 240,
                Description = "Monobloc; its output at the design temperature and its seasonal efficiencies at a 45 °C flow, from its maker's data"
            },

            // The US's: a ducted air-source heat pump of 3 tons, cooling as well as heating.
            new ComponentType("Heat Pump - Air Source 3 ton", BuiltInCategory.MechanicalEquipment, ComponentForm.HeatPump, 900, 900, 950)
            {
                TypeMark = "M21", Colour = new ColourRgb(0xE4, 0xE6, 0xE8), Cost = 6500m,
                HeatOutput = 28_000 / Units.BtuPerHourPerWatt, CoolingOutput = 36_000 / Units.BtuPerHourPerWatt,
                Description = "Its heating at the winter design temperature and its total cooling at the summer one, from its maker's data"
            },
            // Cooling (round 243): an air-cooled chiller on the roof or in the yard, its chilled water out to fan coil units
            // in the ceiling void - one cooling only, one on four pipes heating too - and to chilled beams in the ceiling, a
            // passive one cooling by its coil alone and an active one blowing its primary air through its coil. Their cooling
            // at 6/12 °C water (14/17 °C for the beams) from their makers' data, and the chiller's SEER to BS EN 14825.
            new ComponentType("Chiller - Air-Cooled 100 kW", BuiltInCategory.MechanicalEquipment, ComponentForm.Chiller, 3000, 1150, 1900)
            {
                TypeMark = "M27", Colour = new ColourRgb(0xD8, 0xDA, 0xDC), Cost = 42000m, CoolingOutput = 100_000, Seer = 4.6, ChillerKind = ChillerKind.AirCooled,
                Description = "Scroll compressors; its cooling at 35 °C outside and its SEER (BS EN 14825) from its maker's data"
            },
            new ComponentType("Fan Coil Unit - Ceiling Void 3.0 kW", BuiltInCategory.MechanicalEquipment, ComponentForm.FanCoilUnit, 1000, 600, 270)
            {
                TypeMark = "M28", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 1100m, CoolingOutput = 3000, Airflow = 150, SpecificFanPower = 0.3,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2500,
                Description = "Two-pipe, cooling only; its total cooling at 6/12 °C water and 27 °C room air, its airflow and SFP at its middle speed, from its maker's data"
            },
            new ComponentType("Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe", BuiltInCategory.MechanicalEquipment, ComponentForm.FanCoilUnit, 1000, 600, 270)
            {
                TypeMark = "M29", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 1300m, CoolingOutput = 3000, HeatOutput = 2500, Airflow = 150, SpecificFanPower = 0.3,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2500,
                Description = "Four-pipe, a heating coil as well; its cooling at 6/12 °C water, its heating at 70/50 °C, its airflow and SFP at its middle speed, from its maker's data"
            },
            new ComponentType("Chilled Beam - Passive 1200, 400 W", BuiltInCategory.MechanicalEquipment, ComponentForm.ChilledBeam, 1200, 600, 300)
            {
                TypeMark = "M30", Colour = white, Cost = 650m, CoolingOutput = 400,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2380,
                Description = "Its cooling at 14/17 °C water and 25 °C room air, from its maker's data"
            },
            new ComponentType("Chilled Beam - Active 2400, 1200 W", BuiltInCategory.MechanicalEquipment, ComponentForm.ChilledBeam, 2400, 600, 220)
            {
                TypeMark = "M31", Colour = white, Cost = 1400m, CoolingOutput = 1200, Airflow = 30,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2380,
                Description = "Its cooling, the primary air's and the coil's together, at 14/17 °C water, 25 °C room air and 30 l/s of primary air, from its maker's data"
            },

            // The US's: a 30 ton air-cooled chiller and a fan coil unit rated in cfm.
            new ComponentType("Chiller - Air-Cooled 30 ton", BuiltInCategory.MechanicalEquipment, ComponentForm.Chiller, 3000, 1150, 1900)
            {
                TypeMark = "M32", Colour = new ColourRgb(0xD8, 0xDA, 0xDC), Cost = 52000m, CoolingOutput = 30 * 12_000 / Units.BtuPerHourPerWatt, ChillerKind = ChillerKind.AirCooled,
                Description = "Its cooling at AHRI 550/590 conditions from its maker's data"
            },
            new ComponentType("Fan Coil Unit - 400 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.FanCoilUnit, 1000, 600, 270)
            {
                TypeMark = "M33", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 1500m, CoolingOutput = 12_000 / Units.BtuPerHourPerWatt, Airflow = 400 * Mep.Ventilation.LitresPerCfm,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2500,
                Description = "Horizontal, concealed; its total cooling at 44/56 °F water and its airflow at its high speed, from its maker's data"
            },

            // Air handling (round 244): an air handling unit on the roof or in a plant room - supply and extract on one frame, a plate heat
            // exchanger between them, a heating and a cooling coil - its supply through VAV boxes in the ceiling void, one with a reheat coil,
            // to the diffusers, and the room air back to it through return grilles. Its airflow, external static pressure, SFP (BS EN 16798-3)
            // and coils from its maker's data; the boxes' most and least airflows and their loss at their most from theirs.
            new ComponentType("Air Handling Unit - 2.0 m³/s, Heat Recovery", BuiltInCategory.MechanicalEquipment, ComponentForm.AirHandlingUnit, 4500, 1800, 2000)
            {
                TypeMark = "M34", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 38000m, Airflow = 2000, AvailablePressure = 400, SpecificFanPower = 1.8, HeatRecovery = 0.75,
                HeatOutput = 30_000, CoolingOutput = 40_000,
                Description = "Supply and extract on one frame with a plate heat exchanger, 100% outdoor air; its airflow, external static pressure, SFP (BS EN 16798-3) and coils' duties from its maker's data"
            },
            new ComponentType("VAV Box - 200 l/s", BuiltInCategory.MechanicalEquipment, ComponentForm.VavBox, 400, 900, 300)
            {
                TypeMark = "M35", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 650m, Airflow = 200, MinimumAirflow = 60, PressureLoss = 50, RatedAirflow = 200,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2900,
                Description = "Pressure independent, its controller reading its airflow at its inlet; its most and least airflows and its loss at its most from its maker's data"
            },
            new ComponentType("VAV Box - 250 l/s, Reheat", BuiltInCategory.MechanicalEquipment, ComponentForm.VavBox, 450, 1000, 300)
            {
                TypeMark = "M36", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 980m, Airflow = 250, MinimumAirflow = 75, HeatOutput = 2500, PressureLoss = 60, RatedAirflow = 250,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2900,
                Description = "Pressure independent, with a hot water reheat coil; its airflows, its loss at its most and its coil's heating at 70/50 °C water from its maker's data"
            },
            new ComponentType("Return Air Grille - Square 600, 80 l/s", BuiltInCategory.AirTerminals, ComponentForm.ReturnTerminal, 600, 600, 300)
            {
                TypeMark = "RG1", Colour = new ColourRgb(0xF4, 0xF5, 0xF6), Cost = 150m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 15, RatedAirflow = 80, Description = "An egg-crate ceiling grille on its plenum box, drawing the room's air back to the air handling unit; its loss at 80 l/s from its maker's data"
            },

            // The US's: an air handler, a VAV box, a diffuser and a return grille in cfm.
            new ComponentType("Air Handler - 4000 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.AirHandlingUnit, 3600, 1500, 1600)
            {
                TypeMark = "M37", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 42000m, Airflow = 4000 * Mep.Ventilation.LitresPerCfm, AvailablePressure = 1.5 * Units.PascalsPerInchOfWater,
                HeatOutput = 120_000 / Units.BtuPerHourPerWatt, CoolingOutput = 10 * 12_000 / Units.BtuPerHourPerWatt, OutdoorAirShare = 0.2,
                Description = "Modular, a hot water and a chilled water coil, 20% outdoor air; its airflow, external static pressure and coils' duties from its maker's data"
            },
            new ComponentType("VAV Box - 400 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.VavBox, 400, 900, 300)
            {
                TypeMark = "M38", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 900m, Airflow = 400 * Mep.Ventilation.LitresPerCfm, MinimumAirflow = 120 * Mep.Ventilation.LitresPerCfm,
                PressureLoss = 0.3 * Units.PascalsPerInchOfWater, RatedAirflow = 400 * Mep.Ventilation.LitresPerCfm, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2900,
                Description = "Pressure independent; its most and least airflows and its loss at its most from its maker's data"
            },
            new ComponentType("Supply Diffuser - 24 x 24 in, 300 cfm", BuiltInCategory.AirTerminals, ComponentForm.SupplyTerminal, 610, 610, 60)
            {
                TypeMark = "SD3", Colour = new ColourRgb(0xF4, 0xF5, 0xF6), Cost = 160m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 0.08 * Units.PascalsPerInchOfWater, RatedAirflow = 300 * Mep.Ventilation.LitresPerCfm, Description = "A square louvered ceiling diffuser; its loss at 300 cfm from its maker's data"
            },
            new ComponentType("Return Grille - 24 x 24 in, 300 cfm", BuiltInCategory.AirTerminals, ComponentForm.ReturnTerminal, 610, 610, 300)
            {
                TypeMark = "RG2", Colour = new ColourRgb(0xF4, 0xF5, 0xF6), Cost = 170m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 0.05 * Units.PascalsPerInchOfWater, RatedAirflow = 300 * Mep.Ventilation.LitresPerCfm, Description = "An egg-crate ceiling return grille on its plenum box; its loss at 300 cfm from its maker's data"
            },
            new ComponentType("Underfloor Heating - 16 mm at 150 in Screed", BuiltInCategory.MechanicalEquipment, ComponentForm.UnderfloorHeating, 600, 600, 20)
            {
                TypeMark = "M12", Colour = new ColourRgb(0xE0, 0x6A, 0x4A), FloorOutput = 3.35, FloorOutputLimit = 98, PipeSpacing = 150,
                Description = "Floor covering 0.10 m²K/W (1 tog); heats the whole floor of the room it is in"
            },
            new ComponentType("Underfloor Heating - 16 mm at 200 in Screed", BuiltInCategory.MechanicalEquipment, ComponentForm.UnderfloorHeating, 600, 600, 20)
            {
                TypeMark = "M13", Colour = new ColourRgb(0xE0, 0x6A, 0x4A), FloorOutput = 3.05, FloorOutputLimit = 97, PipeSpacing = 200,
                Description = "Floor covering 0.10 m²K/W (1 tog); heats the whole floor of the room it is in"
            },

            // The ventilation: a heat recovery unit - its airflow, the pressure it has for its ducts and its
            // efficiency to set from its maker's data - the disc valves in the ceilings it supplies and
            // extracts through, and the grille on the outside wall its air comes in and goes out at.
            new ComponentType("Heat Recovery Unit - 75 l/s", BuiltInCategory.MechanicalEquipment, ComponentForm.HeatRecoveryUnit, 560, 300, 650)
            {
                TypeMark = "M14", Colour = new ColourRgb(0xE8, 0xEA, 0xEC), Cost = 2400m, Airflow = 75, AvailablePressure = 150, HeatRecovery = 0.9, SpecificFanPower = 0.75,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1500,
                Description = "Mechanical ventilation with heat recovery; its airflow, available pressure and efficiency from its maker's data"
            },
            new ComponentType("HRV - 150 cfm", BuiltInCategory.MechanicalEquipment, ComponentForm.HeatRecoveryUnit, 560, 400, 760)
            {
                TypeMark = "M20", Colour = new ColourRgb(0xE8, 0xEA, 0xEC), Cost = 2200m, Airflow = 150 * Mep.Ventilation.LitresPerCfm, AvailablePressure = 0.5 * Units.PascalsPerInchOfWater, HeatRecovery = 0.75,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1500,
                Description = "A heat recovery ventilator; its airflow, external static pressure and recovery efficiency from its maker's data"
            },
            new ComponentType("Supply Valve - 125", BuiltInCategory.AirTerminals, ComponentForm.SupplyTerminal, 165, 165, 60)
            {
                TypeMark = "V1", Colour = white, Cost = 18m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340,
                PressureLoss = 27, RatedAirflow = 20, Description = "Its pressure loss as Trox's Z-LVS 125 at its middle setting"
            },
            new ComponentType("Extract Valve - 125", BuiltInCategory.AirTerminals, ComponentForm.ExtractTerminal, 165, 165, 60)
            {
                TypeMark = "V2", Colour = white, Cost = 18m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340,
                PressureLoss = 23, RatedAirflow = 20, Description = "Its pressure loss as Trox's LVS 125 at its middle setting"
            },
            new ComponentType("Outside Terminal - 125", BuiltInCategory.AirTerminals, ComponentForm.OutsideTerminal, 180, 40, 180)
            {
                TypeMark = "V3", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 30m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2200
            },

            // Continuous mechanical extract: a central unit drawing from extract valves, or fans in the wet rooms
            // running all the time and boosting - and the background ventilators the air comes in by.
            new ComponentType("Extract Unit - Central MEV 60 l/s", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractUnit, 400, 250, 300)
            {
                TypeMark = "M15", Colour = new ColourRgb(0xE8, 0xEA, 0xEC), Cost = 900m, Airflow = 60, AvailablePressure = 100, SpecificFanPower = 0.4,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 1800,
                Description = "Continuous mechanical extract; its airflow and available pressure from its maker's data"
            },
            new ComponentType("Extract Fan - Continuous dMEV", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractFan, 160, 50, 160)
            {
                TypeMark = "M16", Colour = white, Cost = 140m, ExtractRate = 15, ContinuousRate = 8, SpecificFanPower = 0.15,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2150,
                Description = "Decentralised mechanical extract: running at its continuous rate, boosting to its extract rate"
            },
            new ComponentType("Background Ventilator - 5000 mm²", BuiltInCategory.AirTerminals, ComponentForm.BackgroundVentilator, 400, 40, 60)
            {
                TypeMark = "V4", Colour = white, Cost = 25m, VentArea = 5000, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2000
            },
            new ComponentType("Duct Smoke Detector", BuiltInCategory.FireAlarmDevices, ComponentForm.DuctSmokeDetector, 120, 120, 90)
            {
                TypeMark = "FA4", Colour = new ColourRgb(0xE8, 0x3A, 0x30), Cost = 160m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2550,
                Description = "BS EN 54-7, sampling the air in its duct, to close fire and smoke dampers"
            },

            // Alarms on the ceiling: smoke, heat - for a kitchen - and carbon monoxide.
            new ComponentType("Smoke Alarm", BuiltInCategory.FireAlarmDevices, ComponentForm.SmokeAlarm, 110, 110, 45)
            {
                TypeMark = "FA1", Colour = white, Cost = 35m,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2355
            },
            new ComponentType("Heat Alarm", BuiltInCategory.FireAlarmDevices, ComponentForm.HeatAlarm, 110, 110, 45)
            {
                TypeMark = "FA2", Colour = white, Cost = 35m,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2355
            },
            new ComponentType("Carbon Monoxide Alarm", BuiltInCategory.FireAlarmDevices, ComponentForm.CarbonMonoxideAlarm, 110, 110, 45)
            {
                TypeMark = "FA3", Colour = white, Cost = 30m,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2355
            },

            // A fire detection and alarm system for a building other than a dwelling, to BS 5839-1 (Approved Document B Volume 2 1.3 to 1.10):
            // call points on the walls, sounders and beacons, point detectors on the ceilings, and the panel they are wired back to.
            new ComponentType("Manual Call Point - BS EN 54-11 Type A", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmCallPoint, 90, 60, 90)
            {
                TypeMark = "FA5", Colour = new ColourRgb(0xD0, 0x22, 0x1C), Cost = 45m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1355,
                Description = "A manual call point, direct operation, to BS EN 54-11 Type A: pressed to raise the alarm (Approved Document B Volume 2 1.10)"
            },
            // A shop's and a shopping centre's fittings (round 171): shelving to stand in the aisles and against the walls, a checkout, a clothes
            // rail, a display table and a cash machine.
            new ComponentType("Shelving - Gondola 1250 x 900, 1800 High", BuiltInCategory.Furniture, ComponentForm.Shelving, 1250, 900, 1800)
            {
                TypeMark = "SH1", Colour = new ColourRgb(0xD8, 0xDA, 0xDC), Cost = 320m,
                Description = "A double-sided gondola shelving bay standing in a shop's aisles, 1800 high"
            },
            new ComponentType("Shelving - Wall Bay 1000 x 500, 2100 High", BuiltInCategory.Furniture, ComponentForm.Shelving, 1000, 500, 2100)
            {
                TypeMark = "SH2", Colour = new ColourRgb(0xD8, 0xDA, 0xDC), Cost = 240m, AgainstWall = true,
                Description = "A wall shelving bay in a shop, its back to the wall, 2100 high"
            },
            new ComponentType("Checkout - 1800 x 900", BuiltInCategory.Furniture, ComponentForm.Checkout, 1800, 900, 1250)
            {
                TypeMark = "CO1", Colour = new ColourRgb(0x9A, 0xA2, 0xAA), Cost = 2800m,
                Description = "A shop's checkout: a desk 900 high, a conveyor along its customer's side and the till's screen at the cashier's end"
            },
            new ComponentType("Clothes Rail - 1500 x 500", BuiltInCategory.Furniture, ComponentForm.ClothesRail, 1500, 500, 1600)
            {
                TypeMark = "CR1", Colour = new ColourRgb(0x6E, 0x74, 0x7A), Cost = 140m,
                Description = "A shop's clothes rail on two uprights, 1600 high, the clothes hung along it"
            },
            new ComponentType("Table - Display 1500 x 900", BuiltInCategory.Furniture, ComponentForm.Table, 1500, 900, 750)
            {
                TypeMark = "DT1", Colour = new ColourRgb(0xC9, 0xB0, 0x8E), Cost = 380m,
                Description = "A shop's display table, its goods laid out on it"
            },
            new ComponentType("Cash Machine - Through Wall", BuiltInCategory.SpecialtyEquipment, ComponentForm.CashMachine, 600, 750, 1700)
            {
                TypeMark = "ATM1", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 18000m, AgainstWall = true,
                Description = "A cash machine through a bank's, a shop's or a shopping centre's wall, its screen and keypad on its face"
            },
            // A restaurant's commercial kitchen and its dining room (round 172).
            new ComponentType("Commercial Range - 6 Burner, Oven 900 x 900", BuiltInCategory.SpecialtyEquipment, ComponentForm.Cooker, 900, 900, 900)
            {
                TypeMark = "K1", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 4200m, AgainstWall = true, Load = 0, Fuel = ApplianceFuel.Gas,
                Description = "A commercial gas range, six burners over its oven"
            },
            new ComponentType("Fryer - Twin Tank 800 x 900", BuiltInCategory.SpecialtyEquipment, ComponentForm.Fryer, 800, 900, 1100)
            {
                TypeMark = "K2", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 3600m, AgainstWall = true,
                Description = "A twin tank fryer, its oil wells in its top"
            },
            new ComponentType("Combination Oven - 10 Grid on Stand 930 x 800", BuiltInCategory.SpecialtyEquipment, ComponentForm.CombiOven, 930, 800, 1800)
            {
                TypeMark = "K3", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 11500m, AgainstWall = true,
                Description = "A ten grid combination oven on its stand"
            },
            new ComponentType("Prep Table - Stainless 1800 x 700", BuiltInCategory.SpecialtyEquipment, ComponentForm.PrepTable, 1800, 700, 900)
            {
                TypeMark = "K4", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 620m, AgainstWall = true,
                Description = "A stainless steel preparation table, a shelf under it"
            },
            new ComponentType("Sink - Stainless Double Bowl 1500 x 700", BuiltInCategory.PlumbingFixtures, ComponentForm.Sink, 1500, 700, 900)
            {
                TypeMark = "K5", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 950m, AgainstWall = true, FlowRate = 12,
                Description = "A commercial kitchen's double bowl sink on its stand, for washing food and pots"
            },
            new ComponentType("Dishwasher - Pass Through Hood 700 x 750", BuiltInCategory.SpecialtyEquipment, ComponentForm.Dishwasher, 700, 750, 1500)
            {
                TypeMark = "K6", Colour = new ColourRgb(0xB8, 0xBC, 0xC0), Cost = 5200m, AgainstWall = true, WaterPerUse = 1.25,
                Description = "A pass through hood dishwasher between the dirty and the clean tables"
            },
            new ComponentType("Extract Canopy - Wall 2400 x 1200", BuiltInCategory.MechanicalEquipment, ComponentForm.ExtractCanopy, 2400, 1200, 500)
            {
                TypeMark = "K7", Colour = new ColourRgb(0xC8, 0xCC, 0xD0), Cost = 3800m, AgainstWall = true, DefaultElevation = 2000,
                Description = "A wall canopy over the cooking line, its grease filters along its underside, 2000 up"
            },
            new ComponentType("Cold Room - Walk-in 2400 x 2400", BuiltInCategory.SpecialtyEquipment, ComponentForm.ColdRoom, 2400, 2400, 2400)
            {
                TypeMark = "K8", Colour = white, Cost = 8500m, AgainstWall = true,
                Description = "A walk-in cold room of insulated panels, its door on its face"
            },
            new ComponentType("Grease Separator - Below Ground NS 2", BuiltInCategory.Drainage, ComponentForm.GreaseSeparator, 1000, 1000, 30)
            {
                TypeMark = "GS1", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 6400m,
                Description = "A grease separator to BS EN 1825-1, below the ground on a commercial kitchen's drain, its lid at the surface (Approved Document H 2.21)"
            },
            new ComponentType("Grease Trap - Under Sink 40 l", BuiltInCategory.PlumbingFixtures, ComponentForm.GreaseSeparator, 600, 400, 350)
            {
                TypeMark = "GS2", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 780m,
                Description = "A grease trap under a commercial kitchen's sink, on its waste (Approved Document H 2.21)"
            },
            new ComponentType("Booth - Banquette 1200 x 1800", BuiltInCategory.Furniture, ComponentForm.Booth, 1200, 1800, 1100)
            {
                TypeMark = "BO1", Colour = new ColourRgb(0x8A, 0x3B, 0x2E), Cost = 1600m,
                Description = "A restaurant's booth: two high-backed benches facing each other across its table, seating four"
            },
            new ComponentType("Table - Bistro 700 x 700", BuiltInCategory.Furniture, ComponentForm.Table, 700, 700, 750)
            {
                TypeMark = "BT1", Colour = new ColourRgb(0x6B, 0x4A, 0x2E), Cost = 160m,
                Description = "A cafe's or restaurant's table for two"
            },
            // A school's (round 194): pupils' desks and chairs, a teacher's desk, an interactive whiteboard, a medical room's couch.
            new ComponentType("Pupil Desk - Double 1200 x 600", BuiltInCategory.Furniture, ComponentForm.Desk, 1200, 600, 640)
                { TypeMark = "SC1", Colour = new ColourRgb(0xD8, 0xCF, 0xBF), Cost = 140m, Description = "A classroom table for two pupils, at a junior pupil's height" },
            new ComponentType("Pupil Chair - 380 Seat", BuiltInCategory.Furniture, ComponentForm.Chair, 400, 450, 700)
                { TypeMark = "SC2", Colour = new ColourRgb(0x2E, 0x5E, 0xAA), Cost = 35m, Description = "A pupil's chair, its seat 380 high for a junior pupil" },
            new ComponentType("Teacher's Desk - 1400 x 700", BuiltInCategory.Furniture, ComponentForm.Desk, 1400, 700, 720)
                { TypeMark = "SC3", Colour = new ColourRgb(0xD8, 0xCF, 0xBF), Cost = 380m, Description = "The teacher's desk at the front of a classroom" },
            new ComponentType("Interactive Whiteboard - 1900 x 1200", BuiltInCategory.SpecialtyEquipment, ComponentForm.Box, 1900, 80, 1200)
            {
                TypeMark = "SC4", Colour = new ColourRgb(0xF4, 0xF4, 0xF2), Cost = 1900m, Load = 350, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 800,
                Description = "An interactive whiteboard on the teaching wall, its bottom edge 800 up, its projector over it"
            },
            new ComponentType("Medical Couch - 1850 x 600", BuiltInCategory.Furniture, ComponentForm.Box, 1850, 600, 750)
                { TypeMark = "SC5", Colour = new ColourRgb(0x3A, 0x6E, 0x8F), Cost = 420m, Description = "A couch for a medical room, to examine, treat and lie a sick or injured pupil down on (School Premises Regulations 5(1))" },

            // A hospital's (round 199): a patient's bed, as long as Firecode's Figure 9 draws one in an escape lift - its beds counted for 3.8, 3.9 and Table 2.
            new ComponentType("Hospital Bed - 1000 x 2370", BuiltInCategory.Furniture, ComponentForm.Bed, 1000, 2370, 1000)
                { TypeMark = "HB1", Colour = new ColourRgb(0xE4, 0xE8, 0xEC), Cost = 2400m, Description = "A patient's profiling bed on castors, 2370 long as Health Technical Memorandum 05-02's Figure 9 has it, moved with its patient in a fire (2.6)" },

            // Healthcare premises' air terminals (round 203): a four-way blow diffuser for an operating theatre's ceiling, one at the middle of each
            // quadrant (Health Technical Memorandum 03-01 8.37, 8.38), and an extract grille rated as the office's supply diffuser is.
            new ComponentType("Supply Diffuser - Four-Way Blow 600, 250 l/s, Theatre", BuiltInCategory.AirTerminals, ComponentForm.SupplyTerminal, 600, 600, 60)
            {
                TypeMark = "SD2", Colour = new ColourRgb(0xF4, 0xF5, 0xF6), Cost = 420m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 30, RatedAirflow = 250,
                Description = "A four-way blow ceiling diffuser giving an operating theatre a downward displacement, turbulent airflow: Health Technical Memorandum 03-01 8.37, 8.38"
            },
            new ComponentType("Extract Grille - Square 600, 80 l/s", BuiltInCategory.AirTerminals, ComponentForm.ExtractTerminal, 600, 600, 60)
            {
                TypeMark = "EG1", Colour = new ColourRgb(0xF4, 0xF5, 0xF6), Cost = 120m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 20, RatedAirflow = 80,
                Description = "A square ceiling extract grille, 80 l/s: a sluice's, a toilet's or an isolation room's extract (Health Technical Memorandum 03-01 Appendix 2)"
            },

            // A nursery's (round 207): a changing unit for children in nappies, with steps up so they can climb rather than be lifted (the early
            // years foundation stage's statutory framework 3.88).
            new ComponentType("Nappy Changing Unit - 1200 x 700, with Steps", BuiltInCategory.Furniture, ComponentForm.Box, 1200, 700, 900)
            {
                TypeMark = "EY1", Colour = new ColourRgb(0xE8, 0xE2, 0xD4), Cost = 1100m,
                Description = "A nappy changing unit with a wipe-clean mat, storage under and pull-out steps, for children in nappies: the early years foundation stage's statutory framework 3.88"
            },

            // Healthcare's dirty utilities and cleaners' rooms (round 210): a slop hopper and a macerator for body fluids, and a janitorial sink
            // with its own hopper (Health Building Note 00-09 3.72, 3.89).
            new ComponentType("Slop Hopper - Hospital Pattern 500 x 550", BuiltInCategory.PlumbingFixtures, ComponentForm.Box, 500, 550, 900)
            {
                TypeMark = "P26", Colour = new ColourRgb(0xFF, 0xFF, 0xFF), Cost = 950m, AgainstWall = true,
                Description = "A hospital pattern slop hopper with a flushing rim and a hinged grating, for emptying body fluids in a dirty utility: Health Building Note 00-09 3.72"
            },
            new ComponentType("Macerator - Pulp Disposal 450 x 600", BuiltInCategory.PlumbingFixtures, ComponentForm.Box, 450, 600, 1000)
            {
                TypeMark = "P27", Colour = new ColourRgb(0xE4, 0xE6, 0xE8), Cost = 3600m, AgainstWall = true,
                Description = "A macerator for single-use pulp bedpans, urinals and bowls, in a dirty utility: Health Building Note 00-09 3.70, 3.72"
            },
            new ComponentType("Janitorial Sink - Floor Standing 600 x 500", BuiltInCategory.PlumbingFixtures, ComponentForm.Box, 600, 500, 750)
            {
                TypeMark = "P28", Colour = new ColourRgb(0xFF, 0xFF, 0xFF), Cost = 680m, AgainstWall = true,
                Description = "A floor-standing janitorial sink with a bucket grating and a hopper, for a cleaners' room: Health Building Note 00-09 3.89"
            },

            // Healthcare's medical gas pipeline system (round 209): terminal units to BS 5682 and BS EN ISO 9170-1, their centres 1400 up (900 to
            // 1600, Health Technical Memorandum 02-01 Part A 3.21), an area valve service unit set 1150 to 1600 up (1 m to 1.8 m, 3.58) and its local
            // area alarm panel (3.66).
            new ComponentType("Medical Gas Terminal Unit - Oxygen", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 80, 60, 120)
            {
                TypeMark = "MG1", Colour = new ColourRgb(0xFF, 0xFF, 0xFF), Cost = 240m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1340,
                Description = "An oxygen terminal unit, white: Health Technical Memorandum 02-01 Part A Table 1, mounted 900 to 1600 above the floor (3.21)"
            },
            new ComponentType("Medical Gas Terminal Unit - Medical Air 400 kPa", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 80, 60, 120)
            {
                TypeMark = "MG2", Colour = new ColourRgb(0x20, 0x20, 0x20), Cost = 240m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1340,
                Description = "A medical air terminal unit at 400 kPa, black and white: Health Technical Memorandum 02-01 Part A Table 1, mounted 900 to 1600 above the floor (3.21)"
            },
            new ComponentType("Medical Gas Terminal Unit - Surgical Air 700 kPa", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 80, 60, 120)
            {
                TypeMark = "MG3", Colour = new ColourRgb(0x40, 0x40, 0x40), Cost = 240m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1340,
                Description = "A surgical air terminal unit at 700 kPa for operating theatres' tools: Health Technical Memorandum 02-01 Part A Table 1"
            },
            new ComponentType("Medical Gas Terminal Unit - Vacuum", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 80, 60, 120)
            {
                TypeMark = "MG4", Colour = new ColourRgb(0xF2, 0xE6, 0x3C), Cost = 240m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1340,
                Description = "A medical vacuum terminal unit, yellow: Health Technical Memorandum 02-01 Part A Table 1, mounted 900 to 1600 above the floor (3.21)"
            },
            new ComponentType("Medical Gas Terminal Unit - AGSS", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 80, 60, 120)
            {
                TypeMark = "MG5", Colour = new ColourRgb(0xB0, 0x60, 0xC0), Cost = 240m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1340,
                Description = "An anaesthetic gas scavenging terminal unit for anaesthetic rooms and operating theatres: Health Technical Memorandum 02-01 Part A 3.15, Table 1"
            },
            new ComponentType("Medical Gas Area Valve Service Unit - 4 Gas", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 600, 120, 450)
            {
                TypeMark = "MG6", Colour = new ColourRgb(0xE8, 0xE8, 0xE4), Cost = 1800m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1150,
                Description = "A set of area valve service units, one a gas, behind a glazed door, isolating a department's or bed group's terminal units: Health Technical Memorandum 02-01 Part A 3.58 to 3.68, Table 1"
            },
            new ComponentType("Medical Gas Area Alarm Panel", BuiltInCategory.MechanicalEquipment, ComponentForm.Box, 300, 60, 200)
            {
                TypeMark = "MG7", Colour = new ColourRgb(0xF4, 0xF4, 0xF2), Cost = 1400m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1500,
                Description = "A local alarm panel showing each gas's pipeline pressure by the area valve service units it watches: Health Technical Memorandum 02-01 Part A 3.66, Table 23"
            },

            // Healthcare's nurse call (round 216): the call system's points - a bed's call unit with the patient's handset, its staff emergency switch
            // and reset; a cardiac alarm switch; a staff emergency switch on its own; a reset unit by a door; a lamp over a door; and the staff base's
            // indicator panel (Health Technical Memorandum 08-03 chapters 9 and 10).
            new ComponentType("Nurse Call - Bedhead Unit, Patient Call, Staff Emergency and Reset", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 146, 40, 146)
            {
                TypeMark = "NC1", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 420m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300,
                Description = "A bed's nurse call unit: the patient's call by its handset, amber with a nurse symbol and a reassurance lamp; the staff emergency switch; and the reset with its lamp - Health Technical Memorandum 08-03 10.10 to 10.13, 10.23, 10.30 to 10.43"
            },
            new ComponentType("Nurse Call - Cardiac Alarm Switch", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 86, 40, 86)
            {
                TypeMark = "NC2", Colour = new ColourRgb(0x2E, 0x6F, 0xC0), Cost = 160m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300,
                Description = "A blue pull-on, push-off switch at the bed position marked 'Cardiac Pull', its call overriding every other and registered at a permanently staffed centre - Health Technical Memorandum 08-03 9.1 to 9.4"
            },
            new ComponentType("Nurse Call - Staff Emergency Switch", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 86, 40, 86)
            {
                TypeMark = "NC3", Colour = new ColourRgb(0xC8, 0x2A, 0x2A), Cost = 140m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300,
                Description = "A staff-to-staff emergency switch, for a treatment room or wherever staff may need help, its lamps flashing until it is returned - Health Technical Memorandum 08-03 10.23 to 10.28"
            },
            new ComponentType("Nurse Call - Reset Unit", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 86, 40, 86)
            {
                TypeMark = "NC4", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 95m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1200,
                Description = "A call reset unit with its lamp, by a patient's sanitary space's entrance door for staff to cancel the call as they come in - Health Technical Memorandum 08-03 3.17, 10.13, 10.18"
            },
            new ComponentType("Nurse Call - Overdoor Indicator", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 150, 60, 80)
            {
                TypeMark = "NC5", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 110m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2150,
                Description = "A lamp outside and above a room's door, lit steady for a call and flashing for an emergency, leading staff to it - Health Technical Memorandum 08-03 10.11, 10.14, 10.19"
            },
            new ComponentType("Nurse Call - Staff Base Indicator Panel", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 300, 50, 200)
            {
                TypeMark = "NC6", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 1600m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1500,
                Description = "The staff communications base's indicator and tones, showing each call's kind and room, its night volume never silent - Health Technical Memorandum 08-03 9.2, 10.11, 10.16, 10.21"
            },
            new ComponentType("Attack Alarm - Wall Push-Button", BuiltInCategory.ElectricalFixtures, ComponentForm.Box, 86, 40, 86)
            {
                TypeMark = "NC7", Colour = new ColourRgb(0x1E, 0x1E, 0x1E), Cost = 180m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300,
                Description = "A black intruder or personal-attack alarm push-button, supplementing staff's body-worn transmitters where more protection is needed, registering at a permanently staffed position - Health Technical Memorandum 08-03 9.5 to 9.19, Table 1"
            },

            // Healthcare premises' clinical rooms (round 206): the standard three-section couch of Health Building Note 00-03's consulting,
            // examination, treatment and recovery rooms (3.25, 6.8), counted as a recovery room's couches (5.8).
            new ComponentType("Examination Couch - Three-Section 1950 x 700", BuiltInCategory.Furniture, ComponentForm.Box, 1950, 700, 650)
            {
                TypeMark = "HC1", Colour = new ColourRgb(0x5B, 0x8F, 0xA8), Cost = 1650m,
                Description = "A height-adjustable three-section couch for a consulting, examination, treatment or recovery room, reached from both sides: Health Building Note 00-03 3.25, 3.47, 5.8, 6.8"
            },

            // A hospital's in-patient rooms (round 204): a clinical wash-hand basin, one in each single-bed room and two in a multi-bed room
            // (Health Building Note 04-01 4.33, 4.34).
            new ComponentType("Basin - Clinical Wash-Hand 500, No Plug or Overflow", BuiltInCategory.PlumbingFixtures, ComponentForm.Basin, 500, 400, 250)
            {
                TypeMark = "P24", Colour = new ColourRgb(0xFF, 0xFF, 0xFF), Cost = 340m, FlowRate = 6, Placement = ComponentPlacement.FaceBased, DefaultElevation = 600,
                Description = "A clinical wash-hand basin without a plug or an overflow, for staff at the bedside: one in each single-bed room, seen as they come and go, two in a multi-bed room (Health Building Note 04-01 4.33, 4.34)"
            },

            // Hospital pattern WCs (round 218): rimless wash-down pans, back-to-wall or wall-hung, their cisterns concealed, their seats 478 high
            // for adults - 550 long for ambulant users, 750 for wheelchair and assisted use as Approved Document M has it (Health Building Note
            // 00-10 Part C 2.63 to 2.65).
            new ComponentType("WC - Back to Wall, Hospital Pattern, Rimless 550", BuiltInCategory.PlumbingFixtures, ComponentForm.Toilet, 360, 550, 480)
            {
                TypeMark = "P30", Colour = white, Cost = 380m, FlushVolume = 6, PartFlushVolume = 4, SeatHeight = 478,
                Description = "A rimless wash-down pan back to the wall, its cistern and services concealed in the duct behind, its seat 478 high, no seat cover - for ambulant and semi-ambulant users (Health Building Note 00-10 Part C 2.63 to 2.65)"
            },
            new ComponentType("WC - Wall Hung, Hospital Pattern, Rimless 550", BuiltInCategory.PlumbingFixtures, ComponentForm.WallHungToilet, 360, 550, 1000)
            {
                TypeMark = "P31", Colour = white, Cost = 460m, FlushVolume = 6, PartFlushVolume = 4, SeatHeight = 478,
                Description = "A rimless wash-down pan hung on a frame tested to 400 kg (BS EN 997), its cistern concealed, its seat 478 high, no seat cover - for ambulant and semi-ambulant users (Health Building Note 00-10 Part C 2.63 to 2.65)"
            },
            new ComponentType("WC - Back to Wall, Hospital Pattern, Rimless 750, 480 Seat", BuiltInCategory.PlumbingFixtures, ComponentForm.Toilet, 380, 750, 480)
            {
                TypeMark = "P32", Colour = white, Cost = 520m, FlushVolume = 6, PartFlushVolume = 4, SeatHeight = 480,
                Description = "A rimless wash-down pan back to the wall projecting 750, its seat 480 high with a padded backrest, its cistern concealed - for wheelchair and assisted use (Health Building Note 00-10 Part C 2.63 to 2.65; Approved Document M Volume 2 Diagram 18)"
            },

            // An office's and a bank's (round 174): a workstation, a meeting table, a filing cabinet, a copier, a server rack, a supply diffuser
            // rated for an office's outdoor air, a safe, a queue barrier, and a bank's counters - at a standing height, and lowered with a knee recess.
            new ComponentType("Desk - Workstation 1600 x 800", BuiltInCategory.Furniture, ComponentForm.Desk, 1600, 800, 730)
            {
                TypeMark = "OF1", Colour = new ColourRgb(0xD8, 0xCF, 0xBF), Cost = 420m,
                Description = "An office workstation's desk, one person's place at work"
            },
            new ComponentType("Table - Meeting 3600 x 1200", BuiltInCategory.Furniture, ComponentForm.Table, 3600, 1200, 740)
            {
                TypeMark = "OF2", Colour = new ColourRgb(0x6B, 0x4A, 0x2E), Cost = 2100m,
                Description = "A meeting table for ten"
            },
            new ComponentType("Filing Cabinet - 4 Drawer 470 x 620", BuiltInCategory.Furniture, ComponentForm.Drawers, 470, 620, 1320)
            {
                TypeMark = "OF3", Colour = new ColourRgb(0x9A, 0xA2, 0xAA), Cost = 260m, AgainstWall = true,
                Description = "A four drawer filing cabinet"
            },
            new ComponentType("Copier - Multifunction 620 x 700", BuiltInCategory.SpecialtyEquipment, ComponentForm.Copier, 620, 700, 1200)
            {
                TypeMark = "OF4", Colour = new ColourRgb(0xE6, 0xE6, 0xE2), Cost = 3200m, AgainstWall = true, Load = 1500,
                Description = "A multifunction copier and printer"
            },
            new ComponentType("Server Rack - 42U 600 x 1000", BuiltInCategory.ElectricalEquipment, ComponentForm.ServerRack, 600, 1000, 2000)
            {
                TypeMark = "IT1", Colour = new ColourRgb(0x2C, 0x2F, 0x33), Cost = 1900m, AgainstWall = true, Load = 3000,
                Description = "A 42U server or comms rack in its cabinet, its perforated door on its face"
            },
            new ComponentType("Supply Diffuser - Square 600, 80 l/s", BuiltInCategory.AirTerminals, ComponentForm.SupplyTerminal, 600, 600, 60)
            {
                TypeMark = "SD1", Colour = white, Cost = 140m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2700,
                PressureLoss = 25, RatedAirflow = 80, Description = "A square ceiling diffuser supplying an office's outdoor air, 80 l/s (Approved Document F Volume 2 1.32)"
            },
            new ComponentType("Safe - Floor 600 x 600", BuiltInCategory.SpecialtyEquipment, ComponentForm.Safe, 600, 600, 900)
            {
                TypeMark = "BK1", Colour = new ColourRgb(0x4A, 0x4E, 0x54), Cost = 2400m, AgainstWall = true,
                Description = "A floor standing safe, bolted down"
            },
            new ComponentType("Queue Barrier - Post and Belt 2000", BuiltInCategory.Furniture, ComponentForm.QueueBarrier, 2000, 300, 1000)
            {
                TypeMark = "BK2", Colour = new ColourRgb(0x1E, 0x3A, 0x6E), Cost = 180m,
                Description = "A queue barrier: two posts and the belt between them"
            },
            new ComponentType("Bank Counter - Teller 2400 at 1050", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 2400, 800, 1050)
            {
                TypeMark = "BK3", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 3600m,
                Description = "A bank's teller counter at a standing height"
            },
            new ComponentType("Bank Counter - Lowered 1500 at 760, Knee Recess", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 1500, 800, 760)
            {
                TypeMark = "BK4", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 2800m, KneeRecess = 500,
                Description = "A bank's counter lowered to 760, a knee recess 500 deep under it (Approved Document M Volume 2 3.6d, e)"
            },
            // A gym's equipment (round 173): a treadmill, an exercise bike, a rowing machine, a weight bench with its rack and a dumbbell rack.
            new ComponentType("Treadmill - 900 x 2000", BuiltInCategory.Furniture, ComponentForm.Treadmill, 900, 2000, 1500)
            {
                TypeMark = "GY1", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 4500m,
                Description = "A gym's treadmill, its console at its front; leave 2 m clear behind it"
            },
            new ComponentType("Exercise Bike - 600 x 1200", BuiltInCategory.Furniture, ComponentForm.ExerciseBike, 600, 1200, 1300)
            {
                TypeMark = "GY2", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 1800m,
                Description = "A gym's exercise bike"
            },
            new ComponentType("Rowing Machine - 600 x 2400", BuiltInCategory.Furniture, ComponentForm.RowingMachine, 600, 2400, 600)
            {
                TypeMark = "GY3", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 1100m,
                Description = "A gym's rowing machine on its rail"
            },
            new ComponentType("Weight Bench and Rack - 1200 x 1800", BuiltInCategory.Furniture, ComponentForm.WeightBench, 1200, 1800, 1400)
            {
                TypeMark = "GY4", Colour = new ColourRgb(0x8A, 0x1E, 0x1E), Cost = 900m,
                Description = "A gym's weight bench, the rack for its bar at its head"
            },
            new ComponentType("Dumbbell Rack - 1500 x 600", BuiltInCategory.Furniture, ComponentForm.DumbbellRack, 1500, 600, 900)
            {
                TypeMark = "GY5", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 650m,
                Description = "A gym's dumbbell rack, its dumbbells on two shelves"
            },
            new ComponentType("Door Entry Panel - Audio and Video", BuiltInCategory.ElectricalFixtures, ComponentForm.DoorEntryPanel, 130, 35, 280)
            {
                TypeMark = "DE1", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 420m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 810,
                Description = "A door entry panel on the wall outside an entrance, its controls with their middle 950 above the ground and 300 from a projecting corner (Approved Document M 2.14k, 3.14n, 3.22k)"
            },
            new ComponentType("Door Entry Handset - Video", BuiltInCategory.ElectricalFixtures, ComponentForm.DoorEntryHandset, 120, 30, 200)
            {
                TypeMark = "DE2", Colour = white, Cost = 160m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 850,
                Description = "An entry phone inside a dwelling, answering the door entry panel and letting the door go, its middle 950 above the floor (Approved Document M 1.18a, 3.44b)"
            },
            new ComponentType("Fused Spur - Switched 13 A, Door Opener", BuiltInCategory.ElectricalFixtures, ComponentForm.FusedSpur, 86, 30, 86)
            {
                TypeMark = "E14", Colour = white, Cost = 22m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2150,
                Description = "A switched fused connection unit over a door's hinge side, for a powered door opener to be fitted (Approved Document M 3.22l)"
            },
            new ComponentType("Emergency Door Release - Green, BS 7273-4 Type A", BuiltInCategory.FireAlarmDevices, ComponentForm.DoorRelease, 90, 60, 90)
            {
                TypeMark = "FA11", Colour = new ColourRgb(0x1E, 0x8A, 0x3C), Cost = 55m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1200,
                Description = "A green emergency door release to BS 7273-4 Type A, beside a door with an electrically powered lock on the side people escaping come to it: pressed, the lock lets go (Approved Document B Volume 2 5.8)"
            },
            new ComponentType("Fire Alarm Sounder - BS EN 54-3", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmSounder, 110, 90, 110)
            {
                TypeMark = "FA6", Colour = new ColourRgb(0xD0, 0x22, 0x1C), Cost = 60m, SoundOutput = 100, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2300,
                Description = "A fire alarm sounder to BS EN 54-3, 100 dB(A) at 1 m, the warning heard throughout (Approved Document B Volume 2 1.2, 1.3)"
            },
            new ComponentType("Visual Alarm Beacon - BS EN 54-23", BuiltInCategory.FireAlarmDevices, ComponentForm.VisualAlarm, 110, 90, 110)
            {
                TypeMark = "FA7", Colour = new ColourRgb(0xD0, 0x22, 0x1C), Cost = 75m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2300,
                Description = "A visual alarm device to BS EN 54-23, for people with impaired hearing (Approved Document B Volume 2 1.15)"
            },
            new ComponentType("Smoke Detector - Optical, BS EN 54-7", BuiltInCategory.FireAlarmDevices, ComponentForm.SmokeDetector, 110, 110, 55)
            {
                TypeMark = "FA8", Colour = white, Cost = 55m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2345,
                Description = "An optical point smoke detector to BS EN 54-7 on its base, wired to the panel: automatic fire detection (Approved Document B Volume 2 1.3 to 1.6)"
            },
            new ComponentType("Heat Detector - BS EN 54-5", BuiltInCategory.FireAlarmDevices, ComponentForm.HeatDetector, 110, 110, 55)
            {
                TypeMark = "FA9", Colour = white, Cost = 50m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2345,
                Description = "A point heat detector to BS EN 54-5 on its base, wired to the panel - for a kitchen, where smoke or steam would set a smoke detector off"
            },
            new ComponentType("Fire Alarm Panel - BS EN 54-2", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmPanel, 420, 120, 340)
            {
                TypeMark = "FA10", Colour = new ColourRgb(0xB8, 0x1E, 0x1A), Cost = 1450m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300,
                Description = "Control and indicating equipment to BS EN 54-2 with its power supply to BS EN 54-4: the panel the call points, detectors and sounders are wired back to"
            },

            // Fire sprinklers: residential pendents hanging from a 2400 ceiling - their listing's coverage, flow and
            // K-factor as a typical K 4.9 one's, ordinary and intermediate temperature - and the valve set their
            // supply comes in by, its supply's pressure to set from the pump set's duty or the main's.
            new ComponentType("Sprinkler - Residential Pendent", BuiltInCategory.Sprinklers, ComponentForm.Sprinkler, 70, 70, 60)
            {
                TypeMark = "FS1", Colour = white, Cost = 45m, Coverage = 16 * Units.MillimetresPerFoot, FlowRate = 13 * Units.LitresPerGallon,
                KFactor = 4.9 * Mep.Sprinklers.KPerUsK, Temperature = 68,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340,
                Description = "K 4.9 (70.6 metric): 13 gpm (49 l/min) over 16 x 16 ft (4.9 x 4.9 m), 155 °F (68 °C) - its listing's"
            },
            new ComponentType("Sprinkler - Residential Pendent, Intermediate", BuiltInCategory.Sprinklers, ComponentForm.Sprinkler, 70, 70, 60)
            {
                TypeMark = "FS2", Colour = white, Cost = 48m, Coverage = 16 * Units.MillimetresPerFoot, FlowRate = 13 * Units.LitresPerGallon,
                KFactor = 4.9 * Mep.Sprinklers.KPerUsK, Temperature = 79,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340,
                Description = "K 4.9 (70.6 metric): 13 gpm (49 l/min) over 16 x 16 ft (4.9 x 4.9 m), 175 °F (79 °C), for by heat - its listing's"
            },
            new ComponentType("Sprinkler Valve Set - 1 in", BuiltInCategory.Sprinklers, ComponentForm.SprinklerValve, 300, 150, 450)
            {
                TypeMark = "FS3", Colour = new ColourRgb(0xC0, 0x2A, 0x2A), Cost = 650m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 300,
                Description = "Stop valve, check valve, flow switch and test and drain valve where the sprinklers' supply comes in"
            },

            // Heating oil tanks standing outside on their bases: bunded - a tank in a tank holding 110% of it - and single-skinned.
            new ComponentType("Oil Tank - Bunded 1225 l", BuiltInCategory.MechanicalEquipment, ComponentForm.OilTank, 1850, 1150, 1550)
            {
                TypeMark = "OT1", Colour = new ColourRgb(0x2E, 0x5E, 0x3A), Cost = 1450m, Capacity = 1225, Bunded = true,
                Description = "A bunded polyethylene tank of 1225 l to OFS T100, its outer skin holding 110% of it"
            },
            new ComponentType("Oil Tank - Bunded 2500 l", BuiltInCategory.MechanicalEquipment, ComponentForm.OilTank, 2500, 1500, 1800)
            {
                TypeMark = "OT2", Colour = new ColourRgb(0x2E, 0x5E, 0x3A), Cost = 2300m, Capacity = 2500, Bunded = true,
                Description = "A bunded polyethylene tank of 2500 l to OFS T100, its outer skin holding 110% of it"
            },
            new ComponentType("Oil Tank - Single Skin 2700 l", BuiltInCategory.MechanicalEquipment, ComponentForm.OilTank, 2500, 1500, 1900)
            {
                TypeMark = "OT3", Colour = new ColourRgb(0x2E, 0x5E, 0x3A), Cost = 1100m, Capacity = 2700,
                Description = "A single-skinned tank of 2700 l, with no bund of its own"
            },

            // LPG: tanks standing in the open air, of a quarter and of 1.1 tonnes, and a pair of 47 kg cylinders chained to a wall.
            new ComponentType("LPG Tank - 0.25 t", BuiltInCategory.MechanicalEquipment, ComponentForm.LpgTank, 1600, 800, 1050)
            {
                TypeMark = "LP1", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 0m, Capacity = 250,
                Description = "A tank holding 0.25 tonnes of LPG, its pressure relief valve on top"
            },
            new ComponentType("LPG Tank - 1.1 t", BuiltInCategory.MechanicalEquipment, ComponentForm.LpgTank, 3100, 1100, 1400)
            {
                TypeMark = "LP2", Colour = new ColourRgb(0xF2, 0xF2, 0xF0), Cost = 0m, Capacity = 1100,
                Description = "A tank holding 1.1 tonnes of LPG, its pressure relief valve on top"
            },
            new ComponentType("LPG Cylinders - 2 x 47 kg", BuiltInCategory.MechanicalEquipment, ComponentForm.LpgCylinders, 820, 400, 1300)
            {
                TypeMark = "LP3", Colour = new ColourRgb(0xB8, 0x2A, 0x2A), Cost = 120m, Capacity = 94,
                Description = "Two 47 kg propane cylinders upright, chained to a wall, their valves on top"
            },

            // A basement's smoke outlets (Approved Document B Section 16, Diagram 16.1): a louvred grille at high level in the outside wall,
            // up a shaft to a stallboard, and a pavement light over a shaft in the basement's ceiling that can be broken out.
            new ComponentType("Smoke Outlet - Stallboard Grille 1200 x 450", BuiltInCategory.AirTerminals, ComponentForm.SmokeOutlet, 1200, 150, 450)
            {
                TypeMark = "SO1", Colour = new ColourRgb(0x5A, 0x5A, 0x5A), Cost = 650m, Capacity = 0.4,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 2000,
                Description = "A class A1 louvred grille at high level in the outside wall, up a fire-resisting shaft to a stallboard; 0.40 m² clear"
            },
            new ComponentType("Smoke Outlet - Pavement Light 900 x 900", BuiltInCategory.AirTerminals, ComponentForm.SmokeOutlet, 900, 900, 150)
            {
                TypeMark = "SO2", Colour = new ColourRgb(0x9A, 0xB8, 0xC8), Cost = 1200m, Capacity = 0.6,
                Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2400,
                Description = "A pavement light over a fire-resisting shaft in the basement's ceiling, broken out or opened by the fire and rescue service; 0.60 m² clear"
            },

            // Electric vehicle charging (Approved Document S): 7.4 kW Mode 3 charge points with a universal socket - on a wall, and on a
            // pedestal with one outlet or two between two spaces - and the labelled end of cable routes for one to be put later.
            new ComponentType("EV Charge Point - 7.4 kW Wall", BuiltInCategory.ElectricalEquipment, ComponentForm.EvChargePoint, 250, 120, 400)
            {
                TypeMark = "EV1", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 950m, Load = 7400, Outlets = 1,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 900,
                Description = "A 7.4 kW Mode 3 charge point to BS EN IEC 61851-1 on a wall, a universal socket and a charging status light, on a dedicated 32 A circuit"
            },
            new ComponentType("EV Charge Point - 7.4 kW Pedestal", BuiltInCategory.ElectricalEquipment, ComponentForm.EvChargePoint, 300, 300, 1300)
            {
                TypeMark = "EV2", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 1500m, Load = 7400, Outlets = 1,
                Description = "A 7.4 kW Mode 3 charge point on a pedestal at a parking space, a universal socket and a charging status light"
            },
            new ComponentType("EV Charge Point - 2 x 7.4 kW Pedestal", BuiltInCategory.ElectricalEquipment, ComponentForm.EvChargePoint, 400, 300, 1300)
            {
                TypeMark = "EV3", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 2400m, Load = 14800, Outlets = 2,
                Description = "Two 7.4 kW Mode 3 outlets on one pedestal between two parking spaces, charging both at once (Approved Document S 6.6)"
            },
            new ComponentType("EV Future Connection Location", BuiltInCategory.ElectricalEquipment, ComponentForm.EvFutureConnection, 300, 300, 100)
            {
                TypeMark = "EVF1", Colour = new ColourRgb(0x6A, 0x6E, 0x74), Cost = 180m, Outlets = 1,
                Description = "The labelled end of a duct with a drawstring from the metered supply, room left for a charge point to be put later (Approved Document S 6.7 to 6.12)"
            },
            new ComponentType("EV Future Connection Location - 2 Spaces", BuiltInCategory.ElectricalEquipment, ComponentForm.EvFutureConnection, 300, 300, 100)
            {
                TypeMark = "EVF2", Colour = new ColourRgb(0x6A, 0x6E, 0x74), Cost = 240m, Outlets = 2,
                Description = "A future connection location between two parking spaces, its cable routes enough for a twin charge point (Approved Document S 6.5)"
            },

            // Broadband (round 126): a network termination point inside each home, and the access point the operator's cable comes in at (Approved Document R).
            new ComponentType("Network Termination Point - Fibre", BuiltInCategory.ElectricalEquipment, ComponentForm.NetworkTerminationPoint, 200, 60, 250)
            {
                TypeMark = "NT1", Colour = new ColourRgb(0xF2, 0xF2, 0xEE), Cost = 90m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 450,
                Description = "An optical network terminal on the wall, a socket beside it, fed by a duct from the access point - the network termination point Approved Document R asks in each new home (RA1, 2.6, 2.7)"
            },
            new ComponentType("Comms Access Point - External Box", BuiltInCategory.ElectricalEquipment, ComponentForm.CommsAccessPoint, 300, 100, 300)
            {
                TypeMark = "AP1", Colour = new ColourRgb(0x3C, 0x40, 0x46), Cost = 140m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 450,
                Description = "A box on the outside wall where the operator's duct comes in, a through-wall duct sloping down to the outside to the network termination point (Approved Document R Diagram 5, 1.24)"
            },
            new ComponentType("Common Access Point - Comms Cabinet", BuiltInCategory.ElectricalEquipment, ComponentForm.CommsAccessPoint, 600, 400, 800)
            {
                TypeMark = "AP2", Colour = new ColourRgb(0x3C, 0x40, 0x46), Cost = 950m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 300,
                Description = "A wall cabinet in the common parts of a block of flats, ducts or trays in a riser from it to each flat - the common access point Approved Document R asks (RA1(2), Diagram 6)"
            },

            // A dry fire main for a block of flats: its inlet in a box on the face of the building, and an outlet - a landing valve - on
            // each storey of the protected stair (Approved Document B 13.5, 14.3, 14.4; BS 9990).
            new ComponentType("Fire Main Inlet - Dry, 2 Way", BuiltInCategory.Sprinklers, ComponentForm.FireMainInlet, 610, 330, 460)
            {
                TypeMark = "FM1", Colour = new ColourRgb(0xC0, 0x2A, 0x2A), Cost = 850m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 450,
                Description = "A dry fire main's two-way inlet in its box on the face of the building, a pumping appliance's hoses connected to it"
            },
            // A fire hydrant on the main in the road or the site: an underground hydrant to BS 750 under its cover, its plate to BS 3251 by it -
            // put in as Existing where it is the public one nearest, New where it is the building's own (Approved Document B Volume 2 16.8 to 16.10).
            new ComponentType("Fire Hydrant - Underground, BS 750", BuiltInCategory.Sprinklers, ComponentForm.FireHydrant, 430, 280, 60)
            {
                TypeMark = "FM3", Colour = new ColourRgb(0xE8, 0xC2, 0x1A), Cost = 1800m,
                Placement = ComponentPlacement.WorkPlaneBased,
                Description = "An underground fire hydrant under its cover, its BS 3251 indicator plate by it: Approved Document B Volume 2 16.8 to 16.10"
            },
            new ComponentType("Fire Main Outlet - Landing Valve", BuiltInCategory.Sprinklers, ComponentForm.FireMainOutlet, 250, 250, 350)
            {
                TypeMark = "FM2", Colour = new ColourRgb(0xC0, 0x2A, 0x2A), Cost = 420m,
                Placement = ComponentPlacement.FaceBased, DefaultElevation = 750,
                Description = "A fire main's landing valve in the protected stair, the fire and rescue service's hose taken from it to the flats"
            },

            // The US's equivalents of the specialist types made to England's rules (2026-12-04 audit): elevators, platform lifts, wheelchair spaces and
            // counters by the 2010 ADA Standards; an NFPA 72 fire alarm's devices by their UL listings; Level 2 chargers (NEC 625); grease interceptors;
            // UL 924 exit signs and emergency lights; the fiber network interface; a dry-barrel hydrant. Offered to US projects only.
            new ComponentType("Elevator - Car 80 x 51 in, Door 42 in Centered", BuiltInCategory.GenericModels, ComponentForm.Lift, 2030, 1295, 2200)
                { TypeMark = "US-EL1", Cost = 68000m, Description = "An elevator car 80 in side to side and 51 in to its front return, its door centered and 42 in clear: the first row of the 2010 ADA Standards' Table 407.4.1" },
            new ComponentType("Elevator - Car 68 x 51 in, Door 36 in Side", BuiltInCategory.GenericModels, ComponentForm.Lift, 1725, 1295, 2200)
                { TypeMark = "US-EL2", Cost = 62000m, Description = "An elevator car 68 in side to side and 51 in to its front return, its door to one side and 36 in clear (ADA Table 407.4.1)" },
            new ComponentType("Elevator - Car 60 x 60 in, Door 36 in", BuiltInCategory.GenericModels, ComponentForm.Lift, 1525, 1525, 2200)
                { TypeMark = "US-EL3", Cost = 60000m, Description = "An elevator car 60 in square, its door 36 in clear: the last row of ADA Table 407.4.1, a wheelchair turning in it with the door closed" },
            new ComponentType("Platform Lift - Enclosed 36 x 60 in", BuiltInCategory.GenericModels, ComponentForm.LiftingPlatform, 915, 1525, 2000)
                { TypeMark = "US-EL4", Cost = 26000m, Description = "A vertical platform lift in its enclosure, its platform clear of 30 by 48 in for a wheelchair (ADA 410.3, 305.3), its end doors 32 in clear (410.6)" },
            new ComponentType("Wheelchair Space - 36 x 48 in", BuiltInCategory.GenericModels, ComponentForm.WheelchairSpace, 915, 1220, 2)
                { TypeMark = "US-F35", Colour = new ColourRgb(0x2E, 0x5E, 0xAA), Cost = 40m, Description = "A wheelchair space in assembly seating, entered from the front or rear: 36 in wide and 48 in deep at least (ADA 802.1.2, 802.1.3)" },
            new ComponentType("Wheelchair Space - Side Entry 36 x 60 in", BuiltInCategory.GenericModels, ComponentForm.WheelchairSpace, 915, 1525, 2)
                { TypeMark = "US-F36", Colour = new ColourRgb(0x2E, 0x5E, 0xAA), Cost = 40m, Description = "A wheelchair space entered only from the side: 60 in deep at least (ADA 802.1.3)" },
            new ComponentType("Service Counter - 36 in Long at 36 in", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 915, 610, 915)
                { TypeMark = "US-F38", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 1200m, Description = "The lowered part of a sales or service counter: 36 in long and 36 in high at most, for a parallel approach (ADA 904.4.1)" },
            new ComponentType("Check-out Counter - 38 in", BuiltInCategory.Furniture, ComponentForm.ServiceCounter, 1830, 760, 965)
                { TypeMark = "US-F40", Colour = new ColourRgb(0xC9, 0xB8, 0x9A), Cost = 2400m, Description = "A check-out counter, its surface 38 in high at most, its edge protection 2 in over it at most (ADA 904.3.2)" },
            new ComponentType("Assistive Listening - Induction Loop Driver", BuiltInCategory.ElectricalEquipment, ComponentForm.HearingLoop, 250, 80, 300)
                { TypeMark = "US-E17", Colour = new ColourRgb(0x3A, 0x3E, 0x44), Cost = 900m, AgainstWall = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1200, Description = "An assistive listening system's induction loop driver and its loop round the room, with its receivers - an assembly area's by ADA 219.3 and Table 219.3" },
            new ComponentType("Fire Alarm Control Unit - UL 864", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmPanel, 420, 120, 500)
                { TypeMark = "US-FA10", Colour = new ColourRgb(0xB8, 0x1E, 0x1A), Cost = 2600m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1300, Description = "A fire alarm control unit listed to UL 864, with its power supplies: the panel the pull stations, detectors and notification appliances of an NFPA 72 system are wired back to" },
            new ComponentType("Manual Pull Station - Double Action, UL 38", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmCallPoint, 90, 60, 130)
                { TypeMark = "US-FA5", Colour = new ColourRgb(0xD0, 0x22, 0x1C), Cost = 90m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 1100, Description = "A double-action manual pull station listed to UL 38, its handle within reach - 48 in at most over the floor (ADA 309.3, 308.2.1)" },
            new ComponentType("Horn/Strobe - Wall, 75 cd", BuiltInCategory.FireAlarmDevices, ComponentForm.FireAlarmSounder, 120, 60, 140)
                { TypeMark = "US-FA6", Colour = new ColourRgb(0xD0, 0x22, 0x1C), Cost = 110m, Candela = 75, SoundOutput = 88 + AlarmSound.TenFeet, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2100, Description = "A wall horn listed to UL 464, 88 dBA at 10 ft, and strobe listed to UL 1971 at 75 candela: the alarm heard and seen" },
            new ComponentType("Strobe - Ceiling, 110 cd", BuiltInCategory.FireAlarmDevices, ComponentForm.VisualAlarm, 150, 150, 60)
                { TypeMark = "US-FA7", Colour = white, Cost = 95m, Candela = 110, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2340, Description = "A ceiling strobe listed to UL 1971 at 110 candela, for people who cannot hear the horns" },
            new ComponentType("Smoke Detector - Photoelectric, UL 268", BuiltInCategory.FireAlarmDevices, ComponentForm.SmokeDetector, 130, 130, 55)
                { TypeMark = "US-FA8", Colour = white, Cost = 70m, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2345, Description = "A photoelectric system smoke detector listed to UL 268 on its base, wired to the control unit" },
            new ComponentType("Heat Detector - Fixed 135 °F, UL 521", BuiltInCategory.FireAlarmDevices, ComponentForm.HeatDetector, 130, 130, 55)
                { TypeMark = "US-FA9", Colour = white, Cost = 60m, ListedSpacing = Nfpa72.UsualHeatSpacing, Placement = ComponentPlacement.WorkPlaneBased, DefaultElevation = 2345, Description = "A fixed-temperature heat detector listed to UL 521, 135 °F (57 °C) and for a 50 ft spacing, wired to the control unit - for a kitchen or a garage" },
            new ComponentType("EV Charger - Level 2, 7.7 kW Wall", BuiltInCategory.ElectricalEquipment, ComponentForm.EvChargePoint, 250, 120, 400)
                { TypeMark = "US-EV1", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 1100m, Load = 7680, Outlets = 1, Tethered = true, Placement = ComponentPlacement.FaceBased, DefaultElevation = 900, Description = "Level 2 electric vehicle supply equipment, 32 A at 240 V, its SAE J1772 connector on a cord: NEC Article 625, on a branch circuit of its own" },
            new ComponentType("EV Charger - Level 2, 2 x 7.7 kW Pedestal", BuiltInCategory.ElectricalEquipment, ComponentForm.EvChargePoint, 300, 300, 1300)
                { TypeMark = "US-EV2", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 3800m, Load = 15360, Outlets = 2, Tethered = true, Description = "A pedestal of two Level 2 chargers between parking spaces, 32 A at 240 V each, SAE J1772 connectors on cords (NEC Article 625)" },
            new ComponentType("Grease Interceptor - Hydromechanical 50 gpm", BuiltInCategory.PlumbingFixtures, ComponentForm.GreaseSeparator, 900, 600, 450)
                { TypeMark = "US-GS2", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 2900m, Description = "A hydromechanical grease interceptor rated at 50 gpm (3.15 l/s) by PDI-G101 and ASME A112.14.3, on a commercial kitchen's waste" },
            new ComponentType("Grease Interceptor - Gravity 1000 gal", BuiltInCategory.Drainage, ComponentForm.GreaseSeparator, 1830, 1220, 30)
                { TypeMark = "US-GS1", Colour = new ColourRgb(0x5A, 0x5E, 0x63), Cost = 9500m, Description = "A gravity grease interceptor of 1000 gallons (3785 l) below the ground, its covers at the surface, on a food service building's drain" },
            new ComponentType("Exit Sign - LED, UL 924", BuiltInCategory.LightingFixtures, ComponentForm.ExitSign, 330, 40, 220)
                { TypeMark = "US-L7", Colour = new ColourRgb(0xC0, 0x1E, 0x1E), Cost = 120m, Load = 3, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2200, Description = "An internally lit EXIT sign in red letters, listed to UL 924, its battery lighting it 90 minutes when the power fails" },
            new ComponentType("Emergency Light - Twin Head, UL 924", BuiltInCategory.LightingFixtures, ComponentForm.EmergencyLight, 300, 110, 150)
                { TypeMark = "US-L6", Colour = white, Cost = 95m, Load = 4, Placement = ComponentPlacement.FaceBased, DefaultElevation = 2300, Description = "A twin-head emergency light listed to UL 924, on its battery for 90 minutes when the power fails" },
            new ComponentType("Network Interface Device - Fiber", BuiltInCategory.ElectricalEquipment, ComponentForm.NetworkTerminationPoint, 200, 60, 250)
                { TypeMark = "US-NT1", Colour = new ColourRgb(0xF2, 0xF2, 0xEE), Cost = 120m, Placement = ComponentPlacement.FaceBased, DefaultElevation = 450, Description = "The fiber provider's network interface device - the demarcation point - with the optical network terminal by it" },
            new ComponentType("Fire Hydrant - Dry Barrel, AWWA C502", BuiltInCategory.Sprinklers, ComponentForm.FireHydrant, 400, 400, 900)
                { TypeMark = "US-FM3", Colour = new ColourRgb(0xE8, 0xC2, 0x1A), Cost = 4200m, Placement = ComponentPlacement.WorkPlaneBased, Description = "A dry-barrel fire hydrant to AWWA C502 standing by the road, its valve below the frost line" },

            // Trees at their mature heights, with how much water they draw as NHBC Standards
            // Table 3 sorts them - which is how far round them a clay soil is dried - and their
            // stems' diameters, which their root protection areas are measured from (BS 5837).
            // A tree of no named species is taken as high demand, as NHBC asks.
            new ComponentType("Tree - Small", BuiltInCategory.Planting, ComponentForm.Tree, 2400, 2400, 4000)
                { TypeMark = "T1", Colour = foliage, Cost = 260m, StemDiameter = 150 },
            new ComponentType("Tree - Large", BuiltInCategory.Planting, ComponentForm.Tree, 6000, 6000, 9000)
                { TypeMark = "T2", Colour = foliage, Cost = 650m, StemDiameter = 400 },
            new ComponentType("Tree - Oak, English", BuiltInCategory.Planting, ComponentForm.Tree, 14000, 14000, 20000)
                { TypeMark = "T5", Colour = foliage, Cost = 900m, WaterDemand = TreeWaterDemand.High, StemDiameter = 800 },
            new ComponentType("Tree - Willow, Weeping", BuiltInCategory.Planting, ComponentForm.Tree, 12000, 12000, 16000)
                { TypeMark = "T6", Colour = new ColourRgb(0x7E, 0x9E, 0x4E), Cost = 450m, WaterDemand = TreeWaterDemand.High, StemDiameter = 600 },
            new ComponentType("Tree - Poplar, Lombardy", BuiltInCategory.Planting, ComponentForm.Tree, 4000, 4000, 25000)
                { TypeMark = "T7", Colour = foliage, Cost = 380m, WaterDemand = TreeWaterDemand.High, StemDiameter = 500 },
            new ComponentType("Tree - Ash", BuiltInCategory.Planting, ComponentForm.Tree, 15000, 15000, 23000)
                { TypeMark = "T8", Colour = foliage, Cost = 700m, WaterDemand = TreeWaterDemand.Moderate, StemDiameter = 700 },
            new ComponentType("Tree - Beech", BuiltInCategory.Planting, ComponentForm.Tree, 14000, 14000, 20000)
                { TypeMark = "T9", Colour = new ColourRgb(0x5A, 0x7A, 0x3C), Cost = 750m, WaterDemand = TreeWaterDemand.Moderate, StemDiameter = 700 },
            new ComponentType("Tree - Cherry, Japanese", BuiltInCategory.Planting, ComponentForm.Tree, 8000, 8000, 9000)
                { TypeMark = "T10", Colour = new ColourRgb(0xD8, 0x9A, 0xB0), Cost = 320m, WaterDemand = TreeWaterDemand.Moderate, StemDiameter = 300 },
            new ComponentType("Tree - Apple", BuiltInCategory.Planting, ComponentForm.Tree, 6000, 6000, 10000)
                { TypeMark = "T11", Colour = foliage, Cost = 180m, WaterDemand = TreeWaterDemand.Moderate, StemDiameter = 250 },
            new ComponentType("Tree - Birch, Silver", BuiltInCategory.Planting, ComponentForm.Tree, 6000, 6000, 14000)
                { TypeMark = "T12", Colour = new ColourRgb(0x8A, 0xAA, 0x5A), Cost = 240m, WaterDemand = TreeWaterDemand.Low, StemDiameter = 300 },
            new ComponentType("Tree - Holly", BuiltInCategory.Planting, ComponentForm.Tree, 5000, 5000, 12000)
                { TypeMark = "T13", Colour = new ColourRgb(0x2F, 0x5A, 0x30), Cost = 200m, WaterDemand = TreeWaterDemand.Low, StemDiameter = 250 },
            new ComponentType("Conifer - Leyland Cypress", BuiltInCategory.Planting, ComponentForm.Conifer, 5000, 5000, 20000)
                { TypeMark = "T14", Colour = new ColourRgb(0x3F, 0x6B, 0x3A), Cost = 150m, WaterDemand = TreeWaterDemand.High, StemDiameter = 450 },
            new ComponentType("Conifer - 7 m", BuiltInCategory.Planting, ComponentForm.Conifer, 2500, 2500, 7000)
                { TypeMark = "T3", Colour = new ColourRgb(0x3F, 0x6B, 0x3A), Cost = 300m },
            new ComponentType("Shrub - 1200", BuiltInCategory.Planting, ComponentForm.Shrub, 1200, 1200, 1000)
                { TypeMark = "T4", Colour = new ColourRgb(0x6B, 0x8F, 0x4E), Cost = 40m },

            // A stump left from a tree felled before: its diameter at the top, which its girth is measured from when it is grubbed up (NRM 2 5.3).
            new ComponentType("Tree Stump", BuiltInCategory.Planting, ComponentForm.Stump, 600, 600, 300)
                { TypeMark = "T15", Colour = new ColourRgb(0x6E, 0x55, 0x3C), Cost = 0m, StemDiameter = 600 },

            // Gates, to go in the library's fences or stand on their own posts: a garden gate to each fence, and a pair to a drive.
            new ComponentType("Gate - Timber Close Board, 900", BuiltInCategory.GenericModels, ComponentForm.Gate, 900, 45, 1800)
                { TypeMark = "GT1", Colour = new ColourRgb(0x9A, 0x74, 0x4A), Cost = 220m, Description = "A ledged and braced close-boarded softwood gate, hung on the fence's gate post and shutting against the other" },
            new ComponentType("Gate - Timber Picket, 1000", BuiltInCategory.GenericModels, ComponentForm.Gate, 1000, 40, 1200)
                { TypeMark = "GT2", Colour = new ColourRgb(0xE8, 0xE4, 0xDA), Cost = 140m, Description = "A painted softwood picket gate to match the picket fence" },
            new ComponentType("Gate - Steel, Pair 3000", BuiltInCategory.GenericModels, ComponentForm.Gate, 3000, 60, 1800)
                { TypeMark = "GT3", Colour = new ColourRgb(0x2B, 0x2F, 0x36), Cost = 1450m, Description = "A pair of powder-coated steel drive gates, each leaf 1.5 m, with a drop bolt and a latch" },

            // Outside: cars a parking bay's length - 2400 x 4800 - takes, and people to give a sense of scale.
            new ComponentType("Car - Hatchback", BuiltInCategory.Entourage, ComponentForm.Car, 4100, 1800, 1500)
                { TypeMark = "V1", Colour = new ColourRgb(0x9E, 0x2B, 0x25), Cost = 0m },
            new ComponentType("Car - Estate", BuiltInCategory.Entourage, ComponentForm.Car, 4700, 1850, 1500)
                { TypeMark = "V2", Colour = new ColourRgb(0x3E, 0x52, 0x66), Cost = 0m },
            new ComponentType("Car - SUV", BuiltInCategory.Entourage, ComponentForm.Car, 4600, 1900, 1700)
                { TypeMark = "V3", Colour = new ColourRgb(0x55, 0x5A, 0x60), Cost = 0m },
            new ComponentType("Van - Panel", BuiltInCategory.Entourage, ComponentForm.Car, 5050, 2000, 1980)
                { TypeMark = "V4", Colour = white, Cost = 0m },

            // Parking bays marked out: the UK's 2.4 x 4.8, and an accessible one with 1.2 m zones
            // to one side and behind (M4(3) 3.12); the US's 9 x 18 ft, and an accessible one with
            // its 60 in aisle (ADA 502).
            new ComponentType("Parking Bay - 2400 x 4800", BuiltInCategory.Parking, ComponentForm.ParkingBay, 2400, 4800, 5)
                { TypeMark = "PB1", Colour = new ColourRgb(0x45, 0x48, 0x4D), Cost = 0m },
            new ComponentType("Parking Bay - Accessible 3600 x 6000", BuiltInCategory.Parking, ComponentForm.AccessibleParkingBay, 3600, 6000, 5)
                { TypeMark = "PB2", Colour = new ColourRgb(0x45, 0x48, 0x4D), Cost = 0m },
            new ComponentType("Parking Space - 9 x 18 ft", BuiltInCategory.Parking, ComponentForm.ParkingBay, 2743, 5486, 5)
                { TypeMark = "PB3", Colour = new ColourRgb(0x45, 0x48, 0x4D), Cost = 0m },
            new ComponentType("Parking Space - Accessible 96 + 60 in", BuiltInCategory.Parking, ComponentForm.AccessibleParkingBay, 3962, 5486, 5)
                { TypeMark = "PB4", Colour = new ColourRgb(0x45, 0x48, 0x4D), Cost = 0m },
            new ComponentType("Person - Adult", BuiltInCategory.Entourage, ComponentForm.Person, 500, 300, 1750)
                { TypeMark = "H1", Colour = new ColourRgb(0x4A, 0x6F, 0xA5), Cost = 0m },
            new ComponentType("Person - Child", BuiltInCategory.Entourage, ComponentForm.Person, 380, 230, 1200)
                { TypeMark = "H2", Colour = new ColourRgb(0xC0, 0x50, 0x3A), Cost = 0m },

            // A wheelchair user, at the UK's reference wheelchair's 700 x 1200 x 1350; and turning
            // circles to try a room with - Approved Document M's 1500, the ADA's 60 in.
            new ComponentType("Person - Wheelchair User", BuiltInCategory.Entourage, ComponentForm.WheelchairUser, 700, 1200, 1350)
                { TypeMark = "H3", Colour = new ColourRgb(0x4A, 0x6F, 0xA5), Cost = 0m },
            new ComponentType("Turning Circle - 1500", BuiltInCategory.GenericModels, ComponentForm.TurningCircle, 1500, 1500, 10)
                { TypeMark = "G2", Colour = new ColourRgb(0xB8, 0xE0, 0xC0), Cost = 0m },
            new ComponentType("Turning Circle - 60 in", BuiltInCategory.GenericModels, ComponentForm.TurningCircle, 1525, 1525, 10)
                { TypeMark = "G3", Colour = new ColourRgb(0xB8, 0xE0, 0xC0), Cost = 0m },
            // A wheelchair user's storage and transfer space, 1700 x 1100, its back to a wall (Approved Document M Volume 1 3.25, round 160).
            new ComponentType("Wheelchair Storage and Transfer Space - 1700 x 1100", BuiltInCategory.GenericModels, ComponentForm.WheelchairStorage, 1700, 1100, 10)
                { TypeMark = "G4", Colour = new ColourRgb(0xB8, 0xD4, 0xEC), Cost = 0m },

            new ComponentType("Generic - 600 Cube", BuiltInCategory.GenericModels, ComponentForm.Box, 600, 600, 600)
                { TypeMark = "G1", Cost = 0m }
        };

        // What each is made of, as such things commonly are, for the specifier to change (round 184).
        foreach (var component in components) component.MadeOf = ComponentMaterials.Typical(component.Form, component.Access)?.Name ?? string.Empty;
        foreach (var gate in components.Where(component => component.Form == ComponentForm.Gate && component.Name.Contains("Steel", StringComparison.Ordinal)))
            gate.MadeOf = "Powder-coated steel";

        // The trees' botanical names, as a bill of their planting describes them (round 261).
        foreach (var component in components)
            if (Plants.Botanical.TryGetValue(component.Name, out var botanical)) component.BotanicalName = botanical;
        foreach (var component in components) document.AddType(component);
        foreach (var chimney in ChimneyType.Library()) document.AddType(chimney);
        foreach (var stair in StairType.Library()) document.AddType(stair);
        foreach (var ramp in RampType.Library()) document.AddType(ramp);
        foreach (var railing in RailingType.Library()) document.AddType(railing);
        foreach (var beam in BeamType.Library()) document.AddType(beam);
        foreach (var truss in TrussType.Library(document.TypesOf<BeamType>())) document.AddType(truss);
        foreach (var pipe in Mep.PipeType.Library()) document.AddType(pipe);
        foreach (var duct in Mep.DuctType.Library()) document.AddType(duct);
        foreach (var tray in Mep.CableTrayType.Library()) document.AddType(tray);
        foreach (var conduit in Mep.ConduitType.Library()) document.AddType(conduit);
        foreach (var busway in Mep.BuswayType.Library()) document.AddType(busway);

        // Log walls, as Archicad builds them: round logs, D-logs flat inside, squared logs.
        // A stud partition with mineral wool in it, for round a bedroom or a bathroom - Rw 43, past
        // the 40 Approved Document E asks there; a timber frame outside wall behind a brick skin,
        // 0.22 W/m²K.
        var acousticPartition = new WallType("Stud Wall - Acoustic 125mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            Function = WallFunction.Interior, TypeMark = "P2", AssemblyCode = "C1010", FireRating = "30 min", AcousticRating = 43, Cost = 62m,
            CoarseScaleFillColour = ColourRgb.FromHex("C9C1A8"), WrapAtEnds = WallWrapping.Exterior
        };
        // A party wall between houses: two leaves of dense block with a cavity between, plastered both sides.
        var partyWall = new WallType("Party Wall - Cavity Blockwork 300mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13),
            new MaterialLayer(LayerFunction.Structure, block.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 75, wraps: false),
            new MaterialLayer(LayerFunction.Structure, block.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13)))
        {
            Function = WallFunction.Interior, Separating = true, TypeMark = "PW1", AssemblyCode = "C1010", FireRating = "60 min", AcousticRating = 55, Cost = 118m, Cavity = CavityClosing.Closers,
            CoarseScaleFillColour = ColourRgb.FromHex("B9B2A4"), WrapAtEnds = WallWrapping.Exterior
        };
        var timberFrame = new WallType("Timber Frame - Brick Clad 315mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, brick.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 50, wraps: false),
            new MaterialLayer(LayerFunction.Substrate, softwood.Id, 9),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 140),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW2", AssemblyCode = "B2010", FireRating = "60 min", AcousticRating = 45, Cost = 150m, Cavity = CavityClosing.Barriers,
            HeatTransferCoefficient = 0.22, CoarseScaleFillColour = ColourRgb.FromHex("B59A7A"), WrapAtEnds = WallWrapping.Exterior
        };

        // A timber frame as a US house has it: siding over sheathing, no brick, so the IRC's bracing tables are for it as they are.
        var sidedFrame = new WallType("Timber Frame - Siding 183mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, cedar.Id, 19),
            new MaterialLayer(LayerFunction.Substrate, softwood.Id, 11.5),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 140),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW3", AssemblyCode = "B2010", FireRating = "30 min", AcousticRating = 40, Cost = 120m,
            HeatTransferCoefficient = 0.25, CoarseScaleFillColour = ColourRgb.FromHex("C9A27E"), WrapAtEnds = WallWrapping.Exterior
        };

        // A soffit of any shape - a porch's, a carport's - sketched as a ceiling of soffit board.
        var soffitCeiling = new CeilingType("Ceiling - Soffit Board, uPVC 10mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, pvcWhite.Id, 10)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "C3", AssemblyCode = "B2010", Function = SlabFunction.Architectural, Cost = 28m,
            CoarseScaleFillColour = ColourRgb.FromHex("F2F2EE")
        };

        // Sound between homes (Approved Document E, round 99): a party wall of dense block, wall type 2.1 - 445 kg/m², asking no least mass of
        // the outside walls' inner leaves (2.75); a floor between flats, type 2.1C - a 150 slab of 360 kg/m², 65 of screed floating on 25 of
        // mineral wool of 36 kg/m³, plasterboard on battens under it; and a ceiling of mineral fibre tiles, Class C, for the common parts (7.10).
        var denseBlock = new Material("Concrete Block, Dense Aggregate")
        {
            Density = 1990, ThermalConductivity = 1.13, SurfaceColour = ColourRgb.FromHex("8F948A"), CutColour = ColourRgb.FromHex("80857B"), CostPerCubicMetre = 105m
        };
        var screed = new Material("Sand and Cement Screed")
        {
            Density = 2000, ThermalConductivity = 1.4, SurfaceColour = ColourRgb.FromHex("B5B1A8"), CutColour = ColourRgb.FromHex("A5A198"), CostPerCubicMetre = 130m
        };
        var resilientWool = new Material("Mineral Wool, Resilient Layer 36 kg/m³")
        {
            Density = 36, ThermalConductivity = 0.034, SurfaceColour = ColourRgb.FromHex("D9C38A"), CutColour = ColourRgb.FromHex("C9B37A"), CostPerCubicMetre = 75m
        };
        var ceilingTile = new Material("Mineral Fibre Ceiling Tile")
        {
            Density = 300, ThermalConductivity = 0.052, SurfaceColour = ColourRgb.FromHex("F0EEE8"), CutColour = ColourRgb.FromHex("E0DED8"), CostPerCubicMetre = 900m,
            SoundAbsorption = "Class C"
        };
        // A Class A tile for a school's classrooms, whose reverberation Building Bulletin 93 holds to 0.6 or 0.8 s (round 195).
        var classATile = new Material("Acoustic Ceiling Tile, Class A")
        {
            Density = 110, ThermalConductivity = 0.040, SurfaceColour = ColourRgb.FromHex("F4F3EF"), CutColour = ColourRgb.FromHex("E4E3DF"), CostPerCubicMetre = 1400m,
            SoundAbsorption = "Class A"
        };
        foreach (var material in new[] { denseBlock, screed, resilientWool, ceilingTile, classATile }) document.AddMaterial(material);
        var densePartyWall = new WallType("Party Wall - Dense Cavity Blockwork 300mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13),
            new MaterialLayer(LayerFunction.Structure, denseBlock.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 75, wraps: false),
            new MaterialLayer(LayerFunction.Structure, denseBlock.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13)))
        {
            Function = WallFunction.Interior, Separating = true, TypeMark = "PW2", AssemblyCode = "C1010", FireRating = "60 min", Cost = 124m, Cavity = CavityClosing.Closers,
            CoarseScaleFillColour = ColourRgb.FromHex("A9A294"), WrapAtEnds = WallWrapping.Exterior
        };
        var separatingFloor = new FloorType("Floor - Separating Slab, Floating 278mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, screed.Id, 65),
            new MaterialLayer(LayerFunction.ThermalAir, resilientWool.Id, 25),
            new MaterialLayer(LayerFunction.Structure, concrete.Id, 150),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 25),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "F3", AssemblyCode = "B1010", Function = SlabFunction.Structural, FireRating = "60 min", Separating = true, Cost = 168m,
            CoarseScaleFillColour = ColourRgb.FromHex("8E8E8E")
        };
        var classACeiling = new CeilingType("Ceiling - Acoustic Tile Class A 20mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, classATile.Id, 20)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "C6", AssemblyCode = "C3030", Function = SlabFunction.Architectural, Cost = 52m,
            Description = "Class A absorber by BS EN ISO 11654, αw 0.90 at least, on a suspended grid - a classroom's ceiling, its reverberation kept to Building Bulletin 93's Table 6",
            CoarseScaleFillColour = ColourRgb.FromHex("F4F3EF")
        };
        var acousticCeiling = new CeilingType("Ceiling - Acoustic Mineral Fibre Tile 15mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, ceilingTile.Id, 15)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "C4", AssemblyCode = "C3030", Function = SlabFunction.Architectural, Cost = 38m, Description = "Class C absorber by BS EN ISO 11654, for the common parts of a block of flats",
            CoarseScaleFillColour = ColourRgb.FromHex("F0EEE8")
        };

        // Rooms for residential purposes (Approved Document E Section 6, round 105): a solid wall of dense block, wall type 1.1, and the ceiling a
        // solid wall between them may stop at under a roof or a floor - two layers of plasterboard, 20 kg/m², under 200 of mineral wool (6.14).
        var solidSeparating = new WallType("Separating Wall - Dense Blockwork 215mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13),
            new MaterialLayer(LayerFunction.Structure, denseBlock.Id, 215),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13)))
        {
            Function = WallFunction.Interior, TypeMark = "PW3", AssemblyCode = "C1010", FireRating = "60 min", Cost = 96m,
            Description = "Approved Document E wall type 1.1, solid dense block plastered both faces - between rooms for residential purposes (6.4)",
            CoarseScaleFillColour = ColourRgb.FromHex("A9A294"), WrapAtEnds = WallWrapping.Exterior
        };
        // A masonry house's spine wall (round 147): the internal wall of dense block its first floor's joists bear on, plastered both faces -
        // 248 kg/m², Rw 45 or so, past the 40 Approved Document E asks round a bedroom or a room with a WC.
        var blockPartition = new WallType("Block Wall - Dense 100mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13),
            new MaterialLayer(LayerFunction.Structure, denseBlock.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13)))
        {
            Function = WallFunction.Interior, TypeMark = "P3", AssemblyCode = "C1010", FireRating = "60 min", AcousticRating = 45, Cost = 58m,
            Description = "A loadbearing internal wall of dense concrete block, plastered both faces: a masonry house's spine wall, its floor joists bearing on it",
            CoarseScaleFillColour = ColourRgb.FromHex("A9A294"), WrapAtEnds = WallWrapping.Exterior
        };
        // A block of flats' outside wall (round 150): its inner leaf 100 of 1400 kg/m³ block, 140 kg/m² - past the 120 Approved Document E asks
        // of an outside wall's inner leaf where a separating wall of type 1.1 or a separating concrete floor meets it (2.39, 3.70), the library's
        // other brick and block wall's aircrete leaf falling short - and 75 of rigid insulation in its cavity in place of 50, for the heavier
        // block's lesser warmth: U 0.24.
        var flatsExterior = new WallType("Cavity Wall - Brick on Medium Dense Block 315mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, brick.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 25, wraps: false),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 75, wraps: false),
            new MaterialLayer(LayerFunction.Structure, block.Id, 100),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 15)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW10", AssemblyCode = "B2010", FireRating = "120 min", AcousticRating = 53, ThermalResistance = 4.1,
            HeatTransferCoefficient = 0.24, Cost = 170m, Cavity = CavityClosing.Closers, CoarseScaleFillColour = ColourRgb.FromHex("A8846E"), WrapAtEnds = WallWrapping.Exterior,
            Description = "An outside cavity wall of brick and 1400 kg/m³ block for a block of flats: its inner leaf 140 kg/m², as Approved Document E asks where separating walls and floors meet it (2.39, 3.70)"
        };
        // Healthcare premises' partition (Health Technical Memorandum 08-01, round 202): two layers of 15 plasterboard each side of 70 studs
        // filled with mineral wool - Rw 56, what 2.61 asks between two consulting rooms of 34 m³ sharing 11 m² of it (9.4).
        var healthPartition = new WallType("Stud Wall - Two Layers Each Side 130mm, Rw 56", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 15),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 15),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 70),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 15),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 15)))
        {
            Function = WallFunction.Interior, TypeMark = "P4", AssemblyCode = "C1010", FireRating = "60 min", AcousticRating = 56, Cost = 96m,
            Description = "A lightweight partition between confidential rooms - consulting, examination, treatment rooms, bedrooms: Health Technical Memorandum 08-01 2.61, 9.4",
            CoarseScaleFillColour = ColourRgb.FromHex("C9C1A8"), WrapAtEnds = WallWrapping.Exterior
        };
        // A firefighting shaft's enclosure (Approved Document B Volume 2 Diagram 17.1, round 116): reinforced concrete 200 plastered, REI 120.
        var shaftWall = new WallType("Firefighting Shaft - Reinforced Concrete 200mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13),
            new MaterialLayer(LayerFunction.Structure, concrete.Id, 200),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 13)))
        {
            Function = WallFunction.Interior, TypeMark = "FS1", AssemblyCode = "C1010", FireRating = "120 min", AcousticRating = 50, Cost = 140m,
            Description = "A firefighting shaft's enclosure, REI 120 from the accommodation: Approved Document B Volume 2 Diagram 17.1",
            CoarseScaleFillColour = ColourRgb.FromHex("8A93A1"), WrapAtEnds = WallWrapping.Exterior
        };
        var doubleBoardCeiling = new CeilingType("Ceiling - Two Layers Plasterboard under 200mm Mineral Wool", new CompoundStructure(
            new MaterialLayer(LayerFunction.ThermalAir, mineralWool.Id, 200),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "C5", AssemblyCode = "C3030", Function = SlabFunction.Architectural, FireRating = "30 min", Cost = 52m,
            Description = "Approved Document E Diagram 6.1: the ceiling a solid separating wall between rooms for residential purposes may stop at (6.14)",
            CoarseScaleFillColour = ColourRgb.FromHex("D9C38A")
        };

        // US homes under the IRC (round 140): the walls and floors between dwelling units (R302.2, R302.3). A townhouse's common wall rated 2
        // hours from both sides - an area separation wall, two layers of 1 in gypsum liner panel in steel H-studs between the units' own 2x4
        // walls, as gypsum makers list it; a 1-hour wall of 2x4 studs with 5/8 in Type X gypsum board each side, for a duplex, a sprinklered
        // townhouse's common wall or one of a double wall; a 1-hour floor of 2x10 joists under 3/4 in plywood, its ceiling 5/8 in Type X; and an
        // asphalt shingle roof, Class A as its listing has it, on plywood - or on fire-retardant-treated plywood, as R302.2.4 asks 4 ft either
        // side of a townhouse's common wall that carries no parapet.
        var typeX = new Material("Gypsum Board, Type X 5/8 in")
        {
            Density = 720, ThermalConductivity = 0.25,
            SurfaceColour = ColourRgb.FromHex("E8E4DA"), CutColour = ColourRgb.FromHex("D8D4CA"), CostPerCubicMetre = 190m
        };
        var linerPanel = new Material("Gypsum Liner Panel, 1 in")
        {
            Density = 800, ThermalConductivity = 0.25,
            SurfaceColour = ColourRgb.FromHex("DCD8CC"), CutColour = ColourRgb.FromHex("CCC8BC"), CostPerCubicMetre = 230m
        };
        var plywood = new Material("Plywood Sheathing")
        {
            Density = 550, ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("D2B48C"), CutColour = ColourRgb.FromHex("C2A47C"), CostPerCubicMetre = 700m
        };
        var frtPlywood = new Material("Plywood, Fire-Retardant-Treated")
        {
            Density = 600, ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("C9B98F"), CutColour = ColourRgb.FromHex("B9A97F"), CostPerCubicMetre = 1100m
        };
        var shingles = new Material("Asphalt Shingles")
        {
            Density = 1100, ThermalConductivity = 0.7, RoofCovering = "Class A",
            SurfaceColour = ColourRgb.FromHex("4A4A4F"), CutColour = ColourRgb.FromHex("3C3C40"), CostPerCubicMetre = 1500m
        };
        // Steel standing-seam roof panels, 24 gauge (0.6 mm), prepainted to ASTM A755 as IRC Table R905.10.3(2) asks of steel - a modern
        // farmhouse's dark metal roof; Class A only on a noncombustible deck (R902.1 exception 2) or as its listing says (round 154).
        var standingSeam = new Material("Steel, Standing Seam Roof Panels, Prepainted")
        {
            Density = 7850, ThermalConductivity = 50,
            SurfaceColour = ColourRgb.FromHex("2E3134"), CutColour = ColourRgb.FromHex("1F2124"), CostPerCubicMetre = 180000m
        };
        foreach (var material in new[] { typeX, linerPanel, plywood, frtPlywood, shingles, standingSeam }) document.AddMaterial(material);
        var areaSeparationWall = new WallType("Townhouse Area Separation Wall - 2 hr Gypsum Liner Panels", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plasterboard.Id, 12.7),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 89),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 19, wraps: false),
            new MaterialLayer(LayerFunction.Structure, linerPanel.Id, 25.4),
            new MaterialLayer(LayerFunction.Structure, linerPanel.Id, 25.4),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 19, wraps: false),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 89),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.7)))
        {
            Function = WallFunction.Interior, Separating = true, TypeMark = "ASW1", AssemblyCode = "C1010", FireRating = "2 hr", AcousticRating = 57, Cost = 170m,
            Description = "IRC R302.2.2: a townhouse's common wall rated 2 hours from both sides - two layers of 1 in gypsum liner panel in steel H-studs between the units' own 2x4 walls",
            CoarseScaleFillColour = ColourRgb.FromHex("CFC9BA"), WrapAtEnds = WallWrapping.Exterior
        };
        var unitSeparationWall = new WallType("Unit Separation Wall - 2x4 Studs, 5/8 in Type X Each Side, 1 hr", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, typeX.Id, 15.9),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 89),
            new MaterialLayer(LayerFunction.Finish2, typeX.Id, 15.9)))
        {
            Function = WallFunction.Interior, Separating = true, TypeMark = "USW1", AssemblyCode = "C1010", FireRating = "1 hr", AcousticRating = 45, Cost = 85m,
            Description = "IRC R302.3: a wall between the units of a two-family dwelling rated 1 hour - or one of a townhouse's double walls (R302.2.1), or its common wall where sprinklered (R302.2.2)",
            CoarseScaleFillColour = ColourRgb.FromHex("E1DCCF"), WrapAtEnds = WallWrapping.Exterior
        };
        // An apartment building's demising and corridor wall (round 144): a 2x6 plate with 2x4 studs staggered on it, mineral wool woven
        // between, 5/8 in Type X each side - 1 hour (IBC 708.3) and STC 51 (1206.2).
        var demisingWall = new WallType("Demising Wall - Staggered Studs, 5/8 in Type X Each Side, 1 hr, STC 51", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, typeX.Id, 15.9),
            new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 140),
            new MaterialLayer(LayerFunction.Finish2, typeX.Id, 15.9)))
        {
            Function = WallFunction.Interior, Separating = true, TypeMark = "USW2", AssemblyCode = "C1010", FireRating = "1 hr", AcousticRating = 51, Cost = 105m,
            Description = "IBC 420.2, 708.3, 1206.2: a wall between apartments, or between one and the corridor - 1 hour, STC 51",
            CoarseScaleFillColour = ColourRgb.FromHex("E1DCCF"), WrapAtEnds = WallWrapping.Exterior
        };
        var unitSeparationFloor = new FloorType("Floor - 2x10 Joists, 5/8 in Type X Ceiling, 1 hr", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, plywood.Id, 19),
            new MaterialLayer(LayerFunction.Structure, cavity.Id, 235),
            new MaterialLayer(LayerFunction.Finish2, typeX.Id, 15.9)))
        {
            TypeMark = "UF1", AssemblyCode = "B1010", Function = SlabFunction.Structural, FireRating = "1 hr", Separating = true, AcousticRating = 50, Cost = 95m,
            Description = "IRC R302.3: the floor between the units of a two-family dwelling, rated 1 hour",
            CoarseScaleFillColour = ColourRgb.FromHex("C8B490")
        };
        var shingleRoof = new RoofType("Roof - Asphalt Shingles on Plywood, 2x8 Rafters", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, shingles.Id, 6),
            new MaterialLayer(LayerFunction.Substrate, plywood.Id, 15),
            new MaterialLayer(LayerFunction.Structure, softwood.Id, 184)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "UR1", AssemblyCode = "B1020", Function = SlabFunction.Structural, Cost = 95m, CoarseScaleFillColour = ColourRgb.FromHex("5A5A60")
        };
        var metalRoof = new RoofType("Roof - Standing Seam Steel on Plywood, 2x8 Rafters", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, standingSeam.Id, 0.6),
            new MaterialLayer(LayerFunction.Substrate, plywood.Id, 15),
            new MaterialLayer(LayerFunction.Structure, softwood.Id, 184)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "UR3", AssemblyCode = "B1020", Function = SlabFunction.Structural, Cost = 150m, CoarseScaleFillColour = ColourRgb.FromHex("2E3134"),
            Description = "IRC R905.10: standing-seam steel panels on solid sheathing, pitched 1/4 in 12 at the least (R905.10.2)"
        };
        var frtShingleRoof = new RoofType("Roof - Asphalt Shingles on FRT Plywood, 2x8 Rafters", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, shingles.Id, 6),
            new MaterialLayer(LayerFunction.Substrate, frtPlywood.Id, 15),
            new MaterialLayer(LayerFunction.Structure, softwood.Id, 184)))
        { FireRating = FireRatings.NotRated,
            TypeMark = "UR2", AssemblyCode = "B1020", Function = SlabFunction.Structural, Cost = 110m, CoarseScaleFillColour = ColourRgb.FromHex("5A5A60"),
            Description = "IRC R302.2.4: a Class A covering on a fire-retardant-treated deck, as asked 4 ft either side of a townhouse's common wall without a parapet"
        };

        // US homes' outside walls (round 141), 2x6 studs at 16 in with mineral wool between, 1/2 in plywood sheathing and 1/2 in gypsum board inside:
        // board and batten - 1x12 pine boards and 1x3 battens over their joints, painted; cedar shingles, 5 in to the weather (R703.6.1 over 1/2
        // in wood-based sheathing); and three-coat stucco 7/8 in thick on metal lath (R703.7, ASTM C926).
        var boardAndBatten = new Material("Board and Batten, Painted Pine")
        {
            Density = 500, ThermalConductivity = 0.13,
            SurfaceColour = ColourRgb.FromHex("E9E6DC"), CutColour = ColourRgb.FromHex("C2A27A"), CostPerCubicMetre = 900m
        };
        var cedarShingles = new Material("Cedar Shingles")
        {
            Density = 380, ThermalConductivity = 0.11,
            SurfaceColour = ColourRgb.FromHex("A57A52"), CutColour = ColourRgb.FromHex("956A42"), CostPerCubicMetre = 1800m
        };
        var stucco = new Material("Stucco, Three-Coat Portland Cement")
        {
            Density = 1860, ThermalConductivity = 0.72,
            SurfaceColour = ColourRgb.FromHex("E3D7C1"), CutColour = ColourRgb.FromHex("C9BDA7"), CostPerCubicMetre = 260m
        };
        foreach (var material in new[] { boardAndBatten, cedarShingles, stucco }) document.AddMaterial(material);
        WallType UsFrame(string name, Material face, double thickness, string mark, decimal cost, string colour, string description) =>
            new(name, new CompoundStructure(
                new MaterialLayer(LayerFunction.Finish1, face.Id, thickness),
                new MaterialLayer(LayerFunction.Substrate, plywood.Id, 12),
                new MaterialLayer(LayerFunction.Structure, mineralWool.Id, 140),
                new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.7)))
            {
                Function = WallFunction.Exterior, TypeMark = mark, AssemblyCode = "B2010", AcousticRating = 40, Cost = cost, HeatTransferCoefficient = 0.25, FireRating = FireRatings.NotRated,
                CoarseScaleFillColour = ColourRgb.FromHex(colour), WrapAtEnds = WallWrapping.Exterior, Description = description
            };
        var battenWall = UsFrame("Wood Frame 2x6 - Board and Batten", boardAndBatten, 25, "EW4", 135m, "E9E6DC",
            "2x6 studs, 1/2 in plywood, 1x12 boards with 1x3 battens over their joints: clear of the ground by 6 in, or treated (IRC R317.1)");
        var shingleWall = UsFrame("Wood Frame 2x6 - Cedar Shingles", cedarShingles, 13, "EW5", 150m, "A57A52",
            "2x6 studs, 1/2 in plywood, red cedar shingles 5 in to the weather over a water-resistive barrier (IRC R703.6)");
        var stuccoWall = UsFrame("Wood Frame 2x6 - Stucco", stucco, 22, "EW6", 140m, "E3D7C1",
            "2x6 studs, 1/2 in plywood, three-coat stucco 7/8 in on metal lath, its weep screed 4 in over the earth (IRC R703.7)");

        // Period looks (round 142): half-timbering - black oak boards on white render over block, a mock Tudor upper storey, or a Tudor
        // revival's - and a roof of curved clay tiles, Spanish or mission, on insulated rafters.
        var halfTimbering = new Material("Half-Timbering, Black Oak on White Render")
        {
            Density = 1600, ThermalConductivity = 0.6,
            SurfaceColour = ColourRgb.FromHex("EEE8DA"), CutColour = ColourRgb.FromHex("D6CFBF"), CostPerCubicMetre = 900m
        };
        var barrelTile = new Material("Roof Tile, Clay Barrel (Spanish)")
        {
            Density = 1900, ThermalConductivity = 1.0,
            SurfaceColour = ColourRgb.FromHex("B8613A"), CutColour = ColourRgb.FromHex("A85530"), CostPerCubicMetre = 2400m
        };
        foreach (var material in new[] { halfTimbering, barrelTile }) document.AddMaterial(material);
        var halfTimberedWall = new WallType("Half-Timbered - Render on Block 330mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, halfTimbering.Id, 30),
            new MaterialLayer(LayerFunction.Structure, block.Id, 100),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50, wraps: false),
            new MaterialLayer(LayerFunction.Structure, aircrete.Id, 135),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 15)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW7", AssemblyCode = "B2010", FireRating = "60 min", AcousticRating = 50, HeatTransferCoefficient = 0.26, Cost = 175m,
            Description = "Black oak boards on white render, a storey high, over a block cavity wall: a mock Tudor upper storey",
            CoarseScaleFillColour = ColourRgb.FromHex("EEE8DA"), WrapAtEnds = WallWrapping.Exterior
        };
        var barrelRoof = new RoofType("Roof - Clay Barrel Tiles on Insulated Rafters 270mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, barrelTile.Id, 60),
            new MaterialLayer(LayerFunction.Structure, insulatedRafters.Id, 150),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 50),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "R7", AssemblyCode = "B1020", Function = SlabFunction.Structural, FireRating = "30 min",
            HeatTransferCoefficient = 0.16, Cost = 210m, CoarseScaleFillColour = ColourRgb.FromHex("B8613A"),
            Description = "Curved clay tiles - Spanish or mission, pans and covers - on insulated rafters"
        };

        // Thatch (round 151): water reed, 300 thick on battens over insulated rafters - 0.09 W/mK, the East Anglian Master Thatchers'
        // Association's figure for water reed; 133 kg/m³, the heaviest thatch wet, 40 kg/m², over its 300; its reaction to fire not
        // classified, F, and as a roof covering EROOF(t4) unless shown better (Approved Document B 12.9).
        var thatch = new Material("Thatch, Water Reed")
        {
            Density = 133, ThermalConductivity = 0.09, ReactionToFire = "F",
            SurfaceColour = ColourRgb.FromHex("A88B52"), CutColour = ColourRgb.FromHex("98794A"), CostPerCubicMetre = 600m
        };
        document.AddMaterial(thatch);
        var thatchRoof = new RoofType("Roof - Water Reed Thatch 300mm on Insulated Rafters", new CompoundStructure(
            new MaterialLayer(LayerFunction.Finish1, thatch.Id, 300),
            new MaterialLayer(LayerFunction.Structure, insulatedRafters.Id, 150),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            TypeMark = "R8", AssemblyCode = "B1020", Function = SlabFunction.Structural, FireRating = "30 min",
            HeatTransferCoefficient = 0.13, Cost = 260m, CoarseScaleFillColour = ColourRgb.FromHex("A88B52"),
            Description = "Water reed thatch 300 thick on battens over insulated rafters: EROOF(t4) unless shown better (Approved Document B 12.9); a chimney through it as Approved Document J's Diagram 18 asks"
        };
        var shutteredDoubleHung = usDoubleHung.Duplicate("Double Hung - 36 x 60 in, Louvred Shutters");
        (shutteredDoubleHung.TypeMark, shutteredDoubleHung.Shutters, shutteredDoubleHung.ShutterFinish, shutteredDoubleHung.Cost) = ("W19", WindowShutters.Louvred, "Painted Black", 760m);

        // A barn's or a cottage's solid rubble stone wall, half a metre thick and plastered, as a conversion keeps it (round 145): about 2.3
        // W/m²K - and the same lined inside with 100 of rigid insulation behind plasterboard, about 0.19, past Approved Document L's 0.30 for a
        // retained wall upgraded (Table 4.3).
        var rubble = new Material("Stone, Rubble Sandstone")
        {
            Density = 2200, ThermalConductivity = 2.3,
            SurfaceColour = ColourRgb.FromHex("A89A84"), CutColour = ColourRgb.FromHex("988A74"), CostPerCubicMetre = 420m
        };
        document.AddMaterial(rubble);
        var stoneWall = new WallType("Stone Wall - Rubble 500mm", new CompoundStructure(
            new MaterialLayer(LayerFunction.Structure, rubble.Id, 500),
            new MaterialLayer(LayerFunction.Finish2, plaster.Id, 20)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW8", AssemblyCode = "B2010", FireRating = "120 min", AcousticRating = 55, Cost = 0m,
            Description = "A solid rubble stone wall, plastered inside: a barn's or a cottage's, kept in a conversion",
            CoarseScaleFillColour = ColourRgb.FromHex("A89A84"), WrapAtEnds = WallWrapping.Exterior
        };
        var linedStoneWall = new WallType("Stone Wall - Rubble 500mm, Insulated Lining", new CompoundStructure(
            new MaterialLayer(LayerFunction.Structure, rubble.Id, 500),
            new MaterialLayer(LayerFunction.ThermalAir, cavity.Id, 25, wraps: false),
            new MaterialLayer(LayerFunction.ThermalAir, insulation.Id, 100, wraps: false),
            new MaterialLayer(LayerFunction.Finish2, plasterboard.Id, 12.5)))
        {
            Function = WallFunction.Exterior, TypeMark = "EW9", AssemblyCode = "B2010", FireRating = "120 min", AcousticRating = 55, Cost = 95m,
            Description = "The rubble stone wall lined inside with 100 of rigid insulation behind plasterboard: a retained wall upgraded (Approved Document L Table 4.3)",
            CoarseScaleFillColour = ColourRgb.FromHex("A89A84"), WrapAtEnds = WallWrapping.Exterior
        };

        // Slab edges: a thickened edge to a ground-bearing slab, an edge beam, a kerb along a floor's edge.
        var thickenedEdge = new SlabEdgeType("Slab Edge - Thickened 450 x 450")
            { Shape = SlabEdgeShape.Thickened, Width = 450, Depth = 450, FootWidth = 250, MaterialId = concrete.Id, TypeMark = "SE1", Cost = 85m };
        var edgeBeam = new SlabEdgeType("Slab Edge - Edge Beam 300 x 600")
            { Shape = SlabEdgeShape.EdgeBeam, Width = 300, Depth = 600, MaterialId = concrete.Id, TypeMark = "SE2", Cost = 110m };
        var kerb = new SlabEdgeType("Slab Edge - Upstand Kerb 150 x 150")
            { Shape = SlabEdgeShape.Upstand, Width = 150, Depth = 150, MaterialId = concrete.Id, TypeMark = "SE3", Cost = 40m };

        var logRound = new WallType("Log Wall - Round 220", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, softwood.Id, 220)))
            { FireRating = FireRatings.NotRated, Function = WallFunction.Exterior, Log = new LogWall(LogShape.Round, 190, 300), WrapAtEnds = WallWrapping.None, TypeMark = "L1", Cost = 210m };
        var logD = new WallType("Log Wall - D-Log 200", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, softwood.Id, 200)))
            { FireRating = FireRatings.NotRated, Function = WallFunction.Exterior, Log = new LogWall(LogShape.DLog, 180, 250), WrapAtEnds = WallWrapping.None, TypeMark = "L2", Cost = 180m };
        var logSquare = new WallType("Log Wall - Square 180", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, softwood.Id, 180)))
            { FireRating = FireRatings.NotRated, Function = WallFunction.Exterior, Log = new LogWall(LogShape.Square, 180, 200), WrapAtEnds = WallWrapping.None, TypeMark = "L3", Cost = 160m };

        foreach (var type in new ElementType[]
                 {
                     generic, exterior, partition, retaining,
                     dadoProfile, skirting, cornice, dado, reveal, shadowGap,
                     fascia, whiteFascia, halfRound, boxGutter, soffitBoard, soffits[0], soffits[1], soffits[2], soffits[3],
                     soffits[4], soffits[5], soffits[6], soffits[7],
                     gutters[0], gutters[1], gutters[2], gutters[3], gutters[4], gutters[5], gutters[6], gutters[7], gutters[8],
                     fascias[0], fascias[1], fascias[2], fascias[3], fascias[4], fascias[5], fascias[6], fascias[7], fascias[8],
                     eaves[0], eaves[1], eaves[2], eaves[3], eaves[4], eaves[5], eaves[6], eaves[7], eaves[8], eaves[9],
                     roofWindow, tallRoofWindow, escapeRoofWindow, fixedRooflight,
                     storefront, plainGlass,
                     mullions[0], mullions[1], mullions[2], mullions[3], mullions[4], mullions[5], mullions[6], mullions[7], mullions[8],
                     mullions[9], mullions[10], stickSystem,
                     singleDoor, doubleDoor, twinSlider, singleSlider, frenchDoor, glazedDoor, bifold, entrance,
                     curtainSingle, curtainDouble, curtainSlider, frontDoor, fireDoor, wideDoor, liftDoor, panicDoor, autoEntrance, visionDoor, fd60, hbnLiftDoor, bedLiftDoor, bedDoor, acousticDoor, isolationDoor, garageDoor, usExterior, usInterior30, usInterior32, usGarageEntry,
                     casement, picture, casementDouble, georgian, awning, hopper, slidingWindow,
                     tiltAndTurn, doubleHung, louvred, bay, rooflight, threeLight, fanlights, fixedFanlight, twinDoubleHung, usDoubleHung, usCasement, usEgressCasement,
                     screedFloor, timberFloor, plasterboardCeiling, flatRoof, pitchedRoof,
                     logRound, logD, logSquare, acousticPartition, timberFrame, sidedFrame, warmRoof, loftCeiling, plainTileRoof, interlockingRoof, slopedGlazing,
                     thickenedEdge, edgeBeam, kerb, partyWall, soffitCeiling, densePartyWall, separatingFloor, acousticCeiling, classACeiling, solidSeparating, doubleBoardCeiling, shaftWall,
                     areaSeparationWall, unitSeparationWall, unitSeparationFloor, shingleRoof, metalRoof, frtShingleRoof, battenWall, shingleWall, stuccoWall,
                     halfTimberedWall, barrelRoof, thatchRoof, shutteredDoubleHung, demisingWall, stoneWall, linedStoneWall, blockPartition, flatsExterior, healthPartition
                 })
        {
            document.AddType(type);
        }

        // Profiled steel decks and the composite floors cast on them (round 238); hollowcore units and the floors laid of them (round 239).
        Architecture.Decks.AddLibrary(document);
        Architecture.Hollowcores.AddLibrary(document);
        Architecture.Clts.AddLibrary(document);

        // Approved Document Q: the library's windows and roof windows made to PAS 24, as new homes' are sold; the front door and the fire
        // door - a flat's entrance - secure doorsets with a viewer and a limiter.
        foreach (var window in document.TypesOf<WindowType>()) window.Security = "PAS 24:2016";
        foreach (var roofLight in document.TypesOf<RoofWindowType>()) roofLight.Security = "PAS 24:2016";
        foreach (var door in new[] { frontDoor, fireDoor }) (door.Security, door.DoorViewer, door.DoorLimiter) = ("PAS 24:2016", true, true);

        foreach (var curtain in document.TypesOf<CurtainWallType>()) curtain.TakeDepth(document);

        // Dimension styles: millimetres with ticks, as UK building drawings are dimensioned, first.
        foreach (var type in Annotation.DimensionTypes.Defaults()) document.AddType(type);

        // The schedules a drawing set has, to change, copy or add to.
        document.Schedules.AddRange(ScheduleDefinition.Defaults());

        // The clash tests a project starts with.
        document.ClashTests.AddRange(Coordination.ClashDetective.Defaults());

        // Keynotes to start from, until an office's own file is loaded; and Uniclass's codes for what is drawn here.
        document.Keynotes.CopyFrom(Annotation.KeynoteTable.Starter());
        Annotation.StarterKeynotes.Apply(document);
        document.Classification.CopyFrom(Parameters.ClassificationTable.Starter());
        Parameters.LibraryClassification.Classify(document);

        // Each material's face as its name says it is laid: brick in bond, slates in courses.
        Rendering.SurfacePatterns.Settle(document);

        return document;
    }
}
