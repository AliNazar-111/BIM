namespace BIMDesigner.Core.Elements;

/// <summary>
/// Element categories (specification section 2.1). A category decides default behaviour,
/// graphics and which parameters an element offers. Only the categories the application
/// can currently place are listed; the rest arrive with their phase.
/// </summary>
public enum BuiltInCategory
{
    Walls,
    Floors,
    Roofs,
    Ceilings,
    Doors,
    Windows,
    Columns,
    StructuralColumns,
    StructuralFraming,
    StructuralFoundations,
    Stairs,
    Railings,
    Rooms,
    Grids,
    Dimensions,
    Tags,
    TextNotes,
    Sections,
    Sheets,
    Furniture,
    Casework,
    PlumbingFixtures,
    SpecialtyEquipment,
    Planting,
    Entourage,
    GenericModels,
    Ducts,
    Pipes,
    LightingFixtures,
    WallSweeps,
    WallReveals,
    WallOpenings,
    CurtainPanels,
    Profiles,
    Fascias,
    Gutters,
    RoofSoffits,
    RoofWindows,
    ShaftOpenings,
    Downpipes,
    RoofDrains,
    Chimneys,
    Parts,

    /// <summary>Radiators and the like: the heating.</summary>
    MechanicalEquipment,

    /// <summary>Sockets.</summary>
    ElectricalFixtures,

    /// <summary>Light switches.</summary>
    LightingDevices,

    /// <summary>The ground: a toposurface.</summary>
    Topography,

    /// <summary>Ramps: their flights and landings, kerbs and handrails.</summary>
    Ramps,

    /// <summary>Pads graded into the ground: patios, drives, terraces, level ground for the building.</summary>
    Pads,

    /// <summary>The lines round a property.</summary>
    PropertyLines,

    /// <summary>Spot elevations: heights read off the model in plan.</summary>
    SpotElevations,

    /// <summary>Smoke, heat and carbon monoxide alarms.</summary>
    FireAlarmDevices,

    /// <summary>The consumer unit, a distribution board.</summary>
    ElectricalEquipment,

    /// <summary>Parking bays marked out on a drive or a car park.</summary>
    Parking,

    /// <summary>Slab edges: thickened edges, edge beams and kerbs run along floors.</summary>
    SlabEdges,

    /// <summary>Masses: the shape of a building before it is one, its faces made into walls, floors and roofs.</summary>
    Masses,

    /// <summary>Views of the model kept by name: 3D views and cameras, walkthroughs.</summary>
    Views,

    /// <summary>Interior elevation markers: each arrow a view of the wall it points at.</summary>
    Elevations,

    /// <summary>Callouts: a part of a plan or section drawn larger as a view of its own.</summary>
    Callouts,

    /// <summary>View templates: named sets of view settings, applied to views or governing them.</summary>
    ViewTemplates,

    /// <summary>Revision clouds: round what a revision of the drawings changed.</summary>
    RevisionClouds,

    /// <summary>Keynote tags: an element's, a material's or a note's keynote, keyed to a legend.</summary>
    KeynoteTags,

    /// <summary>Eaves: what is built under a roof's overhang - rafter tails, soffits, friezes, mouldings and brackets.</summary>
    Eaves,

    /// <summary>Curtain wall mullions: the types of the bars on a curtain wall's grid lines.</summary>
    CurtainWallMullions,

    /// <summary>Room separation lines: lines that bound rooms where no wall does.</summary>
    RoomSeparationLines,

    /// <summary>Piping systems: cold and hot water, heating, foul water and gas, each a network of fittings.</summary>
    PipingSystems,

    /// <summary>Duct systems: the air drawn out by fans and cooker hoods, and a heat recovery unit's supply, extract and outside air.</summary>
    DuctSystems,

    /// <summary>Electrical circuits from a consumer unit, and the link between the smoke alarms.</summary>
    ElectricalCircuits,

    /// <summary>The drains' access points and where they run to: rodding eyes, chambers, manholes, outfalls and soakaways.</summary>
    Drainage,

    /// <summary>Air terminals: the valves and grilles air is supplied and extracted through, and the terminals outside.</summary>
    AirTerminals,

    /// <summary>Groups: elements kept together as one, placed again as more of the same group.</summary>
    ModelGroups,

    /// <summary>Drawings brought in from DWG or DXF files to work over: underlays, not built.</summary>
    ImportedDrawings,

    /// <summary>Fire sprinklers: the heads in the ceilings and the valve set their supply comes in by.</summary>
    Sprinklers,

    /// <summary>Other models linked in: projects and IFC files drawn with this one, read from their own files and reloaded as they change.</summary>
    LinkedModels,

    /// <summary>Lines drawn in a view and nowhere else: the linework of a detail, or a note drawn over a plan.</summary>
    DetailLines,

    /// <summary>Areas filled with a pattern in a view: the cut materials of a detail, a zone hatched on a plan.</summary>
    FilledRegions,

    /// <summary>Lines splitting an area plan by hand into areas: a tenancy's edge, a zone's.</summary>
    AreaBoundaries,

    /// <summary>The areas an area plan is split into, each named and measured where it is placed.</summary>
    Areas,

    /// <summary>Details drawn in a view and nowhere else, over and over along a line: brick courses, insulation, timbers.</summary>
    DetailComponents,

    /// <summary>Pictures brought in to work over - a map, an aerial photograph, a scanned survey: underlays, not built.</summary>
    RasterImages,

    /// <summary>Pipe accessories: the valves on pipes - servicing, stop, double check and drain-off.</summary>
    PipeAccessories,

    /// <summary>Cavity barriers: lines in the voids over ceilings and in roof spaces, closing and dividing them (Approved Document B 5.17, 9.2).</summary>
    CavityBarriers,

    /// <summary>Cable trays, ladders, baskets and trunking: what carries the circuits' cables (round 186).</summary>
    CableTrays,

    /// <summary>Pipe fittings - bends, tees, reducers - where pipes meet, worked out from how they meet rather than kept (round 187).</summary>
    PipeFittings,

    /// <summary>Duct fittings likewise (round 187).</summary>
    DuctFittings,

    /// <summary>Scope boxes: boxes over part of the building that plans are cropped to (round 228).</summary>
    ScopeBoxes,

    /// <summary>Loads placed on the structure - at a point, along a line, over an area (round 236).</summary>
    StructuralLoads,

    /// <summary>Trusses: chords and webs laid out over a span (round 237).</summary>
    StructuralTrusses,

    /// <summary>Conduits: the tubes cables are drawn through (round 245).</summary>
    Conduits,

    /// <summary>Conduits' bends and boxes, worked out from how they meet rather than kept (round 245).</summary>
    ConduitFittings,

    /// <summary>Busways - busbar trunking - and the boards tapped off them (round 245).</summary>
    Busways,

    /// <summary>Busways' elbows, tees, tap-off and end feed units, likewise (round 245).</summary>
    BuswayFittings,

    /// <summary>Cable trays' and trunking's bends, tees and reducers, likewise (round 245).</summary>
    CableTrayFittings
}

/// <summary>Design phase of an element (specification section 7, "Phasing").</summary>
public enum DesignPhase
{
    Existing,
    New,
    Temporary,
    Future
}
