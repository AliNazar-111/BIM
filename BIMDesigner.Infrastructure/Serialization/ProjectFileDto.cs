namespace BIMDesigner.Infrastructure.Serialization;

/// <summary>
/// The on-disk shape of a project.
///
/// These are deliberately separate from the domain classes in Core. A saved file has to
/// keep opening after the model classes are refactored, so the format is written down here
/// once and translated, rather than following whatever the C# classes happen to look like
/// today. Enums are stored as text and colours as hex for the same reason: the file stays
/// readable and survives members being reordered.
///
/// Each element category gets its own array. Adding doors means adding a "doors" array and
/// deciding explicitly what it holds, which is the intended amount of friction.
/// </summary>
internal sealed class ProjectFileDto
{
    /// <summary>Bumped whenever the format changes incompatibly. See <see cref="ProjectFile"/>.</summary>
    public int FormatVersion { get; set; } = ProjectFile.CurrentFormatVersion;

    /// <summary>How far the library's codes and materials the project was brought up to: none in a file from before. See <see cref="ProjectFile.CurrentLibraryEdition"/>.</summary>
    public int LibraryEdition { get; set; }

    public string Application { get; set; } = "BIMDesigner";

    public DateTime SavedUtc { get; set; }

    public ProjectInformationDto Project { get; set; } = new();

    public List<LevelDto> Levels { get; set; } = new();

    public List<MaterialDto> Materials { get; set; } = new();

    public List<WallTypeDto> WallTypes { get; set; } = new();

    /// <summary>Walls built of other wall types one above another. Missing from older files.</summary>
    public List<StackedWallTypeDto> StackedWallTypes { get; set; } = new();
    public List<CurtainWallTypeDto> CurtainWallTypes { get; set; } = new();
    public List<SweepProfileTypeDto> SweepProfiles { get; set; } = new();
    public List<WallSweepTypeDto> WallSweepTypes { get; set; } = new();
    public List<PlacedSweepDto> PlacedSweeps { get; set; } = new();

    /// <summary>Fascia and gutter types, and the fascias and gutters run along roof edges. Missing from older files.</summary>
    public List<FasciaTypeDto> FasciaTypes { get; set; } = new();

    public List<DimensionTypeDto> DimensionTypes { get; set; } = new();

    /// <summary>
    /// Every type's identity - its mark, classification, keynote, maker, link, description and
    /// cost - whatever kind it is, so none is lost by a type whose own record leaves it out.
    /// </summary>
    public List<TypeIdentityDto> TypeIdentities { get; set; } = new();
    public List<GutterTypeDto> GutterTypes { get; set; } = new();
    public List<SlabEdgeTypeDto> SlabEdgeTypes { get; set; } = new();
    public List<SlabEdgeDto> SlabEdges { get; set; } = new();
    public List<SoffitTypeDto> SoffitTypes { get; set; } = new();
    public List<EaveTypeDto> EaveTypes { get; set; } = new();
    public List<MullionTypeDto> MullionTypes { get; set; } = new();
    public List<RoofEdgeSweepDto> RoofEdgeSweeps { get; set; } = new();
    public List<RoofWindowTypeDto> RoofWindowTypes { get; set; } = new();
    public List<ChimneyTypeDto> ChimneyTypes { get; set; } = new();
    public List<StairTypeDto> StairTypes { get; set; } = new();
    public List<StairDto> Stairs { get; set; } = new();
    public List<RampTypeDto> RampTypes { get; set; } = new();
    public List<RampDto> Ramps { get; set; } = new();
    public List<RailingTypeDto> RailingTypes { get; set; } = new();
    public List<RailingDto> Railings { get; set; } = new();
    public List<BeamTypeDto> BeamTypes { get; set; } = new();
    public List<BeamDto> Beams { get; set; } = new();

    /// <summary>The services' pipe types and pipes. Missing from older files.</summary>
    public List<PipeTypeDto>? PipeTypes { get; set; }
    public List<PipeDto>? Pipes { get; set; }

    /// <summary>The valves on the pipes; none in older files.</summary>
    public List<PipeValveDto>? PipeValves { get; set; }

    /// <summary>The ventilation's duct types and ducts. Missing from older files.</summary>
    public List<DuctTypeDto>? DuctTypes { get; set; }
    public List<DuctDto>? Ducts { get; set; }

    /// <summary>The cable tray types and the cable trays, ladders, baskets and trunking (round 186); missing in a file from before.</summary>
    public List<CableTrayTypeDto>? CableTrayTypes { get; set; }
    public List<CableTrayDto>? CableTrays { get; set; }

    /// <summary>The conduit and busway types, the conduits and the busways (round 245); missing in a file from before.</summary>
    public List<ConduitTypeDto>? ConduitTypes { get; set; }
    public List<ConduitDto>? Conduits { get; set; }
    public List<BuswayTypeDto>? BuswayTypes { get; set; }
    public List<BuswayDto>? Busways { get; set; }
    public List<RoomSeparatorDto> RoomSeparators { get; set; } = new();

    /// <summary>Cavity barriers in the voids over ceilings and in roof spaces (round 127); null in files from before them.</summary>
    public List<CavityBarrierDto>? CavityBarriers { get; set; }

    /// <summary>Loads placed on the structure (round 236); null in files from before them, and where there are none.</summary>
    public List<PlacedLoadDto>? PlacedLoads { get; set; }
    /// <summary>The truss types and the trusses (round 237); missing in a file saved before them.</summary>
    public List<TrussTypeDto>? TrussTypes { get; set; }
    /// <summary>The profiled deck types (round 238); missing in a file saved before them.</summary>
    public List<DeckTypeDto>? DeckTypes { get; set; }
    /// <summary>The hollowcore unit types (round 239); missing in a file saved before them.</summary>
    public List<HollowcoreTypeDto>? HollowcoreTypes { get; set; }

    /// <summary>CLT panel types (round 240); null in files from before them.</summary>
    public List<CltTypeDto>? CltTypes { get; set; }
    public List<TrussDto>? Trusses { get; set; }

    /// <summary>Drafting views, and the detail lines and filled regions drawn in them and on plans; null in files from before them.</summary>
    /// <summary>What each view's rooms are coloured by, where they are; null for none.</summary>
    public List<ColourSchemeDto>? ColourSchemes { get; set; }

    /// <summary>The colours picked by hand for what rooms are coloured by; null for none.</summary>
    public List<ColourPickDto>? ColourPicks { get; set; }

    /// <summary>How the project is shared through a central model, and its worksets; null for one never shared.</summary>
    public WorksharingDto? Worksharing { get; set; }
    public List<DraftingViewDto>? DraftingViews { get; set; }
    public List<DetailLineDto>? DetailLines { get; set; }
    public List<FilledRegionDto>? FilledRegions { get; set; }

    /// <summary>The project's own fill patterns; null in files from before them.</summary>
    public List<FillPatternDto>? FillPatterns { get; set; }

    /// <summary>The project's own line styles; null in files from before them.</summary>
    public List<LineStyleDto>? LineStyles { get; set; }

    /// <summary>Details repeated along a line, in the views they are drawn in; null in files from before them.</summary>
    public List<RepeatingDetailDto>? RepeatingDetails { get; set; }

    /// <summary>Area plans split by hand: their area boundaries and areas; null in files from before them.</summary>
    public List<AreaBoundaryDto>? AreaBoundaries { get; set; }
    public List<AreaDto>? Areas { get; set; }

    /// <summary>Drawings imported from DWG or DXF files to work over. Missing from older files.</summary>
    public List<CadUnderlayDto>? CadUnderlays { get; set; }

    /// <summary>Pictures under the plan; missing in a file from before.</summary>
    public List<ImageUnderlayDto>? ImageUnderlays { get; set; }

    /// <summary>The models linked in: where each file is and where it goes; none in a file from before.</summary>
    public List<ModelLinkDto>? ModelLinks { get; set; }
    public List<ToposurfaceDto> Toposurfaces { get; set; } = new();
    public List<GroundRegionDto> GroundRegions { get; set; } = new();
    public List<SitePadDto> SitePads { get; set; } = new();
    public List<MassDto> Masses { get; set; } = new();
    public List<GroupDto> Groups { get; set; } = new();
    public List<PropertyLineDto> PropertyLines { get; set; } = new();
    public List<SpotElevationDto> SpotElevations { get; set; } = new();
    public List<BeamSystemDto> BeamSystems { get; set; } = new();

    /// <summary>The elements pinned where they are.</summary>
    public List<Guid> PinnedIds { get; set; } = new();

    /// <summary>The library's types and materials purged from the project, by kind and name, not to be brought back as it opens; null for none.</summary>
    public List<string>? PurgedLibrary { get; set; }

    /// <summary>Every element's phases where they are not the default - built new, never demolished - whatever kind it is.</summary>
    public List<ElementPhaseDto> ElementPhases { get; set; } = new();

    /// <summary>Each element's workset where it is not the first - for every kind, its own record carrying one or not; none in a file from before.</summary>
    public List<ElementWorksetDto>? ElementWorksets { get; set; }

    /// <summary>What the handover records of each asset that has anything recorded; none in a file from before.</summary>
    public List<ElementAssetDto>? ElementAssets { get; set; }

    /// <summary>The handover and the maintenance done since; none in a file from before, or where nothing is set.</summary>
    public HandoverDto? Handover { get; set; }

    /// <summary>The view filters, the design option sets and which elements are in an option.</summary>
    public List<ParameterFilterDto> ParameterFilters { get; set; } = new();
    public List<DesignOptionSetDto> DesignOptionSets { get; set; } = new();
    public List<OptionMemberDto> DesignOptionMembers { get; set; } = new();

    /// <summary>The project's own parameters, and their values on elements and types.</summary>
    public List<ProjectParameterDto> ProjectParameters { get; set; } = new();
    public List<ParameterValueDto> ParameterValues { get; set; } = new();

    /// <summary>The classification. Missing from older files, which open with the Uniclass starter set.</summary>
    public ClassificationDto? Classification { get; set; }
    public List<RoofWindowDto> RoofWindows { get; set; } = new();
    public List<ShaftOpeningDto> ShaftOpenings { get; set; } = new();
    public List<DownpipeDto> Downpipes { get; set; } = new();
    public List<RoofDrainDto> RoofDrains { get; set; } = new();
    public List<ChimneyDto> Chimneys { get; set; } = new();
    public List<PartDto> Parts { get; set; } = new();
    public List<WallFramingDto> WallFramings { get; set; } = new();
    public List<SlabFramingDto> SlabFramings { get; set; } = new();
    public List<PolygonWallDto> PolygonWalls { get; set; } = new();
    public List<WallOpeningDto> WallOpenings { get; set; } = new();

    public List<DoorTypeDto> DoorTypes { get; set; } = new();

    public List<WindowTypeDto> WindowTypes { get; set; } = new();

    public List<WallDto> Walls { get; set; } = new();

    public List<DoorDto> Doors { get; set; } = new();

    public List<WindowDto> Windows { get; set; } = new();

    public List<RoomDto> Rooms { get; set; } = new();

    /// <summary>Loadable component families and what has been placed from them. Missing from older files.</summary>
    public List<ComponentTypeDto> ComponentTypes { get; set; } = new();
    public List<ComponentDto> Components { get; set; } = new();

    /// <summary>The services' systems: the fittings on each and what feeds it. Missing from older files.</summary>
    public List<MepSystemDto>? Systems { get; set; }

    /// <summary>Architectural columns and their types. Missing from older files.</summary>
    public List<ColumnTypeDto> ColumnTypes { get; set; } = new();
    public List<ColumnDto> Columns { get; set; } = new();
    public List<FootingTypeDto> FootingTypes { get; set; } = new();
    public List<WallFootingDto> WallFootings { get; set; } = new();
    public List<PadFootingDto> PadFootings { get; set; } = new();
    public List<RaftDto>? Rafts { get; set; }
    public List<GroundBeamDto>? GroundBeams { get; set; }
    public List<PileDto>? Piles { get; set; }

    public List<SlabTypeDto> SlabTypes { get; set; } = new();

    public List<SlabDto> Slabs { get; set; } = new();

    public List<GridDto> Grids { get; set; } = new();

    public List<DimensionDto> Dimensions { get; set; } = new();

    public List<AngularDimensionDto> AngularDimensions { get; set; } = new();

    public List<RadialDimensionDto> RadialDimensions { get; set; } = new();

    public List<TagDto> Tags { get; set; } = new();

    public List<TextNoteDto> TextNotes { get; set; } = new();

    public List<SectionDto> Sections { get; set; } = new();

    public List<SheetDto> Sheets { get; set; } = new();

    /// <summary>The project's schedules. Missing from older files, which open with the schedules a project starts with.</summary>
    public List<ScheduleDto>? Schedules { get; set; }

    /// <summary>The clash tests and their clashes, the construction programme and the cost plan's additions; none in older files.</summary>
    public List<ClashTestDto>? ClashTests { get; set; }

    /// <summary>The issues raised about the model, BCF topics; none in older files.</summary>
    public List<IssueDto>? Issues { get; set; }
    public ConstructionScheduleDto? Construction { get; set; }
    public CostSettingsDto? CostSettings { get; set; }

    /// <summary>The revisions of the drawings, in order, and the clouds round what they changed.</summary>
    public List<RevisionDto> Revisions { get; set; } = new();
    public List<RevisionCloudDto> RevisionClouds { get; set; } = new();

    /// <summary>The project's keynotes. Missing from older files, which open with the starter set.</summary>
    public KeynoteTableDto? Keynotes { get; set; }
    public List<KeynoteTagDto> KeynoteTags { get; set; } = new();

    /// <summary>Views that leave something out. Missing from older files, where every view showed everything.</summary>
    public List<ViewSettingsDto> ViewSettings { get; set; } = new();

    /// <summary>The {3D} view: its camera, style, section box. Missing from older files, which open fitted round the model.</summary>
    public View3DDto? Default3D { get; set; }

    /// <summary>3D views kept by name: cameras, and copies of {3D}.</summary>
    public List<View3DDto> Views3D { get; set; } = new();

    public List<WalkthroughDto> Walkthroughs { get; set; } = new();

    public List<InteriorElevationDto> InteriorElevations { get; set; } = new();

    public List<CalloutDto> Callouts { get; set; } = new();

    /// <summary>Scope boxes, which plans are cropped to; none in a file from before round 228.</summary>
    public List<ScopeBoxDto>? ScopeBoxes { get; set; }

    public List<ViewTemplateDto> ViewTemplates { get; set; } = new();
}

/// <summary>A view template: what it is for, and each setting with whether it is included.</summary>
internal sealed class ViewTemplateDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Template";
    public string For { get; set; } = "Plan";
    public bool IncludeScale { get; set; } = true;
    public double Scale { get; set; } = 100;
    public bool IncludeDetailLevel { get; set; } = true;
    public string DetailLevel { get; set; } = "Medium";
    public bool IncludeWallFunctions { get; set; } = true;
    public List<string>? HiddenWallFunctions { get; set; }
    public bool IncludeJoinDisplay { get; set; } = true;
    public string JoinDisplay { get; set; } = "CleanAllWallJoins";
    public bool IncludeVisualStyle { get; set; } = true;
    public string VisualStyle { get; set; } = "HiddenLine";
    public bool IncludeHiddenKinds { get; set; } = true;
    public List<string>? HiddenKinds { get; set; }
    public bool IncludeFilters { get; set; } = true;
    public List<FilterOverrideDto>? Filters { get; set; }
    public bool IncludePhaseFilter { get; set; } = true;
    public string? PhaseFilter { get; set; }
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A callout: the view it is drawn on, and its box there.</summary>
internal sealed class CalloutDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Name { get; set; } = "Callout 1";
    public string ParentKind { get; set; } = "FloorPlan";
    public Guid ParentId { get; set; }
    public int ParentIndex { get; set; }
    public double MinX { get; set; }
    public double MinY { get; set; }
    public double MaxX { get; set; }
    public double MaxY { get; set; }
    public string? Planning { get; set; }
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A scope box: the storey it stands on, its box on plan, and how far it reaches up.</summary>
internal sealed class ScopeBoxDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Name { get; set; } = "Scope Box 1";
    public double MinX { get; set; }
    public double MinY { get; set; }
    public double MaxX { get; set; }
    public double MaxY { get; set; }
    public double Height { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A plan's crop: its box, whether it crops, and whether its box is drawn.</summary>
internal sealed class CropDto
{
    public double MinX { get; set; }
    public double MinY { get; set; }
    public double MaxX { get; set; }
    public double MaxY { get; set; }
    public bool Active { get; set; } = true;
    public bool Shown { get; set; } = true;
}

/// <summary>An interior elevation marker: where it stands, how it is turned, and which of its arrows are views.</summary>
internal sealed class InteriorElevationDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Name { get; set; } = "1";
    public double X { get; set; }
    public double Y { get; set; }
    public double Rotation { get; set; }
    public bool Up { get; set; } = true;
    public bool Right { get; set; } = true;
    public bool Down { get; set; } = true;
    public bool Left { get; set; } = true;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A 3D view: where it looks from, how it is drawn, its section box and what it leaves out.</summary>
internal sealed class View3DDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "{3D}";

    /// <summary>The eye's x, y, z, the target's x, y, z, and the field of view; null until first looked through.</summary>
    public List<double>? Camera { get; set; }

    public bool Perspective { get; set; } = true;
    public string? Style { get; set; }

    /// <summary>The section box's lowest corner then its highest, x, y, z each.</summary>
    public List<double>? SectionBox { get; set; }
    public bool SectionBoxOn { get; set; }

    public List<Guid>? HiddenLevels { get; set; }
    public List<string>? HiddenKinds { get; set; }
    public bool ShowGround { get; set; } = true;
    public bool ShowEdges { get; set; } = true;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A walkthrough: its path on its storey, the eye's height, and how it plays.</summary>
internal sealed class WalkthroughDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Name { get; set; } = "Walkthrough 1";
    public List<double>? Path { get; set; }
    public double EyeHeight { get; set; } = 1750;
    public int Frames { get; set; } = 300;
    public double FramesPerSecond { get; set; } = 15;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>What one view hides. The view is named the same way a viewport names it.</summary>
internal sealed class ViewSettingsDto
{
    /// <summary>"FloorPlan", "Section" or "Model3D".</summary>
    public string Kind { get; set; } = "FloorPlan";

    /// <summary>The level or section marker. Empty for the 3D view.</summary>
    public Guid TargetId { get; set; }

    /// <summary>Which of the views of what it shows: the side of an elevation, the arrow of an interior marker.</summary>
    public int Index { get; set; }

    public List<string> HiddenWallFunctions { get; set; } = new();

    /// <summary>The view's scale as the denominator of 1:n, when it has its own.</summary>
    public double? Scale { get; set; }

    /// <summary>The view's Wall Join Display, when not the default of cleaning every join.</summary>
    public string? JoinDisplay { get; set; }

    /// <summary>The view's detail level, where it has one of its own.</summary>
    public string? DetailLevel { get; set; }

    /// <summary>The view template governing the view, where one does.</summary>
    public Guid? Template { get; set; }

    /// <summary>Its phase and phase filter, where not new construction and Show All.</summary>
    public string? Phase { get; set; }
    public string? PhaseFilter { get; set; }

    /// <summary>The view filters added to it, in order.</summary>
    public List<FilterOverrideDto>? Filters { get; set; }

    /// <summary>The design option it shows of a set, where not the primary.</summary>
    public List<OptionChoiceDto>? Options { get; set; }

    /// <summary>How high over its floor a plan cuts, where set: none at its default, 1200 for a floor plan and 2300 for a ceiling plan.</summary>
    public double? CutHeight { get; set; }

    /// <summary>A plan's crop, where it has one, and the scope box it is set to, where one.</summary>
    public CropDto? Crop { get; set; }
    public Guid? ScopeBox { get; set; }
}

internal sealed class FilterOverrideDto
{
    public Guid FilterId { get; set; }
    public bool Visible { get; set; } = true;
    public string? Colour { get; set; }
    public bool Halftone { get; set; }
}

internal sealed class OptionChoiceDto
{
    public Guid Set { get; set; }
    public Guid Option { get; set; }
}

internal sealed class ElementWorksetDto
{
    public Guid ElementId { get; set; }
    public string Workset { get; set; } = string.Empty;
}

internal sealed class ElementPhaseDto
{
    public Guid ElementId { get; set; }
    public string Created { get; set; } = "New";
    public string? Demolished { get; set; }
}

internal sealed class ParameterFilterDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Filter";
    public List<string> Categories { get; set; } = new();
    public List<ScheduleFilterDto> Rules { get; set; } = new();
    public bool MatchAny { get; set; }
}

internal sealed class DesignOptionSetDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Option Set";
    public List<DesignOptionDto> Options { get; set; } = new();
}

internal sealed class DesignOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Option";
    public bool IsPrimary { get; set; }
}

internal sealed class OptionMemberDto
{
    public Guid ElementId { get; set; }
    public Guid OptionId { get; set; }
}

internal sealed class ProjectParameterDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Parameter";
    public string DataType { get; set; } = "Text";
    public string Binding { get; set; } = "Instance";
    public string Group { get; set; } = "IdentityData";
    public List<string> Categories { get; set; } = new();
    public bool Shared { get; set; }
    public string? SharedGroup { get; set; }
    public string? Description { get; set; }
}

/// <summary>A project parameter's value on an element or a type: as text, a number, a whole number, yes or no, or money.</summary>
internal sealed class ParameterValueDto
{
    public Guid OwnerId { get; set; }
    public Guid ParameterId { get; set; }
    public string Kind { get; set; } = "Text";
    public string? Text { get; set; }
    public double? Number { get; set; }
    public bool? Flag { get; set; }
}

internal sealed class ClassificationDto
{
    public string System { get; set; } = "Uniclass 2015";
    public string? Edition { get; set; }
    public List<ClassificationEntryDto> Entries { get; set; } = new();
}

internal sealed class ClassificationEntryDto
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
}

/// <summary>
/// A drawing sheet and the views placed on it. The views are stored as references, never as
/// drawings, so a reopened sheet is a cut of the building as it is now.
/// </summary>
internal sealed class SheetDto
{
    public Guid Id { get; set; }

    public string Number { get; set; } = "A-101";
    public string Name { get; set; } = "Unnamed";

    public string PaperSize { get; set; } = "A1";
    public string Orientation { get; set; } = "Landscape";

    public string DrawnBy { get; set; } = string.Empty;
    public string CheckedBy { get; set; } = string.Empty;
    public string Revision { get; set; } = "P1";
    public DateTime? IssuedOn { get; set; }

    /// <summary>Revisions put on the sheet by hand.</summary>
    public List<Guid> RevisionIds { get; set; } = new();

    public List<ViewportDto> Viewports { get; set; } = new();

    /// <summary>The pictures on it, each whole; none in a file from before.</summary>
    public List<SheetImageDto>? Images { get; set; }

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

internal sealed class SheetImageDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Image";
    public byte[]? Data { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public bool ShowTitle { get; set; } = true;
    public string? Title { get; set; }
}

internal sealed class ViewportDto
{
    public Guid Id { get; set; }

    /// <summary>"FloorPlan", "Section" or "Schedule".</summary>
    public string Kind { get; set; } = "FloorPlan";

    /// <summary>The level or section marker shown. Empty for a schedule.</summary>
    public Guid TargetId { get; set; }

    public string ScheduleName { get; set; } = string.Empty;

    /// <summary>Which of the views of what it shows: the side of an elevation, the arrow of an interior marker.</summary>
    public int Index { get; set; }

    /// <summary>Millimetres from the sheet's bottom-left corner.</summary>
    public double X { get; set; }
    public double Y { get; set; }

    /// <summary>The scale denominator: 100 means 1:100.</summary>
    public double Scale { get; set; } = 100;

    public bool ShowTitle { get; set; } = true;
    public string TitleOverride { get; set; } = string.Empty;

    /// <summary>Its number on the sheet; missing from older files, where the views are numbered as they come.</summary>
    public string? DetailNumber { get; set; }

    /// <summary>A north point, a scale bar and a note under the title: a planning drawing's, or any view's.</summary>
    public bool ShowNorth { get; set; }
    public bool ShowScaleBar { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// A section marker. Only the cut line, which way it looks and how far it sees are stored -
/// the drawing itself is produced by cutting the model whenever the section is opened, so
/// there is nothing here that could be saved out of date.
/// </summary>
internal sealed class SectionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }

    public string Name { get; set; } = "A";

    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }

    public bool Flipped { get; set; }
    public double ViewDepth { get; set; } = 20000;

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

/// <summary>
/// One end of a dimension. The reference is what makes it follow the model; the point is
/// kept so a dimension whose reference has gone still knows where it was.
/// </summary>
internal sealed class DimensionEndDto
{
    public Guid ElementId { get; set; }
    public string Anchor { get; set; } = "Point";
    public double X { get; set; }
    public double Y { get; set; }
}

/// <summary>A dimension style.</summary>
internal sealed class DimensionTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Linear";
    public string Tick { get; set; } = "Tick";
    public double TextSize { get; set; } = 2.5;
    public double TextOffset { get; set; } = 1;
    public bool TextAlongLine { get; set; } = true;
    public double WitnessGap { get; set; } = 2;
    public double WitnessExtension { get; set; } = 2;
    public double LineExtension { get; set; } = 2;
    public string Units { get; set; } = "Millimetres";
    public int Decimals { get; set; }
    public bool ShowUnits { get; set; }
    public int AngleDecimals { get; set; }
}

internal sealed class RevisionDto
{
    public Guid Id { get; set; }
    public string Numbering { get; set; } = "Preliminary";
    public DateTime? Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string IssuedTo { get; set; } = string.Empty;
    public string IssuedBy { get; set; } = string.Empty;
    public bool Issued { get; set; }
    public string Visibility { get; set; } = "CloudsAndTags";
}

internal sealed class RevisionCloudDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid RevisionId { get; set; }
    public List<double> Outline { get; set; } = new();
    public double? TagX { get; set; }
    public double? TagY { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

internal sealed class KeynoteTableDto
{
    public string Source { get; set; } = string.Empty;
    public List<KeynoteEntryDto> Entries { get; set; } = new();
}

internal sealed class KeynoteEntryDto
{
    public string Key { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string? Parent { get; set; }
}

internal sealed class KeynoteTagDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Source { get; set; } = "Element";
    public Guid TargetId { get; set; }
    public Guid MaterialId { get; set; }
    public string Key { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public double? LeaderX { get; set; }
    public double? LeaderY { get; set; }
    public string Display { get; set; } = "Key";
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

/// <summary>A schedule: what it reports, how, and what it works out and colours.</summary>
internal sealed class ScheduleDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Schedule";
    public string Category { get; set; } = "Walls";
    public List<string> Fields { get; set; } = new();
    public List<ScheduleFilterDto> Filters { get; set; } = new();
    /// <summary>A file from before round 233's single sort and group, read into <see cref="Sorting"/>; not written now.</summary>
    public string? SortBy { get; set; }
    public bool? SortDescending { get; set; }
    public string? GroupBy { get; set; }

    /// <summary>The sort levels, in order; missing in a file from before them.</summary>
    public List<ScheduleSortDto>? Sorting { get; set; }
    public bool ShowTotals { get; set; } = true;

    /// <summary>What the grand total line says, and what it calls itself; missing where as a schedule starts.</summary>
    public string? GrandTotalShows { get; set; }
    public string? GrandTotalTitle { get; set; }
    public bool Itemize { get; set; } = true;

    /// <summary>Whether the linked models' elements are rows too; missing where not.</summary>
    public bool? IncludeLinks { get; set; }
    public List<string> NotTotalled { get; set; } = new();
    public List<CalculatedFieldDto> Calculated { get; set; } = new();
    public List<ConditionalFormatDto> Formats { get; set; } = new();
    public bool ShowFormatsOnSheets { get; set; }

    /// <summary>A key schedule's key name and its keys; missing for a schedule of elements.</summary>
    public string? KeyName { get; set; }
    public List<ScheduleKeyDto>? Keys { get; set; }
}

/// <summary>One key of a key schedule: its name and the value it gives each field.</summary>
internal sealed class ScheduleKeyDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, string> Values { get; set; } = new();
}

/// <summary>One level of a schedule's sorting: its field and way, and whether its groups are headed, footed and spaced.</summary>
internal sealed class ScheduleSortDto
{
    public string Field { get; set; } = string.Empty;
    public bool Descending { get; set; }
    public bool Header { get; set; }
    public bool Footer { get; set; }
    public string? FooterShows { get; set; }
    public bool BlankLine { get; set; }
}

internal sealed class ScheduleFilterDto
{
    public string Field { get; set; } = string.Empty;
    public string Comparison { get; set; } = "Equals";
    public string Value { get; set; } = string.Empty;
}

internal sealed class CalculatedFieldDto
{
    public string Name { get; set; } = "Calculated";
    public string Kind { get; set; } = "Number";
    public string Formula { get; set; } = string.Empty;
    public string PercentageOf { get; set; } = string.Empty;
    public bool ByGroup { get; set; }
}

internal sealed class ConditionalFormatDto
{
    public string Field { get; set; } = string.Empty;
    public string Test { get; set; } = "LessThan";
    public string Value { get; set; } = string.Empty;
    public string Value2 { get; set; } = string.Empty;
    public string Background { get; set; } = "F8C8C8";
}

/// <summary>A type's identity, by its id.</summary>
internal sealed class TypeIdentityDto
{
    public Guid Id { get; set; }
    public string? TypeMark { get; set; }
    public string? AssemblyCode { get; set; }
    public string? Keynote { get; set; }
    public string? Manufacturer { get; set; }
    public string? Url { get; set; }
    public string? Description { get; set; }
    public decimal Cost { get; set; }
    public string? ClassificationCode { get; set; }
    public string? ModelNumber { get; set; }
    public double? PartsWarranty { get; set; }
    public double? LabourWarranty { get; set; }
    public string? WarrantyGuarantor { get; set; }
    public double? ExpectedLife { get; set; }
}

/// <summary>What the handover records of an asset: its serial number, bar code and dates (yyyy-MM-dd).</summary>
internal sealed class ElementAssetDto
{
    public Guid ElementId { get; set; }
    public string? SerialNumber { get; set; }
    public string? BarCode { get; set; }
    public string? InstalledOn { get; set; }
    public string? WarrantyStart { get; set; }
}

/// <summary>The handover: the day it was handed over, whether it is let or flats, and the work done since.</summary>
internal sealed class HandoverDto
{
    public string? HandedOver { get; set; }
    public bool Let { get; set; }
    public bool Flats { get; set; }
    public List<MaintenanceRecordDto> Done { get; set; } = new();
}

internal sealed class MaintenanceRecordDto
{
    public Guid Id { get; set; }
    public Guid ElementId { get; set; }
    public string TaskId { get; set; } = string.Empty;
    public string On { get; set; } = string.Empty;
    public string? By { get; set; }
    public string? Notes { get; set; }
}

/// <summary>An angular dimension: its two lines and a point its arc passes through.</summary>
internal sealed class AngularDimensionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid TypeId { get; set; }
    public DimensionEndDto First { get; set; } = new();
    public DimensionEndDto Second { get; set; } = new();
    public double X { get; set; }
    public double Y { get; set; }
    public string Override { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A radius, diameter or arc-length dimension: the curved wall's line it measures, and where it was placed.</summary>
internal sealed class RadialDimensionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid TypeId { get; set; }
    public string Kind { get; set; } = "Radius";
    public DimensionEndDto Target { get; set; } = new();
    public double X { get; set; }
    public double Y { get; set; }
    public string Override { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class DimensionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }

    /// <summary>Its style; missing from older files, where every dimension takes the project's first.</summary>
    public Guid TypeId { get; set; }

    public DimensionEndDto Start { get; set; } = new();
    public DimensionEndDto End { get; set; } = new();

    /// <summary>A string's references between its ends.</summary>
    public List<DimensionEndDto>? Between { get; set; }

    public double Offset { get; set; } = 600;
    public string Override { get; set; } = string.Empty;

    /// <summary>Whether it is locked, and the length it is kept at; missing where it is not.</summary>
    public bool? Locked { get; set; }
    public double? LockedLength { get; set; }

    /// <summary>Whether a string is held equal (EQ), and what it reads; missing where it is not.</summary>
    public bool? Equal { get; set; }
    public string? EqualityDisplay { get; set; }

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

internal sealed class TagDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid TargetId { get; set; }

    public string Field { get; set; } = "Mark";
    public double X { get; set; }
    public double Y { get; set; }
    public bool ShowLeader { get; set; } = true;

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

internal sealed class TextNoteDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }

    public string Text { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }

    public double? LeaderX { get; set; }
    public double? LeaderY { get; set; }

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

/// <summary>
/// A setting-out gridline. It carries no level, because a grid belongs to the building
/// rather than to a storey - that is what lets storeys be lined up against each other.
/// </summary>
internal sealed class GridDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }

    public bool BubbleAtStart { get; set; } = true;
    public bool BubbleAtEnd { get; set; } = true;

    /// <summary>The linked model's gridline it follows; missing for one of its own.</summary>
    public MonitorDto? Monitor { get; set; }

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
}

/// <summary>
/// A floor, ceiling or roof build-up. <see cref="Kind"/> says which, so the three share one
/// array rather than three identical ones.
/// </summary>
internal sealed class SlabTypeDto
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = "Floor";
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Keynote { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }

    public string Function { get; set; } = "Architectural";
    public string FireRating { get; set; } = string.Empty;

    /// <summary>A floor separating dwellings - a compartment floor; none in a file from before.</summary>
    public bool? Separating { get; set; }

    /// <summary>The Robust Detail a separating floor is built to - none in older files.</summary>
    public string? RobustDetail { get; set; }
    public double AcousticRating { get; set; }

    /// <summary>A floor's impact sound, L'nT,w, dB; none in older files.</summary>
    public double ImpactRating { get; set; }
    public double HeatTransferCoefficient { get; set; }
    public string CoarseScaleFillColour { get; set; } = "#7A828E";

    /// <summary>A roof type of sloped glazing: its bars' spacings up and across the slope, their size and material, and its glass's g; missing for any other.</summary>
    public bool? SlopedGlazing { get; set; }
    public double? UpBarSpacing { get; set; }
    public double? CrossBarSpacing { get; set; }
    public double? GlazingBarWidth { get; set; }
    public double? GlazingBarDepth { get; set; }
    public Guid? GlazingBarMaterialId { get; set; }
    public double? GlazingBarMass { get; set; }
    public double? SolarHeatGainCoefficient { get; set; }

    public List<MaterialLayerDto> Layers { get; set; } = new();
}

/// <summary>A placed floor, ceiling or roof, with the outline that was sketched for it.</summary>
internal sealed class SlabDto
{
    /// <summary>Its bars, as written; missing for none (round 181).</summary>
    public string? BottomBars { get; set; }
    public string? TopBars { get; set; }
    public string? TopBarEnds { get; set; }

    public Guid Id { get; set; }

    /// <summary>The linked model's floor it follows; none in older files, or for one of its own.</summary>
    public ElementMonitorDto? Monitor { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public string Kind { get; set; } = "Floor";

    public double HeightOffset { get; set; }

    /// <summary>Outline vertices, flattened as x, y, x, y - compact and obvious in the file.</summary>
    public List<double> Boundary { get; set; } = new();

    /// <summary>
    /// For a roof, what each boundary edge does: one entry per edge, in the boundary's order.
    /// Empty on a floor or a ceiling, and on a roof saved before roofs could be pitched -
    /// which reads back as the flat roof it was.
    /// </summary>
    public List<RoofEdgeDto> RoofEdges { get; set; } = new();

    /// <summary>For a roof, how far above its base it is cut off flat. 0 lets it run to its ridge.</summary>
    public double RoofCutoff { get; set; }

    /// <summary>For a roof, the level its cutoff is measured from; null measures it from the roof's base.</summary>
    public Guid? RoofCutoffLevelId { get; set; }

    /// <summary>For a roof, how its eaves are cut. Absent in older files, which were all plumb cut.</summary>
    public string RoofRafterCut { get; set; } = "PlumbCut";

    /// <summary>Where a roof picked from walls bears on them: Truss or Rafter.</summary>
    public string RoofBearing { get; set; } = "Truss";

    /// <summary>The roof this one is joined to - Join Roof - or null.</summary>
    public Guid? RoofJoinedTo { get; set; }

    /// <summary>The dormers this roof is opened for.</summary>
    public List<Guid>? RoofDormerOpenings { get; set; }

    /// <summary>When the roof is a dormer's, made by the Dormer tool: what it was made as, and its walls.</summary>
    public RoofDormerDto? RoofDormer { get; set; }

    /// <summary>Holes drawn in the roof's sketch.</summary>
    public List<RoofOpeningDto>? RoofOpenings { get; set; }

    /// <summary>Holes sketched in a floor's or ceiling's outline, each flattened as x, y, x, y.</summary>
    public List<List<double>>? Holes { get; set; }

    /// <summary>A floor's span direction, degrees; null where none is given.</summary>
    public double? SpanDirection { get; set; }

    /// <summary>How a floor goes into the analytical model; missing where by its build-up.</summary>
    public string? AnalyseAs { get; set; }

    public double RoofFasciaDepth { get; set; } = 150;
    public bool RoofHighLevelVents { get; set; }

    /// <summary>For a roof, its solar array's peak power, kWp, and overshading; none in a file from before.</summary>
    public double? RoofSolarPeakPower { get; set; }
    public string? RoofSolarOvershading { get; set; }
    public double RoofDrainageFall { get; set; } = 40;

    /// <summary>For a flat roof, its shape edited: points raised as x, y, rise, and split lines as x1, y1, x2, y2; none where not.</summary>
    public List<double[]>? RoofShapePoints { get; set; }
    public List<double[]>? RoofSplitLines { get; set; }

    /// <summary>For a roof, the slope arrows drawn in its sketch.</summary>
    public List<RoofArrowDto> RoofArrows { get; set; } = new();

    /// <summary>For a roof by extrusion, its profile and how far it runs; null for a roof by footprint.</summary>
    public RoofExtrusionDto? RoofExtrusion { get; set; }

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
}

/// <summary>A roof by extrusion: the line its profile is drawn on, the profile, and where it runs across that line.</summary>
internal sealed class RoofExtrusionDto
{
    public double OriginX { get; set; }
    public double OriginY { get; set; }
    public double DirectionX { get; set; } = 1;
    public double DirectionY { get; set; }

    /// <summary>Profile points as distance along, height above base: along, height, along, height.</summary>
    public List<double> Profile { get; set; } = new();

    /// <summary>How far each line of the profile bows into an arc; zero, or missing, for a straight one.</summary>
    public List<double>? Sagittas { get; set; }

    public double Start { get; set; }
    public double End { get; set; }
}

/// <summary>A slope arrow drawn in a roof's sketch: where it runs, and how its slope is given.</summary>
internal sealed class RoofArrowDto
{
    public double TailX { get; set; }
    public double TailY { get; set; }
    public double HeadX { get; set; }
    public double HeadY { get; set; }
    public bool ByHeights { get; set; }
    public double SlopeDegrees { get; set; } = 30;
    public double TailOffset { get; set; }
    public double HeadOffset { get; set; }
}

/// <summary>What a roof does at one edge of its footprint: the whole shape of a roof is this, per edge.</summary>
internal sealed class RoofEdgeDto
{
    /// <summary>Which edge it is, for a fascia or gutter along it; absent in older files.</summary>
    public Guid? Id { get; set; }

    public bool DefinesSlope { get; set; }
    public double SlopeDegrees { get; set; } = 30;
    public double PlateOffset { get; set; }

    /// <summary>The wall the edge was picked from, which it follows; null for a drawn edge.</summary>
    public Guid? WallId { get; set; }

    /// <summary>The gridline a locked edge follows, and how far to its left; missing where none.</summary>
    public Guid? GridId { get; set; }
    public double? GridOffset { get; set; }

    /// <summary>The floor, ceiling or roof whose edge a locked edge follows - which edge, how many corners it had, that roof edge's id - and how far to its left; missing where none.</summary>
    public Guid? SlabId { get; set; }
    public int? SlabEdgeIndex { get; set; }
    public int? SlabCorners { get; set; }
    public Guid? SlabEdgeId { get; set; }
    public double? SlabOffset { get; set; }

    public bool OnLeftOfWall { get; set; }
    public double Overhang { get; set; }
    public bool ExtendToCore { get; set; }

    /// <summary>The arc of the outline this edge is one straight piece of; null for a straight edge.</summary>
    public Guid? ArcId { get; set; }
}

/// <summary>One type of architectural column: its shape, size and what it is made of.</summary>
internal sealed class ColumnTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Shape { get; set; } = "Rectangular";

    public double Width { get; set; }
    public double Depth { get; set; }

    public Guid MaterialId { get; set; }
    public string CoarseScaleFillColour { get; set; } = string.Empty;

    /// <summary>A section drawn in the column editor: the outline first, then any holes in it.</summary>
    public List<List<double>>? ProfileLoops { get; set; }

    /// <summary>Type-wide offsets of the base and top. Absent in older files, where they were nothing.</summary>
    public double OffsetBase { get; set; }
    public double OffsetTop { get; set; }

    /// <summary>What the column does on the way up. Absent in older files, where it did nothing.</summary>
    public double TopScale { get; set; } = 1;
    public double Twist { get; set; }
    public double SlantAcross { get; set; }
    public double SlantAlong { get; set; }
    public int Flutes { get; set; }
    public double FluteDepth { get; set; } = 25;
    public double BaseHeight { get; set; }
    public double BaseSpread { get; set; } = 0.18;
    public double CapitalHeight { get; set; }
    public double CapitalSpread { get; set; } = 0.22;

    /// <summary>A structural column type's: its section's flanges, web or wall, what it is made of, its fire rating and protection. Absent in older files, where every column was architectural.</summary>
    public bool Structural { get; set; }
    public string? StructuralMaterial { get; set; }
    public double FlangeThickness { get; set; }
    public double WebThickness { get; set; }
    public double WallThickness { get; set; }
    public string? FireRating { get; set; }
    public bool PreservativeTreated { get; set; }
    public bool RustProtected { get; set; } = true;

    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Keynote { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }
}

/// <summary>
/// An architectural column. Its height is not stored: the constraints and attachments that
/// decide it are, so a column reopened against a roof is as high as that roof is now.
/// </summary>
internal sealed class ColumnDto
{
    /// <summary>Its bars, as written; missing for none (round 181).</summary>
    public string? Bars { get; set; }
    public string? Links { get; set; }

    /// <summary>Its base plate and holding-down bolts, as written; missing for none (round 182).</summary>
    public string? BasePlate { get; set; }

    public Guid Id { get; set; }

    /// <summary>The linked model's column it follows; none in a file from before, or for one of its own.</summary>
    public ElementMonitorDto? Monitor { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }

    public double LocationX { get; set; }
    public double LocationY { get; set; }
    public double Rotation { get; set; }

    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; } = 3000;

    /// <summary>Whether it is a structural column. Absent in older files, where none was.</summary>
    public bool Structural { get; set; }

    public Guid? TopAttachedTo { get; set; }
    public Guid? BaseAttachedTo { get; set; }

    /// <summary>Whether it comes along when the grid it stands on moves. Absent in older files, where it did.</summary>
    public bool MovesWithGrids { get; set; } = true;

    /// <summary>Whether it takes its area out of the room it stands in. Absent in older files, where it did.</summary>
    public bool RoomBounding { get; set; } = true;

    /// <summary>Whether walls are taken out of it. Absent in older files, where they were not.</summary>
    public bool CutByWalls { get; set; } = true;

    /// <summary>How it sits against the walls. Absent in older files, where it was freestanding.</summary>
    public string Placement { get; set; } = "Freestanding";
    public string PlacementFace { get; set; } = "Interior";

    public string TopAttachmentStyle { get; set; } = "CutColumn";
    public string BaseAttachmentStyle { get; set; } = "CutColumn";

    public double OffsetFromAttachmentAtTop { get; set; }
    public double OffsetFromAttachmentAtBase { get; set; }

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
    public string? PhaseDemolished { get; set; }
}

/// <summary>One type of a loadable component family: its category, form, size and placement.</summary>
internal sealed class ComponentTypeDto
{
    /// <summary>What it is made of, as said; missing for nothing said (round 184).</summary>
    public string? MadeOf { get; set; }

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Furniture";
    public string Form { get; set; } = "Box";
    public string Placement { get; set; } = "Freestanding";

    public double Width { get; set; }
    public double Depth { get; set; }
    public double Height { get; set; }
    public double DefaultElevation { get; set; }

    /// <summary>Whether one put down near a wall backs onto it; none in a file from before, to go by its form.</summary>
    public bool? AgainstWall { get; set; }

    /// <summary>A shower's glass: none, alcove, corner or walk-in.</summary>
    public string? Enclosure { get; set; }

    /// <summary>An extract fan's or cooker hood's extract rate, l/s; none in a file from before.</summary>
    public double? ExtractRate { get; set; }

    /// <summary>A light's efficacy, lm/W; none in a file from before.</summary>
    public double? Efficacy { get; set; }

    /// <summary>A tree's water demand, and its stem's diameter; none in a file from before.</summary>
    public string? WaterDemand { get; set; }

    public double? StemDiameter { get; set; }

    /// <summary>A tree's or shrub's botanical name and the size it is planted at, as said; none where not said (round 261).</summary>
    public string? BotanicalName { get; set; }

    public string? NurserySize { get; set; }

    /// <summary>A boiler's hot water, where it heats a cylinder's rather than its own as a combi; none for a combi.</summary>
    public string? HotWater { get; set; }

    /// <summary>What Approved Document G's water efficiency calculator counts of it; none in a file from before.</summary>
    public double? FlowRate { get; set; }
    public double? FlushVolume { get; set; }
    public double? PartFlushVolume { get; set; }
    public double? Capacity { get; set; }
    public double? WaterPerUse { get; set; }

    /// <summary>An access point's kind: a rodding eye, an access fitting, an inspection chamber or a manhole.</summary>
    public string? Access { get; set; }

    /// <summary>A heat recovery unit's airflow, available pressure and efficiency, a fan coil unit's air and a chilled beam's primary air; none in a file from before.</summary>
    public double? Airflow { get; set; }
    public double? AvailablePressure { get; set; }
    public double? HeatRecovery { get; set; }

    /// <summary>What the energy rating takes: a fan's specific fan power, a heat source's seasonal efficiencies, a cylinder's declared loss; none in a file from before.</summary>
    public double? SpecificFanPower { get; set; }
    public double? SpaceEfficiency { get; set; }
    public double? WaterEfficiency { get; set; }
    public double? StandingLoss { get; set; }

    /// <summary>A valve's pressure loss at its rated airflow, a fan's continuous rate, a background ventilator's equivalent area; none in a file from before.</summary>
    public double? PressureLoss { get; set; }
    public double? RatedAirflow { get; set; }
    public double? ContinuousRate { get; set; }
    public double? VentArea { get; set; }

    /// <summary>What it draws from its circuit, W; a light's lumens, how it spreads them and its photometric data; a consumer unit's ways, supply and Ze - none in a file from before.</summary>
    public double? Load { get; set; }
    public double? Lumens { get; set; }
    public string? Distribution { get; set; }
    public PhotometryDto? Photometry { get; set; }
    public int? Ways { get; set; }
    public double? SupplyRating { get; set; }
    public double? ExternalImpedance { get; set; }
    public bool? SurgeProtection { get; set; }
    public int? Phases { get; set; }

    /// <summary>A surface water outfall to a combined sewer; missing for any other.</summary>
    public bool? CombinedSewer { get; set; }

    /// <summary>A boiler's fuel - none for gas; an oil tank's being bunded.</summary>
    public string? Fuel { get; set; }
    public bool? Bunded { get; set; }

    /// <summary>An electric vehicle charge point's or future connection's outlets, and a charge point's tethered cable; none in a file from before.</summary>
    public int? Outlets { get; set; }
    public bool? Tethered { get; set; }

    /// <summary>A light switched by a dusk to dawn timer or by motion (Approved Document M 2.14c); none in a file from before.</summary>
    public bool? AutoSwitched { get; set; }

    /// <summary>A WC's seat height; none in a file from before, or where it is taken from its size.</summary>
    public double? SeatHeight { get; set; }

    /// <summary>A counter's knee recess under its front; none in a file from before, or where it has none.</summary>
    public double? KneeRecess { get; set; }

    /// <summary>What it heats with: its heat output, a radiator's exponent, a floor's output and pipe spacing; none in a file from before.</summary>
    public double? HeatOutput { get; set; }

    /// <summary>A heat pump's, chiller's, fan coil unit's or chilled beam's cooling capacity, W; none in a file from before, or where it only heats.</summary>
    public double? CoolingOutput { get; set; }

    /// <summary>A chiller's seasonal energy efficiency ratio (an absorption chiller's EER) and its kind; none for anything else, or in a file from before.</summary>
    public double? Seer { get; set; }
    public string? ChillerKind { get; set; }

    /// <summary>A VAV box's least airflow, l/s; an air handling unit's outdoor air share, its safeguard for what it recirculates, its HEPA filters and humidifier - none in a file from before.</summary>
    public double? MinimumAirflow { get; set; }
    public double? OutdoorAirShare { get; set; }
    public string? Safeguard { get; set; }
    public bool? Hepa { get; set; }
    public bool? Humidifier { get; set; }

    /// <summary>What a gas appliance takes in as gas, W gross; none for one that burns none - or in a file from before, where a template type takes its own.</summary>
    public double? GasInput { get; set; }
    public string? Flue { get; set; }

    /// <summary>A sprinkler's listing - the side of the square it covers, mm, its K-factor, l/min/bar½, and its temperature rating, °C - and a sprinkler valve set's supply pressure, bar.</summary>
    public double? Coverage { get; set; }
    public double? KFactor { get; set; }

    /// <summary>A visible alarm's candela, and a heat detector's listed spacing, mm; none in a file from before, where a template type takes its own (round 250).</summary>
    public double? Candela { get; set; }
    public double? ListedSpacing { get; set; }

    /// <summary>A sounder's sound output, dB(A) at 1 m; none in a file from before, where a template type takes its own (round 257).</summary>
    public double? SoundOutput { get; set; }
    public double? Temperature { get; set; }
    public double? SupplyPressure { get; set; }
    public double? HeatExponent { get; set; }
    public double? FloorOutput { get; set; }
    public double? FloorOutputLimit { get; set; }
    public double? PipeSpacing { get; set; }

    /// <summary>A family of your own's solids, in its box.</summary>
    public List<ComponentSolidDto>? Solids { get; set; }

    /// <summary>A family of your own's 3D model, in its box.</summary>
    public ComponentMeshDto? Mesh { get; set; }

    /// <summary>A family of your own's parameters, with this type's values; none written where it has none.</summary>
    public List<FamilyParameterDto>? Parameters { get; set; }

    /// <summary>What a family of your own's Width, Depth or Height is worked out from, by name; none where none is.</summary>
    public Dictionary<string, string>? SizeFormulas { get; set; }

    public Guid MaterialId { get; set; }
    public string Colour { get; set; } = string.Empty;

    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Keynote { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }
}

/// <summary>A component placed in the model: where it stands, which way it faces, what carries it.</summary>
internal sealed class ComponentDto
{
    public Guid Id { get; set; }

    /// <summary>The linked model's fixture it follows; none in older files, or for one of its own.</summary>
    public ElementMonitorDto? Monitor { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }

    public double LocationX { get; set; }
    public double LocationY { get; set; }
    public double Rotation { get; set; }
    public double Elevation { get; set; }

    /// <summary>The face carrying it: a wall, or a floor, ceiling or roof.</summary>
    public Guid HostId { get; set; }

    /// <summary>What it was called when only a wall could carry one.</summary>
    public Guid HostWallId { get; set; }

    public bool FlipFacing { get; set; }

    /// <summary>Whether it is the mirror image of its family.</summary>
    public bool FlipHand { get; set; }

    /// <summary>The floor or flat roof it stands on, its elevation from that slab's top.</summary>
    public Guid? StandsOn { get; set; }

    /// <summary>A parking space's: whom it is for - a dwelling, or the premises that are not one; none in older files.</summary>
    public string? AssignedTo { get; set; }

    /// <summary>One of a family of your own: its own values of the family's instance parameters, by name; none where it has none.</summary>
    public Dictionary<string, double>? FamilyValues { get; set; }

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
    public string? PhaseDemolished { get; set; }
}

/// <summary>
/// A room. Only where it is and what it is called are stored: its shape, area and volume are
/// traced from the walls when the project is opened, so they can never be saved stale.
/// </summary>
internal sealed class RoomDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }

    public double LocationX { get; set; }
    public double LocationY { get; set; }

    public string Name { get; set; } = "Room";
    public string Number { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;

    /// <summary>The dwelling the room is in; none in older files.</summary>
    public string? Dwelling { get; set; }
    public string Occupancy { get; set; } = string.Empty;
    public int OccupantCount { get; set; }

    public double BaseOffset { get; set; }
    public double UpperLimitOffset { get; set; } = 3000;

    public string FloorFinish { get; set; } = string.Empty;
    public string WallFinish { get; set; } = string.Empty;
    public string CeilingFinish { get; set; } = string.Empty;
    public string BaseFinish { get; set; } = string.Empty;
    public string? ClassificationCode { get; set; }

    /// <summary>The temperature it is heated to where set, °C, and whether it is not heated; none by its use.</summary>
    public double? DesignTemperature { get; set; }
    public bool? Unheated { get; set; }

    /// <summary>The background noise in it that lasts, dB(A), where given (round 257).</summary>
    public double? BackgroundNoise { get; set; }

    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
}

internal sealed class ComponentSolidDto
{
    public string Name { get; set; } = string.Empty;
    public string Shape { get; set; } = "Box";
    public string Finish { get; set; } = "Body";
    public double From { get; set; }
    public double To { get; set; }
    public double Back { get; set; }
    public double Front { get; set; }
    public double Bottom { get; set; }
    public double Top { get; set; }

    // Written only for what has them: a sketch's plane, outline and path, a void, formulas.
    public string? Plane { get; set; }
    public List<double>? Profile { get; set; }
    public List<double>? Path { get; set; }
    public bool? ClosedPath { get; set; }
    public bool? Void { get; set; }

    /// <summary>For a void, what it cuts where not everything it reaches: OwnSolids, or FixedTo (round 231).</summary>
    public string? VoidCuts { get; set; }
    public Dictionary<string, string>? Formulas { get; set; }

    /// <summary>How much each side of its outline or section, and each stretch of its path, bows into an arc; none where none does.</summary>
    public List<double>? ProfileBulges { get; set; }
    public List<double>? PathBulges { get; set; }

    /// <summary>An extrusion's holes; none where it has none.</summary>
    public List<SketchLoopDto>? Holes { get; set; }
}

/// <summary>A hole through an extrusion: its corners as pairs of numbers, fractions of its box, and how much each side bows.</summary>
internal sealed class SketchLoopDto
{
    public List<double> Points { get; set; } = new();
    public List<double>? Bulges { get; set; }
}

/// <summary>A family's parameter: its name, what it holds, a type's value of it, and the formula it is worked out by, if any.</summary>
internal sealed class FamilyParameterDto
{
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "Length";
    public double Value { get; set; }
    public string? Formula { get; set; }

    /// <summary>Whether each component has its own value of it; written only where it does.</summary>
    public bool? Instance { get; set; }
}

/// <summary>A family's 3D model, packed: its corners as 32-bit floats and its triangles and edges as 32-bit indices, each in base 64.</summary>
internal sealed class ComponentMeshDto
{
    public string Source { get; set; } = string.Empty;
    public string Positions { get; set; } = string.Empty;
    public string Triangles { get; set; } = string.Empty;
    public string Edges { get; set; } = string.Empty;
}

/// <summary>A project's energy settings; none in a file from before.</summary>
internal sealed class RenderDto
{
    public string? Date { get; set; }
    public string? Time { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? UtcOffset { get; set; }
    public string? Summer { get; set; }
    public string? Sky { get; set; }
    public string? Quality { get; set; }
    public int Width { get; set; } = 1600;
    public int Height { get; set; } = 900;
    public double Exposure { get; set; }

    /// <summary>Whether the model's lights are on: Auto, On or Off; missing for Auto.</summary>
    public string? Lights { get; set; }
}

internal sealed class DaylightDto
{
    public string? SunlightDate { get; set; }
    public double OutsideLight { get; set; }
    public string? Quality { get; set; }
}

internal sealed class EnergyDto
{
    public string? Overshading { get; set; }
    public int ShelteredSides { get; set; } = 2;
    public string? Bridging { get; set; }
    public double YValue { get; set; } = 0.15;
    public Dictionary<string, double>? Psi { get; set; }
    public double WasteWaterRecovery { get; set; }
    public double WasteWaterUtilisation { get; set; } = 0.98;
    public double Battery { get; set; }
    public bool Flat { get; set; }

    /// <summary>Where a block of flats' solar arrays go (round 249); none - to the landlord's supply.</summary>
    public string? SolarSupply { get; set; }

    /// <summary>A heat network's kind (none - communal), how its losses are taken (none - not to the Code of Practice), the design's factor, and whether at a flat rate (round 258).</summary>
    public string? NetworkKind { get; set; }
    public string? NetworkLosses { get; set; }
    public double NetworkLossFactor { get; set; } = 1.5;
    public bool NetworkFlatRate { get; set; }

    /// <summary>Approved Document O: the location as set (none - by postcode), the postcode, shutters, noise at night.</summary>
    public string? OverheatingLocation { get; set; }
    public string? Postcode { get; set; }
    public bool Shutters { get; set; }
    public bool NoisyAtNight { get; set; }

    /// <summary>Its dynamic method (round 247): the weather file and where it is from the project, the criteria judged by (none - naturally ventilated), vulnerable occupants.</summary>
    public string? WeatherFile { get; set; }
    public string? WeatherFileRelative { get; set; }
    public string? OverheatingRoute { get; set; }
    public bool VulnerableOccupants { get; set; }
}

internal sealed class ProjectInformationDto
{
    public string Name { get; set; } = "Untitled Project";
    public string Number { get; set; } = string.Empty;
    public string Client { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string BuildingType { get; set; } = string.Empty;

    /// <summary>Whose rules clearances are checked against; none in a file from before, for Approved Document M.</summary>
    public string? ClearanceStandard { get; set; }
    public string? Units { get; set; }

    public bool Sprinklered { get; set; }

    /// <summary>A conversion's change of use and its use before (round 145); absent for a new building, and in files from before.</summary>
    public string? MaterialChange { get; set; }
    public string? PreviousUse { get; set; }

    public bool PhasedEvacuation { get; set; }
    public bool DetectionThroughout { get; set; }

    /// <summary>A wheelchair user dwelling wheelchair accessible, M4(3)(2)(b), not adaptable; none in a file from before.</summary>
    public bool? WheelchairAccessible { get; set; }

    /// <summary>The people at work in a building other than a home (the Workplace Regulations); none in a file from before, or to count desks.</summary>
    public int? PeopleAtWork { get; set; }

    /// <summary>The pupils a school takes; none in a file from before, or to take 30 a classroom.</summary>
    public int? Pupils { get; set; }

    public bool ReduceImposedLoads { get; set; }

    /// <summary>Whether Approved Document G's optional requirement of 110 litres a person a day applies.</summary>
    public bool WaterOptionalRequirement { get; set; }

    /// <summary>The ground the footings are sized for, and how far the frost and snow go. Absent in older files: firm clay, no shrinkage set, no frost line, 20 psf.</summary>
    public string? Ground { get; set; }
    public string? ClayShrinkage { get; set; }
    public double FrostDepth { get; set; }
    public double TopsoilDepth { get; set; }
    public double GroundwaterDepth { get; set; }
    public double RockDepth { get; set; }
    public double GroundSnowLoad { get; set; } = 20;

    /// <summary>A UK site's snow zone, 1 to 5; 1 in older files.</summary>
    public double SnowZone { get; set; } = 1;
    public double RetainedSurcharge { get; set; } = 5;
    public double RetainedFriction { get; set; }
    public double RetainedSlope { get; set; }
    public double RetainedWater { get; set; }
    public bool SeismicModal { get; set; }
    public double SeismicSs { get; set; }
    public double SeismicS1 { get; set; }
    public string? SiteClass { get; set; }
    public int MasonryExecutionClass { get; set; }
    public string? ConstructionType { get; set; }
    public int RiskCategory { get; set; }

    /// <summary>A US house's water pressure where it comes in, psi; 40 in older files.</summary>
    public double WaterPressure { get; set; } = 40;

    /// <summary>The wind pressure on the cladding, kPa; 1 kPa in older files.</summary>
    public double WindPressure { get; set; } = 1.0;

    /// <summary>The site's basic wind speed, altitude and terrain; none in older files.</summary>
    public double BasicWindSpeed { get; set; }
    public double SiteAltitude { get; set; }
    public string? Terrain { get; set; }

    /// <summary>What its heat loss is worked to: a UK location, a US winter design temperature (°F), its air permeability; none in older files.</summary>
    public string? HeatingLocation { get; set; }
    public double? WinterDesignTemperature { get; set; }
    public double? AirPermeability { get; set; }

    /// <summary>What a US house's cooling load is worked to: its summer dry and wet bulbs and daily range (°F), its latitude, and true north on the plan; none in older files.</summary>
    public double? SummerDesignTemperature { get; set; }
    public double? SummerWetBulb { get; set; }
    public double? DailyRange { get; set; }
    public double? Latitude { get; set; }
    public double TrueNorth { get; set; }

    /// <summary>Where the model's origin is in the coordinates of the IFC it came from, mm east and north; none in older files.</summary>
    public string? PlanningMapNote { get; set; }

    /// <summary>The engineer's notes for the structural calculations, and who checked and approved them; none in older files.</summary>
    public string? EngineerNotes { get; set; }
    public string? CheckedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public double SurveyOffsetX { get; set; }
    public double SurveyOffsetY { get; set; }

    /// <summary>The map grid, by its EPSG code; the model origin's easting and northing on it, m; grid north's angle - none where not set (round 175).</summary>
    public string? MapCrs { get; set; }

    public double? MapEasting { get; set; }

    public double? MapNorthing { get; set; }

    public double? GridNorth { get; set; }

    /// <summary>Levels labelled above the datum, the site's altitude added; missing for from the project's 0 (round 176).</summary>
    public bool? LevelsAboveDatum { get; set; }

    /// <summary>The map grid's unit, the year built and whether listed; missing for the metre, none and not listed (round 180).</summary>
    public string? MapUnit { get; set; }

    public int? YearOfConstruction { get; set; }

    public bool? Listed { get; set; }

    /// <summary>What its energy rating takes that the model does not say; none in older files.</summary>
    public EnergyDto? Energy { get; set; }

    /// <summary>How its renderings are made; none in older files.</summary>
    public RenderDto? Render { get; set; }

    /// <summary>How its daylight is worked out; none in a file from before.</summary>
    public DaylightDto? Daylight { get; set; }

    /// <summary>Where its ducts run, their insulation and sealing; none in older files.</summary>
    public string? DuctRun { get; set; }
    public double? DuctInsulation { get; set; }
    public bool? DuctsSealed { get; set; }
}

/// <summary>A footing's type: a strip or a pad, its sizes, and what it and what stands on it are made of.</summary>
internal sealed class FootingTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Footing";
    public string TypeMark { get; set; } = string.Empty;
    public string? Kind { get; set; }
    public double Width { get; set; } = 600;
    public double Length { get; set; } = 600;
    public double Thickness { get; set; } = 225;
    public Guid MaterialId { get; set; }
    public Guid StemMaterialId { get; set; }
    public double Strength { get; set; }
    public double Key { get; set; }
    public string? AssemblyCode { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>A strip footing: the wall it is under, how deep, and how far off its middle.</summary>
internal sealed class WallFootingDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public Guid WallId { get; set; }
    public double Depth { get; set; } = 1000;
    public double Eccentricity { get; set; }

    /// <summary>Whether it steps up the ground; missing where it does, as a footing starts.</summary>
    public bool? Stepped { get; set; }

    /// <summary>Its bars, where it is reinforced; missing for mass concrete.</summary>
    public string? Bars { get; set; }

    /// <summary>False where its bars are kept but it is built plain; missing before format 4, when no bars meant plain.</summary>
    public bool? Reinforced { get; set; }

    /// <summary>How it holds the wall in the analytical model; missing where pinned.</summary>
    public string? Fixity { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A pad footing: the column it carries, or where it stands, and how deep.</summary>
internal sealed class PadFootingDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public Guid? ColumnId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Rotation { get; set; }
    public double Depth { get; set; } = 1000;

    /// <summary>Its bars, where it is reinforced; missing for mass concrete.</summary>
    public string? Bars { get; set; }
    public string? BarEnds { get; set; }

    /// <summary>False where its bars are kept but it is built plain; missing before format 4, when no bars meant plain.</summary>
    public bool? Reinforced { get; set; }

    /// <summary>How it holds the column in the analytical model; missing where pinned.</summary>
    public string? Fixity { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A raft: its outline, flattened x, y, its slab and thickenings and the steel in them.</summary>
internal sealed class RaftDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double> Outline { get; set; } = new();
    public double Thickness { get; set; } = 200;
    public double EdgeWidth { get; set; } = 450;
    public double EdgeDepth { get; set; } = 600;
    public double TopDepth { get; set; }
    public bool ThickenUnderWalls { get; set; } = true;
    public string? TopReinforcement { get; set; }
    public string? BottomReinforcement { get; set; }
    public string? EdgeBars { get; set; }
    public string? EdgeLinks { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A ground beam under a wall: its size, the void under it and its bars.</summary>
internal sealed class GroundBeamDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid WallId { get; set; }
    public double Width { get; set; } = 450;
    public double Depth { get; set; } = 600;
    public double TopDepth { get; set; } = 150;
    public double Void { get; set; }
    public string? TopBars { get; set; }
    public string? BottomBars { get; set; }
    public string? Links { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A pile: where it stands - along its beam's wall, or on its own - its size and its cage.</summary>
internal sealed class PileDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public Guid? BeamId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Along { get; set; }
    public double Diameter { get; set; } = 300;
    public double Length { get; set; } = 3000;
    public double TopDepth { get; set; } = 750;
    public string? Bars { get; set; }
    public double CageLength { get; set; } = 2000;
    public string? Fixity { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class LevelDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Elevation { get; set; }

    /// <summary>The floor whose top the level is at, where its storey is built on the one below.</summary>
    public Guid? StandsOn { get; set; }

    /// <summary>The linked model's level it follows; missing for one of its own.</summary>
    public MonitorDto? Monitor { get; set; }

    /// <summary>False for a level that is only a reference, not a storey of the building; missing for a storey (round 176).</summary>
    public bool? BuildingStorey { get; set; }
}

/// <summary>A level or gridline following one in a linked model: which, its name, and where it stood when last agreed.</summary>
internal sealed class MonitorDto
{
    public Guid LinkId { get; set; }
    public Guid SourceId { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public double Elevation { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }

    public static MonitorDto? Of(BIMDesigner.Core.Datums.DatumMonitor? monitor) => monitor is null ? null : new MonitorDto
    {
        LinkId = monitor.LinkId, SourceId = monitor.SourceId, SourceName = monitor.SourceName, Elevation = monitor.Elevation,
        StartX = monitor.Start.X, StartY = monitor.Start.Y, EndX = monitor.End.X, EndY = monitor.End.Y
    };

    public BIMDesigner.Core.Datums.DatumMonitor? ToMonitor() =>
        new[] { Elevation, StartX, StartY, EndX, EndY }.All(double.IsFinite)
            ? new(LinkId, SourceId, SourceName ?? string.Empty, Elevation, new BIMDesigner.Core.Geometry.Point2D(StartX, StartY), new BIMDesigner.Core.Geometry.Point2D(EndX, EndY))
            : null;
}

/// <summary>A column's or wall's agreed state of the linked model's it follows.</summary>
internal sealed class ElementMonitorDto
{
    public Guid LinkId { get; set; }
    public Guid SourceId { get; set; }
    public string? SourceName { get; set; }
    public string? TypeName { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double Rotation { get; set; }
    public double Bulge { get; set; }
    public double Bottom { get; set; }
    public double Top { get; set; }
    public string? Mark { get; set; }

    /// <summary>A floor's outline, x and y in turn; a door's or window's width.</summary>
    public List<double>? Outline { get; set; }
    public double? Width { get; set; }

    public static ElementMonitorDto? Of(BIMDesigner.Core.Coordination.ElementMonitor? monitor) => monitor is null ? null : new ElementMonitorDto
    {
        LinkId = monitor.LinkId, SourceId = monitor.SourceId, SourceName = monitor.SourceName, TypeName = monitor.TypeName,
        StartX = monitor.Start.X, StartY = monitor.Start.Y, EndX = monitor.End.X, EndY = monitor.End.Y,
        Rotation = monitor.Rotation, Bulge = monitor.Bulge, Bottom = monitor.Bottom, Top = monitor.Top, Mark = monitor.Mark.Length > 0 ? monitor.Mark : null,
        Outline = monitor.Outline?.SelectMany(point => new[] { point.X, point.Y }).ToList(), Width = monitor.Width != 0 ? monitor.Width : null
    };

    public BIMDesigner.Core.Coordination.ElementMonitor? ToMonitor() =>
        new[] { StartX, StartY, EndX, EndY, Rotation, Bulge, Bottom, Top }.All(double.IsFinite)
            ? new(LinkId, SourceId, SourceName ?? string.Empty, TypeName ?? string.Empty, new BIMDesigner.Core.Geometry.Point2D(StartX, StartY),
                new BIMDesigner.Core.Geometry.Point2D(EndX, EndY), Rotation, Bulge, Bottom, Top, Mark ?? string.Empty,
                Outline is { Count: >= 6 } outline && outline.All(double.IsFinite) ? Enumerable.Range(0, outline.Count / 2).Select(i => new BIMDesigner.Core.Geometry.Point2D(outline[2 * i], outline[2 * i + 1])).ToList() : null,
                Width is { } width && double.IsFinite(width) ? width : 0)
            : null;
}

internal sealed class MaterialDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Density { get; set; }
    public double ThermalConductivity { get; set; }
    public string SurfaceColour { get; set; } = "#9A9A9A";
    public string CutColour { get; set; } = "#7A7A7A";
    public string Manufacturer { get; set; } = string.Empty;
    public string ClassificationCode { get; set; } = string.Empty;
    public decimal CostPerCubicMetre { get; set; }
    public string? Keynote { get; set; }

    /// <summary>Its face: pattern, units, joints and reflection - no pattern in older files, then guessed from its name.</summary>
    public string? Pattern { get; set; }
    public double UnitLength { get; set; }
    public double UnitHeight { get; set; }
    public double JointWidth { get; set; }
    public string? JointColour { get; set; }
    public double Reflectance { get; set; }

    /// <summary>As masonry: its declared strength, its mortar and a clay unit's water absorption - none in older files, then what its name says.</summary>
    public double UnitStrength { get; set; }
    public string? Mortar { get; set; }
    public double WaterAbsorption { get; set; }
    public string? Group { get; set; }
    public string? Category { get; set; }

    /// <summary>Its reaction to fire class as its maker declares it - none in older files, then what its name says.</summary>
    public string? ReactionToFire { get; set; }

    /// <summary>As a roof covering, its external fire performance as its maker declares it - none in older files, then what its name says.</summary>
    public string? RoofCovering { get; set; }

    /// <summary>As a thermoplastic, its class - TP(a) rigid, TP(a) flexible, TP(b) - none in older files, then what its name says.</summary>
    public string? Thermoplastic { get; set; }

    /// <summary>As a sound absorber, its class by BS EN ISO 11654 - none in older files, then not classed.</summary>
    public string? SoundAbsorption { get; set; }
}

internal sealed class MaterialLayerDto
{
    public string Function { get; set; } = "Structure";
    public Guid MaterialId { get; set; }
    public double Thickness { get; set; }
    public bool Wraps { get; set; } = true;

    /// <summary>A deck layer's deck type, and its ribs standing alone where they are not filled by the layer over it (round 238); null otherwise.</summary>
    public Guid? Deck { get; set; }
    public string? DeckUsage { get; set; }

    /// <summary>A layer of hollowcore units' unit type (round 239); null otherwise.</summary>
    public Guid? Units { get; set; }

    /// <summary>A layer of CLT panels' panel type (round 240); null otherwise.</summary>
    public Guid? Panels { get; set; }
}

/// <summary>A CLT panel's type (round 240): its layers' thicknesses from its face, mm, how wide it is made, its lamellas' class and its cross layers' rolling shear.</summary>
internal sealed class CltTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<double> Lamellas { get; set; } = new();
    public double Width { get; set; }
    public string Grade { get; set; } = "C24";
    public double RollingShear { get; set; }
    public double RollingModulus { get; set; }
}

/// <summary>A hollowcore unit's type (round 239): its sizes and cores, mm, its strands, its concrete's strengths and its prestress.</summary>
internal sealed class HollowcoreTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Depth { get; set; }
    public double Width { get; set; }
    public int Cores { get; set; }
    public double CoreDiameter { get; set; }
    public int Strands { get; set; }
    public double StrandDiameter { get; set; }
    public double StrandHeight { get; set; }
    public double Strength { get; set; }
    public double TransferStrength { get; set; }
    public double Prestress { get; set; }
    public double Losses { get; set; }
    public double Bearing { get; set; }
}

/// <summary>A profiled deck's type (round 238): its ribs' depth, spacing and widths and its sheet, mm; its steel; the maker's figures where given.</summary>
internal sealed class DeckTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Depth { get; set; }
    public double Pitch { get; set; }
    public double RibTop { get; set; }
    public double RibBottom { get; set; }
    public double Thickness { get; set; }
    public double YieldStrength { get; set; }
    public Guid MaterialId { get; set; }
    public double? ShearM { get; set; }
    public double? ShearK { get; set; }
    public double? GivenMoment { get; set; }
    public double? GivenInertia { get; set; }
}

internal sealed class WallSweepDto
{
    public string Kind { get; set; } = "Sweep";
    public string Profile { get; set; } = "Rectangle";
    public string Side { get; set; } = "Exterior";
    public double Depth { get; set; }
    public double Height { get; set; }
    public double Elevation { get; set; }
    public bool FromTop { get; set; }
    public Guid MaterialId { get; set; }
    public double Offset { get; set; }
    public bool Flip { get; set; }
    public double Setback { get; set; }
    public bool CutsWall { get; set; }
    public bool Cuttable { get; set; } = true;
    public Guid? ProfileId { get; set; }
    public bool Returns { get; set; }
}

internal sealed class StackedWallTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Stacked";
    public string TypeMark { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }

    /// <summary>Bottom tier first. A height of zero is the variable tier.</summary>
    public List<StackTierDto> Tiers { get; set; } = new();
}

internal sealed class CurtainWallTypeDto
{
    /// <summary>Its fire rating as said; missing for none said (round 183).</summary>
    public string? FireRating { get; set; }

    public Guid Id { get; set; }
    public string Name { get; set; } = "Curtain Wall";
    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public string Function { get; set; } = "Exterior";

    public string VerticalLayout { get; set; } = "FixedDistance";
    public double VerticalSpacing { get; set; } = 1500;
    public int VerticalCount { get; set; } = 4;
    public string VerticalJustification { get; set; } = "Centre";
    public string HorizontalLayout { get; set; } = "FixedDistance";
    public double HorizontalSpacing { get; set; } = 1500;
    public int HorizontalCount { get; set; } = 2;
    public string HorizontalJustification { get; set; } = "Beginning";

    public double PanelThickness { get; set; } = 25;
    public Guid GlassMaterialId { get; set; }
    public Guid SolidMaterialId { get; set; }

    public string MullionProfile { get; set; } = "Rectangular";
    public double MullionWidth { get; set; } = 50;
    public double MullionDepth { get; set; } = 150;
    public Guid MullionMaterialId { get; set; }
    public bool BorderMullions { get; set; } = true;
    public bool AutomaticallyEmbed { get; set; }

    /// <summary>Its U-value and whether its glass is safety glass; none in a file from before.</summary>
    public double? HeatTransferCoefficient { get; set; }
    public bool? SafetyGlazing { get; set; }

    /// <summary>Whether its glass is marked (Approved Document K 7.4); none in a file from before.</summary>
    public bool? Manifestation { get; set; }

    /// <summary>The mullion type on each line: none saved, its own mullion; an empty id, none there. Absent in older files.</summary>
    public Guid? InteriorVertical { get; set; }
    public Guid? BorderVerticalStart { get; set; }
    public Guid? BorderVerticalEnd { get; set; }
    public Guid? InteriorHorizontal { get; set; }
    public Guid? BorderHorizontalBottom { get; set; }
    public Guid? BorderHorizontalTop { get; set; }
    public string? JoinCondition { get; set; }

    /// <summary>Its mullions' anchors and splices; none in older files.</summary>
    public bool MullionAnchors { get; set; }
    public string? Splices { get; set; }
    public double? SpliceAbove { get; set; }
    public double? StackJoint { get; set; }
    public double AnchorCapacity { get; set; }
}

internal sealed class MullionTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Mullion";
    public string TypeMark { get; set; } = string.Empty;
    public string? Shape { get; set; }
    public double Width1 { get; set; } = 25;
    public double Width2 { get; set; } = 25;
    public double Thickness { get; set; } = 150;
    public double Offset { get; set; }
    public double Leg1 { get; set; } = 100;
    public double Leg2 { get; set; } = 100;
    public double CapDepth { get; set; }
    public double WallThickness { get; set; } = 3;
    public string? Material { get; set; }
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class CurtainSegmentDto
{
    public bool Vertical { get; set; }
    public double Line { get; set; }
    public double From { get; set; }
    public double To { get; set; }
}

internal sealed class CurtainMullionDto
{
    public bool Vertical { get; set; }

    /// <summary>The line: along the wall for an upright, up it for a transom.</summary>
    public double Line { get; set; }

    /// <summary>A point in the stretch: up the wall for an upright, along it for a transom.</summary>
    public double At { get; set; }

    public Guid? TypeId { get; set; }
}

internal sealed class CurtainPanelDto
{
    public int Column { get; set; }
    public int Row { get; set; }
    public string Kind { get; set; } = "Glazed";

    /// <summary>For a door panel, which way it is hung and which way it opens.</summary>
    public bool FlipHand { get; set; }
    public bool FlipFacing { get; set; }

    /// <summary>For a door panel, whether it is drawn standing open.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Where a window in the panel sits, from the middle of it: along the wall and up it.</summary>
    public double OffsetAlong { get; set; }
    public double OffsetUp { get; set; }

    /// <summary>For a glazed panel, what the pane is; absent means clear glass.</summary>
    public string? Glass { get; set; }

    /// <summary>The door or window type this panel is; null for plain glass or a panel with no type named.</summary>
    public Guid? OpeningTypeId { get; set; }

    /// <summary>What the type was called before windows could be panels too. Read, never written.</summary>
    public Guid? DoorTypeId { get; set; }
}

internal sealed class StackTierDto
{
    public Guid WallTypeId { get; set; }
    public double Height { get; set; }
}

internal sealed class WallBandDto
{
    public int Layer { get; set; }
    public double Bottom { get; set; }
    public double? Top { get; set; }
    public Guid MaterialId { get; set; }
}

internal sealed class WallTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Keynote { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }

    public string Function { get; set; } = "Interior";

    /// <summary>Whether it is a party wall, separating dwellings.</summary>
    public bool Separating { get; set; }

    /// <summary>How its cavity is closed - open, closers, cavity barriers; null in files from before it was asked, taken from its build-up.</summary>
    public string? Cavity { get; set; }

    /// <summary>The Robust Detail a separating wall is built to - none in older files.</summary>
    public string? RobustDetail { get; set; }
    public string FireRating { get; set; } = string.Empty;
    public double AcousticRating { get; set; }
    public double ThermalResistance { get; set; }
    public double HeatTransferCoefficient { get; set; }
    /// <summary>Yes/no in files written before the wrapping choices; kept so those still open.</summary>
    public bool WrapAtInserts { get; set; } = true;
    public bool WrapAtEnds { get; set; }

    /// <summary>"None", "Exterior", "Interior" or "Both". Empty in older files.</summary>
    public string WrappingAtInserts { get; set; } = string.Empty;
    public string WrappingAtEnds { get; set; } = string.Empty;

    /// <summary>How far tapered walls of this type lean in on each face, in degrees.</summary>
    public double ExteriorTaperAngle { get; set; }
    public double InteriorTaperAngle { get; set; }

    /// <summary>Profiles run along the faces of walls of this type. Missing from older files.</summary>
    public List<WallSweepDto> Sweeps { get; set; } = new();
    public List<WallBandDto>? Bands { get; set; }
    public string? LogShape { get; set; }
    public double? LogCourse { get; set; }
    public double? LogOverhang { get; set; }
    public string CoarseScaleFillColour { get; set; } = "#8A93A1";

    public List<MaterialLayerDto> Layers { get; set; } = new();
}

/// <summary>Fields shared by door and window types. Written out flat in each array.</summary>
internal abstract class OpeningTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string AssemblyCode { get; set; } = string.Empty;
    public string Keynote { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }

    public double Width { get; set; } = 900;
    public double Height { get; set; } = 2100;
    public double Thickness { get; set; } = 100;
    public string FrameMaterial { get; set; } = string.Empty;
    public string FireRating { get; set; } = string.Empty;
    public double AcousticRating { get; set; }
    public double HeatTransferCoefficient { get; set; }

    /// <summary>Whether its glass is safety glass; none in a file from before.</summary>
    public bool? SafetyGlazing { get; set; }

    /// <summary>Whether its glass is marked (Approved Document K 7.4); none in a file from before, or where it is not.</summary>
    public bool? Manifestation { get; set; }

    /// <summary>The security standard it is made to; none in a file from before, or where none is given.</summary>
    public string? Security { get; set; }
}

internal sealed class DoorTypeDto : OpeningTypeDto
{
    /// <summary>Its door viewer, door chain or limiter and letter plate (Approved Document Q); none in a file from before.</summary>
    public bool? DoorViewer { get; set; }
    public bool? DoorLimiter { get; set; }
    public string? LetterPlate { get; set; }

    /// <summary>What holds it shut, and whether it is automatic (Approved Document B Volume 2 5.7 to 5.15); none in a file from before - a latch, by hand.</summary>
    public string? Fastening { get; set; }
    public bool? Automatic { get; set; }

    public string Operation { get; set; } = "Swing";
    public int LeafCount { get; set; } = 1;
    public string PanelMaterial { get; set; } = string.Empty;
    public string HardwareSet { get; set; } = string.Empty;

    /// <summary>The leaf design, and the glazing and trim it is drawn with. Absent in projects saved before designs.</summary>
    public string? LeafDesign { get; set; }
    public int GlazingRows { get; set; }
    public int GlazingColumns { get; set; }
    public string? Function { get; set; }
    public double? TrimWidth { get; set; }
    public double? TrimProjectionExterior { get; set; }
    public double? TrimProjectionInterior { get; set; }

    /// <summary>Whether it is a curtain wall door, one that replaces a panel of a curtain wall.</summary>
    public bool CurtainPanel { get; set; }

    /// <summary>Whether it closes itself; none in a file from before.</summary>
    public bool? SelfClosing { get; set; }

    /// <summary>Whether its closer is held open and released by the fire alarm; null in older files - not.</summary>
    public bool? AutomaticRelease { get; set; }
}

internal sealed class WindowTypeDto : OpeningTypeDto
{
    public string Operation { get; set; } = "Casement";
    public string GlazingType { get; set; } = string.Empty;

    /// <summary>Panes up and across each light; absent in files from before divided lights.</summary>
    public int GlazingRows { get; set; }
    public int GlazingColumns { get; set; }
    public double SolarHeatGainCoefficient { get; set; }

    /// <summary>Its glazing's light transmittance; none in a file from before.</summary>
    public double? LightTransmittance { get; set; }

    /// <summary>Its trickle vent's equivalent area, mm²; none in a file from before, or without one.</summary>
    public double? TrickleVent { get; set; }

    /// <summary>Whether a restrictor holds it to 100 mm; none in a file from before, or without one.</summary>
    public bool? Restrictor { get; set; }

    /// <summary>Whether it is a smoke vent and how it opens, and its declared free area, m²; none where it is not one.</summary>
    public string? SmokeVent { get; set; }
    public double? SmokeVentArea { get; set; }

    /// <summary>Its lights side by side, which open, its transom and fanlights, and its mullions' width; absent in files from before divided windows.</summary>
    public int? Lights { get; set; }
    public string? LightPattern { get; set; }
    public double TransomHeight { get; set; }
    public string? Fanlight { get; set; }
    public double? MullionWidth { get; set; }

    /// <summary>Its shutters and their finish; absent in files from before shutters, and where it has none.</summary>
    public string? Shutters { get; set; }
    public string? ShutterFinish { get; set; }
}

/// <summary>
/// A placed door or window. Its position is a distance along the host wall, not a point, so
/// it survives the wall being moved - the same reason the model stores it that way.
/// </summary>
internal abstract class OpeningDto
{
    public Guid Id { get; set; }

    /// <summary>The linked model's door or window it follows; none in older files, or for one of its own.</summary>
    public ElementMonitorDto? Monitor { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public Guid HostWallId { get; set; }

    public double DistanceAlongWall { get; set; }
    public double SillHeight { get; set; }
    public bool FlipFacing { get; set; }
    public bool FlipHand { get; set; }

    /// <summary>Whether it is drawn standing open.</summary>
    public bool IsOpen { get; set; }

    /// <summary>"Vertical" or "Slanted" in a slanted wall. Absent in files from before it was a choice.</summary>
    public string? Orientation { get; set; }

    /// <summary>This opening's own size, when it is not the size its type says.</summary>
    public double? WidthOverride { get; set; }
    public double? HeightOverride { get; set; }

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
    public string? PhaseDemolished { get; set; }
}

internal sealed class DoorDto : OpeningDto
{
    public double SwingAngle { get; set; } = 90;
    public string? FrameType { get; set; }
    public string? FrameMaterial { get; set; }
    public string? Finish { get; set; }
}

internal sealed class WindowDto : OpeningDto
{
}

internal sealed class WallFaceRegionDto
{
    public string Face { get; set; } = "Exterior";
    public double? From { get; set; }
    public double? To { get; set; }
    public double? Bottom { get; set; }
    public double? Top { get; set; }
    public Guid? MaterialId { get; set; }
}

internal sealed class WallDto
{
    public Guid Id { get; set; }

    /// <summary>The linked model's wall it follows; none in a file from before, or for one of its own.</summary>
    public ElementMonitorDto? Monitor { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }

    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }

    public string LocationLine { get; set; } = "WallCentreline";
    public bool Flipped { get; set; }
    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; } = 3000;
    public bool RoomBounding { get; set; } = true;
    public string StructuralUsage { get; set; } = "NonBearing";

    /// <summary>How each end joins: "Auto", "Mitre", "Butt", "RunThrough", "SquareOff" or "Disallow".</summary>
    /// <summary>How far the wall bows: 0 for straight. See WallCurve for the convention.</summary>
    public double Bulge { get; set; }

    /// <summary>An elliptical wall's shape: semi-axis ratio and parameter range. Absent for straight and arc walls.</summary>
    public double? EllipseRatio { get; set; }
    public double? EllipseFrom { get; set; }
    public double? EllipseTo { get; set; }

    /// <summary>A spline wall's points between its ends as x, y pairs in its own frame, and the stretch of it this wall is. Absent otherwise.</summary>
    /// <summary>The walls this one is joined to face to face, and whether it is locked to them.</summary>
    public List<Guid>? JoinedTo { get; set; }
    public bool LockedToJoined { get; set; }

    /// <summary>Whether the corners at the wall's start and end are locked.</summary>
    public bool StartLocked { get; set; }
    public bool EndLocked { get; set; }

    /// <summary>How the joins at the wall's start and end are cleaned up in plan: "UseViewSetting", "Clean" or "DontClean".</summary>
    public string? StartCleanup { get; set; }
    public string? EndCleanup { get; set; }

    public List<double>? SplinePoints { get; set; }
    public double? SplineFrom { get; set; }
    public double? SplineTo { get; set; }

    /// <summary>An edited elevation outline as x, y pairs (along, height above base), and the wall length it was edited at.</summary>
    public List<double>? Profile { get; set; }
    public double ProfileLength { get; set; }
    public List<WallFaceRegionDto>? FaceRegions { get; set; }

    /// <summary>A curtain wall's own grid lines, when it does not follow its type's.</summary>
    public List<double>? CurtainVerticals { get; set; }
    public List<double>? CurtainHorizontals { get; set; }

    /// <summary>Stretches taken out of those lines, which make the bays either side one panel.</summary>
    public List<CurtainSegmentDto>? CurtainRemoved { get; set; }

    public List<CurtainPanelDto>? CurtainPanels { get; set; }

    /// <summary>Mullions chosen on their own: a stretch of a line, and the mullion type on it - none when no type is given.</summary>
    public List<CurtainMullionDto>? CurtainMullions { get; set; }

    /// <summary>What the whole curtain wall is glazed with, for panels that do not say otherwise.</summary>
    public string? CurtainGlass { get; set; }

    /// <summary>The slabs the top and base are attached to, if any.</summary>
    public Guid? TopAttachedTo { get; set; }
    public Guid? BaseAttachedTo { get; set; }

    /// <summary>"Vertical", "Slanted", "DoubleSlanted" or "Tapered", and the angles for them, in degrees.</summary>
    public string CrossSection { get; set; } = "Vertical";
    public double SlantAngle { get; set; }

    /// <summary>How far the wall body is shifted across its location line, exterior positive.</summary>
    public double AcrossOffset { get; set; }

    /// <summary>A double-slanted wall's lean above its break, in degrees, and the break's height above the base in millimetres.</summary>
    public double UpperSlantAngle { get; set; }
    public double SlantBreakHeight { get; set; }
    public bool OverrideTaper { get; set; }
    public double ExteriorTaper { get; set; }
    public double InteriorTaper { get; set; }

    public string StartJoin { get; set; } = "Auto";
    public string EndJoin { get; set; } = "Auto";

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
    public string Workset { get; set; } = "Workset1";
    public string PhaseCreated { get; set; } = "New";
    public string? PhaseDemolished { get; set; }
}

internal sealed class SweepProfileTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Profile";
    public string Description { get; set; } = string.Empty;

    /// <summary>The outline as out, up pairs, millimetres.</summary>
    public List<double> Points { get; set; } = new();
}

internal sealed class WallSweepTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Sweep";
    public string Kind { get; set; } = "Sweep";
    public string Profile { get; set; } = "Rectangle";
    public Guid? ProfileId { get; set; }
    public double Depth { get; set; } = 20;
    public double Height { get; set; } = 100;
    public Guid MaterialId { get; set; }
    public bool CutsWall { get; set; }
    public bool Cuttable { get; set; } = true;
    public double Setback { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>A rectangular opening cut through a wall.</summary>
internal sealed class WallOpeningDto
{
    public Guid Id { get; set; }
    public Guid HostWallId { get; set; }
    public Guid LevelId { get; set; }
    public double DistanceAlongWall { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public double SillHeight { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }

    /// <summary>Cut for the services; none in a file from before, or for any other opening.</summary>
    public bool? ForServices { get; set; }
}

internal sealed class FasciaTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Fascia";
    public string TypeMark { get; set; } = string.Empty;
    public double Thickness { get; set; } = 25;
    public double Depth { get; set; }
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Profile { get; set; }
}

internal sealed class SoffitTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Soffit";
    public string TypeMark { get; set; } = string.Empty;
    public double Thickness { get; set; } = 12;
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Board { get; set; }
    public double FreeAirArea { get; set; }
}

/// <summary>An eave's type: its kind and what it is built of.</summary>
internal sealed class EaveTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Eave";
    public string TypeMark { get; set; } = string.Empty;
    public string? Kind { get; set; }
    public double RafterWidth { get; set; } = 47;
    public double RafterDepth { get; set; }
    public double RafterSpacing { get; set; } = 400;
    public string? Tail { get; set; }
    public double DeckThickness { get; set; } = 18;
    public double SoffitThickness { get; set; } = 12;
    public string? Board { get; set; }
    public double FreeAirArea { get; set; }
    public double FriezeDepth { get; set; }
    public double FriezeThickness { get; set; } = 22;
    public string? Moulding { get; set; }
    public double MouldingSize { get; set; } = 45;
    public string? Bracket { get; set; }
    public double BracketSpacing { get; set; } = 1200;
    public double BracketHeight { get; set; } = 300;
    public double BracketDepth { get; set; }
    public double BracketWidth { get; set; } = 75;
    public string? Underside { get; set; }
    public Guid MaterialId { get; set; }
    public Guid SoffitMaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class GutterTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Gutter";
    public string TypeMark { get; set; } = string.Empty;
    public string Shape { get; set; } = "HalfRound";
    public double Width { get; set; } = 125;
    public double Depth { get; set; } = 75;
    public double WallThickness { get; set; } = 4;
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
    public double HangerSpacing { get; set; } = 600;
    public bool LeafGuard { get; set; }
    public string? DownpipeShape { get; set; }
    public double DownpipeWidth { get; set; } = 68;
    public double DownpipeDepth { get; set; } = 68;
}

internal sealed class SlabEdgeTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Slab Edge";
    public string? TypeMark { get; set; }
    public string? Shape { get; set; }
    public double Width { get; set; } = 450;
    public double Depth { get; set; } = 450;
    public double FootWidth { get; set; } = 250;
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string? Description { get; set; }
}

internal sealed class SlabEdgeDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid FloorId { get; set; }
    public Guid LevelId { get; set; }

    /// <summary>Each edge's two ends, flattened as x, y, x, y.</summary>
    public List<double> Edges { get; set; } = new();

    public double HorizontalOffset { get; set; }
    public double VerticalOffset { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class RoofDrainDto
{
    public Guid Id { get; set; }
    public Guid RoofId { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double OutletDiameter { get; set; } = 100;
    public string? Discharge { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class PolygonWallDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string? Kind { get; set; }
    public List<double>? Outline { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartThickness { get; set; }
    public double EndThickness { get; set; }
    public string? StraightSide { get; set; }
    public Guid MaterialId { get; set; }
    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; } = 3000;
    public Guid? BaseAttachedTo { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class WallFramingDto
{
    public Guid Id { get; set; }
    public Guid HostId { get; set; }
    public Guid LevelId { get; set; }
    public string? Material { get; set; }
    public string? Section { get; set; }
    public double Spacing { get; set; } = 600;
    public int TopPlates { get; set; } = 2;
    public int NoggingRows { get; set; } = 1;
    public bool FromEnd { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class SlabFramingDto
{
    public Guid Id { get; set; }
    public Guid HostId { get; set; }
    public Guid LevelId { get; set; }
    public string? Section { get; set; }
    public double Spacing { get; set; } = 400;
    public bool Turned { get; set; }
    public int TrimmerPlies { get; set; } = 2;
    public bool RidgeBoard { get; set; } = true;
    public string? Ties { get; set; }
    public string? TieSection { get; set; }
    public bool WallPlates { get; set; } = true;
    public bool RimJoists { get; set; }
    public bool Strutting { get; set; } = true;
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class PartDto
{
    public Guid Id { get; set; }
    public Guid HostId { get; set; }
    public Guid LevelId { get; set; }
    public int Layer { get; set; }
    public double? From { get; set; }
    public double? To { get; set; }
    public double? Bottom { get; set; }
    public double? Top { get; set; }
    public double Gap { get; set; }
    public Guid? MaterialId { get; set; }
    public bool Excluded { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class StairTypeDto
{
    /// <summary>Its fire rating as said; missing for none said (round 183).</summary>
    public string? FireRating { get; set; }

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string Construction { get; set; } = "Timber";
    public double MaxRiser { get; set; }
    public double Going { get; set; }
    public double Nosing { get; set; }
    public double TreadThickness { get; set; }

    /// <summary>A cast stair's waist, mm; none in older files - 150 taken.</summary>
    public double WaistThickness { get; set; }
    public bool OpenRisers { get; set; }
    public bool RiserBars { get; set; }
    public string Support { get; set; } = "ClosedStrings";
    public string Balustrade { get; set; } = "Balusters";
    public string HandrailProfile { get; set; } = "Round";
    public double? HandrailWidth { get; set; }
    public double? HandrailDepth { get; set; }
    public double? WallClearance { get; set; }
    public double HandrailExtension { get; set; }
    public string HandrailEnds { get; set; } = "ReturnToWall";
    public double? GuardHeight { get; set; }
    public bool LowerRail { get; set; }
    public bool CentralHandrail { get; set; }
    public string NosingProfile { get; set; } = "Square";
    public Guid RiserMaterialId { get; set; }
    public Guid StringMaterialId { get; set; }
    public Guid RailMaterialId { get; set; }
    public Guid BalusterMaterialId { get; set; }
    public double HandrailHeight { get; set; }
    public double BalusterSpacing { get; set; }
    public string Colour { get; set; } = string.Empty;
    public Guid MaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class StairDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public string Shape { get; set; } = "Straight";
    public string Corner { get; set; } = "Landing";
    public bool TurnsLeft { get; set; }
    public double Width { get; set; }
    public int? RisersBeforeTurn { get; set; }
    public double Well { get; set; }
    public double InnerRadius { get; set; }
    public List<double>? PathLengths { get; set; }
    public List<double>? PathTurns { get; set; }
    public Guid? RepeatToLevelId { get; set; }
    public bool ShowRiserNumbers { get; set; }
    public string Use { get; set; } = "Private";
    public bool LoftConversion { get; set; }
    public bool Outside { get; set; }
    public string BottomStep { get; set; } = "Plain";
    public bool ShowFlightDimensions { get; set; }
    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; }
    public string Railings { get; set; } = "Auto";
    public bool CutsFloorAbove { get; set; } = true;
    public bool CutsRoof { get; set; } = true;
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class RampTypeDto
{
    /// <summary>Its fire rating as said; missing for none said (round 183).</summary>
    public string? FireRating { get; set; }

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string Construction { get; set; } = "Solid";
    public double Thickness { get; set; }
    public double KerbHeight { get; set; }
    public double KerbWidth { get; set; }
    public double HandrailHeight { get; set; }
    public double HandrailDiameter { get; set; }
    public double HandrailExtension { get; set; }
    public bool LowerRail { get; set; }
    public string Guarding { get; set; } = "Balusters";
    public double PostSpacing { get; set; }
    public double LongestFlight { get; set; }
    public string Colour { get; set; } = string.Empty;
    public Guid MaterialId { get; set; }
    public Guid RailMaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class RampDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public string Anchor { get; set; } = "Foot";
    public string Shape { get; set; } = "Straight";
    public bool TurnsLeft { get; set; }
    public double Width { get; set; }
    public double Gap { get; set; }
    public List<double>? PathLengths { get; set; }
    public List<double>? PathTurns { get; set; }
    public double Gradient { get; set; }
    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; }
    public double TopLanding { get; set; }
    public double BottomLanding { get; set; }
    public string Building { get; set; } = "Dwelling";
    public bool Outside { get; set; } = true;
    public string Railings { get; set; } = "Auto";
    public bool ClosedUnderneath { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class RailingTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public double Height { get; set; }
    public string Infill { get; set; } = "Balusters";
    public string TopRailProfile { get; set; } = "Rectangular";
    public double TopRailWidth { get; set; }
    public double TopRailDepth { get; set; }
    public double PostSize { get; set; }
    public double PostSpacing { get; set; }
    public double BalusterSize { get; set; }
    public double BalusterSpacing { get; set; }
    public double BottomGap { get; set; }
    public double GlassThickness { get; set; }
    public string Colour { get; set; } = string.Empty;
    public Guid MaterialId { get; set; }
    public Guid InfillMaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Use { get; set; }
    public bool? HasTopRail { get; set; }
    public bool? GlassLaminated { get; set; }
    public double? GlassJoint { get; set; }
    public double? ChannelHeight { get; set; }
    public double? PanelThickness { get; set; }

    /// <summary>A fence's posts' depth in the ground; none for a railing guarding a drop, and in older files (round 261).</summary>
    public double? PostDepth { get; set; }
    public int? IntermediateRails { get; set; }
    public string? Handrail { get; set; }
    public double? HandrailHeight { get; set; }
    public double? HandrailDiameter { get; set; }
    public double? HandrailClearance { get; set; }
    public double? HandrailExtension { get; set; }
    public string? HandrailEnds { get; set; }
    public double? LineLoad { get; set; }
    public double? PointLoad { get; set; }
}

internal sealed class GroundRegionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public string Surface { get; set; } = "Lawn";
    public Guid MaterialId { get; set; }
    public bool Approach { get; set; }

    /// <summary>Whether it is amenity space, as said; none to take it by its surface - and in older files.</summary>
    public bool? Amenity { get; set; }
    public double Offset { get; set; }

    /// <summary>A path's middle, x, y, x, y, and its width; none for a region drawn by its outline.</summary>
    public List<double>? PathLine { get; set; }
    public double PathWidth { get; set; }

    /// <summary>A planting bed's or a hedge's plants and how they are planted, as said; none where not said - and in older files (round 263).</summary>
    public string? PlantedWith { get; set; }
    public string? PlantSize { get; set; }
    public double? PlantDensity { get; set; }
    public double? HedgeSpacing { get; set; }
    public string? HedgeLayout { get; set; }
    public double? HedgeHeight { get; set; }

    /// <summary>Where it is hard, what it is laid as and each thickness, as said; none to take it as usual - and in older files (round 261).</summary>
    public string? Laid { get; set; }
    public double? PavingThickness { get; set; }
    public double? BeddingThickness { get; set; }
    public double? SubBaseThickness { get; set; }

    /// <summary>Where it is hard, what holds its free edges, as said; none to take it as usual - and in older files (round 262).</summary>
    public string? Edging { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class GroupDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string? Name { get; set; }
    public double OriginX { get; set; }
    public double OriginY { get; set; }
    public double Rotation { get; set; }
    public bool Mirrored { get; set; }
    public List<Guid>? MemberIds { get; set; }
    public string Comments { get; set; } = string.Empty;
}

internal sealed class MassDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public bool Round { get; set; }
    public double CentreX { get; set; }
    public double CentreY { get; set; }
    public double Radius { get; set; }
    public double BaseOffset { get; set; }
    public double Height { get; set; } = 9000;
    public string? Top { get; set; }
    public double Pitch { get; set; } = 35;
    public double TopScale { get; set; } = 0.5;
    public List<Guid>? FloorLevels { get; set; }
    public List<MassLinkDto>? Links { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class MassLinkDto
{
    public Guid ElementId { get; set; }
    public string? Kind { get; set; }
    public int Face { get; set; }
    public Guid? LevelId { get; set; }
}

internal sealed class SitePadDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public double HeightOffset { get; set; }
    public double Fall { get; set; }
    public double FallDirection { get; set; }
    public double Batter { get; set; }
    public string Surface { get; set; } = "Paving";
    public Guid MaterialId { get; set; }

    /// <summary>Where it is hard, what it is laid as and each thickness, as said; none to take it as usual - and in older files (round 261).</summary>
    public string? Laid { get; set; }
    public double? PavingThickness { get; set; }
    public double? BeddingThickness { get; set; }
    public double? SubBaseThickness { get; set; }

    /// <summary>Where it is hard, what holds its free edges, as said; none to take it as usual - and in older files (round 262).</summary>
    public string? Edging { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class PropertyLineDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public double Setback { get; set; }
    public string? Planning { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class SpotElevationDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class BeamSystemDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public double? Direction { get; set; }
    public double Spacing { get; set; }
    public double Offset { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class ToposurfaceDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Points { get; set; }
    public List<double>? ExistingPoints { get; set; }
    public Guid MaterialId { get; set; }
    public double ContourInterval { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class BeamTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string Section { get; set; } = "Rectangular";
    public string Material { get; set; } = "Timber";
    public double Depth { get; set; }
    public double Width { get; set; }
    public double WebThickness { get; set; }
    public double FlangeThickness { get; set; }

    /// <summary>A hollow section's wall (round 234).</summary>
    public double WallThickness { get; set; }
    public Guid MaterialId { get; set; }
    public string FireRating { get; set; } = string.Empty;
    public double EndNotch { get; set; }
    public double EndNotchLength { get; set; }
    public string Connection { get; set; } = "EndPlate";
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class CableTrayTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "Perforated";
    public string Material { get; set; } = "GalvanisedSteel";
    public bool Inches { get; set; }
    public double SheetThickness { get; set; }
}

internal sealed class CableTrayDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public List<Guid>? Circuits { get; set; }
    public bool? Divided { get; set; }
    public bool? FireStopped { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class ConduitTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Material { get; set; } = "GalvanisedSteel";
    public double Wall { get; set; }
}

internal sealed class ConduitDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }
    public double Diameter { get; set; }
    public bool? BoxAtStart { get; set; }
    public bool? BoxAtEnd { get; set; }
    public List<Guid>? Circuits { get; set; }
    public bool? FireStopped { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class BuswayTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool American { get; set; }
    public double Voltage { get; set; }
    public string Protection { get; set; } = string.Empty;
    public double SupportSpacing { get; set; }
}

internal sealed class BuswayDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }
    public double Rating { get; set; }
    public double PowerFactor { get; set; }
    public double DiversityFactor { get; set; }
    public Guid? SourceId { get; set; }
    public List<Guid>? Boards { get; set; }
    public bool? FireStopped { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class DuctTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string Material { get; set; } = "GalvanisedSteel";
    public string Shape { get; set; } = "Round";
    public bool Inches { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class DuctDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
    public string Kind { get; set; } = "SupplyAir";
    public Guid? SystemId { get; set; }

    /// <summary>What keeps a fire-separating wall it passes; none where unprotected.</summary>
    public string? FireProtection { get; set; }

    /// <summary>Its damper's rating, minutes, and its insulation, mm; none in a file from before.</summary>
    public int? DamperRating { get; set; }
    public double? Insulation { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class PipeTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string TypeMark { get; set; } = string.Empty;
    public string Material { get; set; } = "Copper";
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

/// <summary>A valve on a pipe: the pipe, how far along it, and what it does.</summary>
internal sealed class PipeValveDto
{
    public Guid Id { get; set; }
    public Guid PipeId { get; set; }
    public Guid LevelId { get; set; }
    public double Along { get; set; }
    public string? Kind { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

internal sealed class PipeDto
{
    /// <summary>Whether it is a ventilating pipe; none in older files.</summary>
    public bool? Vent { get; set; }

    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }
    public double Diameter { get; set; }
    public string Kind { get; set; } = "ColdWater";
    public Guid? SystemId { get; set; }

    /// <summary>A heating return; none for a flow, or any other pipe.</summary>
    public bool? Return { get; set; }

    /// <summary>Its insulation, mm, and how it is fire-stopped; none in a file from before.</summary>
    public double? Insulation { get; set; }
    public string? Seal { get; set; }

    /// <summary>A drain's protection below the ground; none in a file from before.</summary>
    public string? Protection { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A light's photometric data: where it was read from, its lumens and watts, its planes and angles, and its candelas on each plane.</summary>
internal sealed class PhotometryDto
{
    public string Source { get; set; } = string.Empty;
    public double Lumens { get; set; }
    public double Watts { get; set; }
    public List<double> Planes { get; set; } = new();
    public List<double> Angles { get; set; } = new();
    public List<List<double>> Candela { get; set; } = new();
}

internal sealed class MepSystemDto
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = "ColdWater";
    public string Name { get; set; } = string.Empty;
    public Guid? SourceId { get; set; }
    public List<Guid> Members { get; set; } = new();

    /// <summary>A circuit's use; none for a system that is not a circuit.</summary>
    public string? Use { get; set; }

    /// <summary>A heating zone's flow and return temperatures where set, °C.</summary>
    public double? FlowTemperature { get; set; }
    public double? ReturnTemperature { get; set; }

    /// <summary>A circuit's breaker, curve, protection, cable, how it is installed, its grouping and length; none for a system that is not a circuit.</summary>
    public double? Breaker { get; set; }
    public string? Curve { get; set; }
    public bool? Rcd { get; set; }

    /// <summary>A circuit's RCD's type, AC, A, F or B; none in a file from before, or for type A.</summary>
    public string? RcdType { get; set; }

    /// <summary>Where a circuit's supply comes from - Essential, Ups or MedicalIt; none in a file from before, or for a normal supply.</summary>
    public string? Supply { get; set; }

    public bool? ArcFault { get; set; }
    public string? Cable { get; set; }
    public string? Method { get; set; }
    public int? Grouped { get; set; }
    public double? CableLength { get; set; }

    /// <summary>A circuit's phase on a three-phase board, 1 to 3; missing where shared out.</summary>
    public int? Phase { get; set; }

    /// <summary>Whether a circuit is wired in fire-resisting cable, PH 30 (Approved Document B Volume 2 5.30a); none for not.</summary>
    public bool? FireResisting { get; set; }

    /// <summary>How branches enter a foul system's stacks, where square; none for swept (round 246).</summary>
    public string? Entries { get; set; }

    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class ModelLinkDto
{
    public Guid Id { get; set; }
    public string? Path { get; set; }
    public string? RelativePath { get; set; }
    public string? Positioning { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Elevation { get; set; }
    public double Rotation { get; set; }
    public bool Shown { get; set; } = true;
    public bool Halftone { get; set; } = true;

    /// <summary>Whether it comes with the project into one that links it in, and whether an IFC export writes it beside; missing for an overlay, written.</summary>
    public bool? Attachment { get; set; }
    public bool? ExportToIfc { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A picture under a plan: the file as it came, base64, and where it is put, turned and scaled.</summary>
internal sealed class ImageUnderlayDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string? Source { get; set; }
    public string? Data { get; set; }
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Rotation { get; set; }
    public double Scale { get; set; }
    public bool Halftone { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }

    /// <summary>Whether it is read from its file rather than kept - its Data then none; none in a file from before.</summary>
    public bool? Linked { get; set; }

    /// <summary>The part of it shown, pixels from its bottom left: left, bottom, right, top; none for all of it.</summary>
    public double[]? Crop { get; set; }
}

internal sealed class CadUnderlayDto
{
    public Guid Id { get; set; }
    public bool? Linked { get; set; }
    public Guid LevelId { get; set; }
    public string? Source { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Rotation { get; set; }
    public double Scale { get; set; } = 1;
    public bool Halftone { get; set; } = true;
    public List<string>? HiddenLayers { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
    public List<CadLayerDto>? Layers { get; set; }

    /// <summary>Each path's layer, its number of points - less than none where it is closed - and its own colour where it has one.</summary>
    public List<int>? PathLayers { get; set; }
    public List<int>? PathCounts { get; set; }
    public List<string>? PathColours { get; set; }

    /// <summary>Every path's points, x then y, as 64-bit numbers in base 64.</summary>
    public string? Points { get; set; }
    public List<CadLabelDto>? Labels { get; set; }
}

internal sealed class CadLayerDto
{
    public string? Name { get; set; }
    public string? Colour { get; set; }
}

internal sealed class CadLabelDto
{
    public int Layer { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Height { get; set; }
    public double Rotation { get; set; }
    public string? Text { get; set; }
    public string? Colour { get; set; }
}

internal sealed class CavityBarrierDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public string? Construction { get; set; }

    /// <summary>False where it is not tested to E 30 and I 15; null where it is.</summary>
    public bool? Tested { get; set; }
    public string PhaseCreated { get; set; } = "New";
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A load placed on the structure: its kind, its points as x, y pairs, mm, its offset, nature, value - kN, kN/m or kN/m² - and the way it pushes.</summary>
internal sealed class PlacedLoadDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string Kind { get; set; } = "Point";
    public List<double>? Points { get; set; }
    public double Offset { get; set; }
    public string Nature { get; set; } = "Imposed";
    public double Value { get; set; }
    public double WayX { get; set; }
    public double WayY { get; set; }
    public double WayZ { get; set; } = -1;
    public string? Description { get; set; }
    public string PhaseCreated { get; set; } = "New";
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A truss type: its layout, panels, depth between its chords' lines, mm, or pitch, degrees, and the beam types of its members.</summary>
internal sealed class TrussTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Layout { get; set; } = "Pratt";
    public int Panels { get; set; } = 6;
    public double Height { get; set; } = 1500;
    public double Pitch { get; set; } = 22.5;
    public Guid TopChordTypeId { get; set; }
    public Guid BottomChordTypeId { get; set; }
    public Guid WebTypeId { get; set; }
}

/// <summary>A truss: its ends on plan, mm, its offset, the chord it bears on and where its chords are held sideways.</summary>
internal sealed class TrussDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double Offset { get; set; }
    public string? Bearing { get; set; }
    public string? TopChordHeld { get; set; }
    public string? BottomChordHeld { get; set; }
    public string PhaseCreated { get; set; } = "New";
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class RoomSeparatorDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public string PhaseCreated { get; set; } = "New";
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class BeamDto
{
    /// <summary>Its bars, as written; missing for none (round 181).</summary>
    public string? TopBars { get; set; }
    public string? BottomBars { get; set; }
    public string? Links { get; set; }
    public string? TopBarEnds { get; set; }
    public string? BottomBarEnds { get; set; }

    /// <summary>Its steel joints at each end, as written; missing for none (round 182).</summary>
    public string? StartJoint { get; set; }
    public string? EndJoint { get; set; }

    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public double StartOffset { get; set; }
    public double EndOffset { get; set; }

    /// <summary>The level its end's offset is from - a brace's top; missing for its own level (round 234).</summary>
    public Guid? EndLevelId { get; set; }
    public string Justification { get; set; } = "Top";
    public string Usage { get; set; } = "Beam";

    /// <summary>How its ends are held in the analytical model; missing where pinned.</summary>
    public string? StartRelease { get; set; }
    public string? EndRelease { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class RailingDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Path { get; set; }
    public List<double>? Bulges { get; set; }
    public Guid? HostOpeningId { get; set; }
    public bool Closed { get; set; }
    public double BaseOffset { get; set; }
    public string Building { get; set; } = "Dwelling";
    public bool Outside { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

internal sealed class ChimneyDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 450;
    public double Depth { get; set; } = 450;
    public double Angle { get; set; }
    public double BaseOffset { get; set; }
    public int Flues { get; set; } = 1;
    public string? Rule { get; set; }
    public double ExtraHeight { get; set; }
    public string? Fireplace { get; set; }
    public List<ChimneyFireplaceDto> FireplacesAbove { get; set; } = new();
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A chimney's fireplace on a floor above its foot.</summary>
internal sealed class ChimneyFireplaceDto
{
    public Guid LevelId { get; set; }
    public string? Fireplace { get; set; }
}

internal sealed class ChimneyTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Chimney";
    public string TypeMark { get; set; } = string.Empty;
    public string? Construction { get; set; }
    public double Width { get; set; } = 450;
    public double Depth { get; set; } = 450;
    public double FlueDiameter { get; set; } = 185;
    public int Flues { get; set; } = 1;
    public double MinimumHeight { get; set; }
    public string? Fireplace { get; set; }
    public int TemperatureClass { get; set; } = 600;
    public string? PressureClass { get; set; }
    public bool Wet { get; set; }
    public int CorrosionClass { get; set; } = 3;
    public bool SootFireResistant { get; set; } = true;
    public double ClearanceToCombustibles { get; set; } = 40;
    public string? FireRating { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;
}

internal sealed class DownpipeDto
{
    public Guid Id { get; set; }
    public Guid GutterId { get; set; }
    public bool Distributor { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A fascia or gutter: the roof it runs along, which of its edges, and how far it is moved off them.</summary>
internal sealed class RoofEdgeSweepDto
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = "Fascia";
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public Guid RoofId { get; set; }
    public List<Guid> EdgeIds { get; set; } = new();
    public double HorizontalOffset { get; set; }
    public double VerticalOffset { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }

    /// <summary>An eave's: whether it is fire-stopped where party walls meet it, and fireblocked at the wall.</summary>
    public bool? FireStopped { get; set; }
    public bool? FireBlocked { get; set; }
}

internal sealed class RoofWindowTypeDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Roof Window";
    public string TypeMark { get; set; } = string.Empty;
    public double Width { get; set; } = 780;
    public double Height { get; set; } = 980;
    public double FrameWidth { get; set; } = 70;
    public double Upstand { get; set; } = 90;
    public string? Operation { get; set; }
    public Guid FrameMaterialId { get; set; }
    public Guid GlassMaterialId { get; set; }
    public decimal Cost { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>Its U-value as fitted and its g-value; none in a file from before.</summary>
    public double? HeatTransferCoefficient { get; set; }
    public double? SolarHeatGainCoefficient { get; set; }

    /// <summary>Whether it is a smoke vent and how it opens, and its declared free area, m²; none where it is not one.</summary>
    public string? SmokeVent { get; set; }
    public double? SmokeVentArea { get; set; }

    /// <summary>The security standard it is made to; none in a file from before, or where none is given.</summary>
    public string? Security { get; set; }
}

internal sealed class RoofWindowDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public Guid RoofId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string? Mark { get; set; }
    public string? Comments { get; set; }
    public double? Width { get; set; }
    public double? Height { get; set; }
    public double? FrameWidth { get; set; }
    public double? Upstand { get; set; }
    public Guid? FrameMaterialId { get; set; }
    public Guid? GlassMaterialId { get; set; }
}

internal sealed class ShaftOpeningDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string Shape { get; set; } = "Rectangle";
    public double Width { get; set; } = 600;
    public double Depth { get; set; } = 600;
    public double Angle { get; set; }
    public double BaseOffset { get; set; }
    public Guid? TopLevelId { get; set; }
    public double TopOffset { get; set; }
    public double UnconnectedHeight { get; set; } = 3000;
    public string? Mark { get; set; }
    public string? Comments { get; set; }

    /// <summary>Cut for the services; none in a file from before, or for any other opening.</summary>
    public bool? ForServices { get; set; }
}

internal sealed class PlacedSweepDto
{
    public Guid Id { get; set; }
    public Guid TypeId { get; set; }
    public Guid LevelId { get; set; }
    public string Kind { get; set; } = "Sweep";
    public List<Guid> HostWallIds { get; set; } = new();
    public string Side { get; set; } = "Exterior";
    public bool Vertical { get; set; }
    public double Elevation { get; set; }
    public double Along { get; set; }
    public double Offset { get; set; }
    public bool Flip { get; set; }
    public bool ReturnAtStart { get; set; }
    public bool ReturnAtEnd { get; set; }
    public string Mark { get; set; } = string.Empty;
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A dormer made by the Dormer tool: its shape and size, and the walls that are part of it.</summary>
internal sealed class RoofDormerDto
{
    public string Shape { get; set; } = "Gable";
    public double Width { get; set; }
    public double Height { get; set; }
    public double Slope { get; set; }
    public double Overhang { get; set; }
    public List<Guid> Walls { get; set; } = new();
}

/// <summary>A hole drawn in a roof's sketch: its outline as x, y pairs, and the arc each edge is part of.</summary>
internal sealed class RoofOpeningDto
{
    public List<double> Points { get; set; } = new();
    public List<Guid?>? ArcIds { get; set; }
    public bool Square { get; set; }
}

internal sealed class DraftingViewDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "Drafting View";
    public string Comments { get; set; } = string.Empty;
}

internal sealed class DetailLineDto
{
    public Guid Id { get; set; }

    /// <summary>The storey whose plan it is drawn on, or the drafting view it is drawn in.</summary>
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public string? Style { get; set; }

    /// <summary>The project's own line style it is drawn in instead; missing for one of the program's.</summary>
    public Guid? CustomStyle { get; set; }
    public string Comments { get; set; } = string.Empty;
}

internal sealed class RepeatingDetailDto
{
    public Guid Id { get; set; }

    /// <summary>The storey whose plan it is drawn on, or the drafting view it is drawn in.</summary>
    public Guid LevelId { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public string? Kind { get; set; }
    public double Width { get; set; }
    public double Unit { get; set; }
    public double Spacing { get; set; }
    public bool Flipped { get; set; }
    public string Comments { get; set; } = string.Empty;
}

internal sealed class AreaBoundaryDto
{
    /// <summary>The wall it was picked from and follows; none for one drawn.</summary>
    public Guid? WallId { get; set; }

    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string? Scheme { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public string Comments { get; set; } = string.Empty;

    /// <summary>How far an arc boundary bows; none for a straight one, and in a file from before.</summary>
    public double? Bulge { get; set; }
}

internal sealed class AreaDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public string? Scheme { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public string? Name { get; set; }
    public string? Number { get; set; }
    public string? Use { get; set; }
    public string Comments { get; set; } = string.Empty;
}

internal sealed class FilledRegionDto
{
    public Guid Id { get; set; }
    public Guid LevelId { get; set; }
    public List<double>? Boundary { get; set; }
    public string? Pattern { get; set; }

    /// <summary>The project's own pattern it is filled with instead; missing for one of the program's.</summary>
    public Guid? CustomPattern { get; set; }
    public bool Outlined { get; set; } = true;

    /// <summary>The program's line style its edge is drawn in; missing in files from before, medium.</summary>
    public string? OutlineStyle { get; set; }

    /// <summary>The project's own line style its edge is drawn in instead.</summary>
    public Guid? OutlineCustomStyle { get; set; }
    public string Comments { get; set; } = string.Empty;
}

/// <summary>A line style of the project's own: its weight and dashes on the paper, mm, and its colour as #RRGGBB, none for the drawing's ink.</summary>
internal sealed class LineStyleDto
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public double Weight { get; set; }
    public string? Colour { get; set; }
    public List<double>? Dashes { get; set; }
}

/// <summary>A fill pattern of the project's own: each line family as its .pat line's numbers - angle, origin, shift, spacing, dashes - in mm.</summary>
internal sealed class FillPatternDto
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool Model { get; set; }
    public List<List<double>>? Lines { get; set; }
}

internal sealed class WorksharingDto
{
    /// <summary>The central model's file.</summary>
    public string? Central { get; set; }
    public bool IsCentral { get; set; }
    public int BaseVersion { get; set; }
    public string? Active { get; set; }
    public List<WorksetDto>? Worksets { get; set; }
    public List<WorksetShownDto>? Shown { get; set; }
}

internal sealed class WorksetDto
{
    public string Name { get; set; } = string.Empty;
    public string? Kind { get; set; }
    public bool VisibleByDefault { get; set; } = true;
}

/// <summary>A workset shown or hidden in one view, against its default.</summary>
internal sealed class WorksetShownDto
{
    public string Kind { get; set; } = "FloorPlan";
    public Guid TargetId { get; set; }
    public int Index { get; set; }
    public string? ScheduleName { get; set; }
    public string Workset { get; set; } = string.Empty;
    public bool Shown { get; set; }
}

internal sealed class ColourPickDto
{
    public string By { get; set; } = "Name";
    public string Value { get; set; } = string.Empty;
    public string Colour { get; set; } = "#FFFFFF";
}

internal sealed class ColourSchemeDto
{
    public string Kind { get; set; } = "FloorPlan";
    public Guid TargetId { get; set; }
    public int Index { get; set; }
    public string By { get; set; } = "Name";
}
