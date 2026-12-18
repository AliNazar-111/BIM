using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Documents;

/// <summary>What a new project starts from: the rules it is drawn and checked to.</summary>
public enum ProjectTemplate
{
    /// <summary>A home in England: the Approved Documents, an accessible and adaptable dwelling (M4(2)), BS 7671, CIBSE's climate.</summary>
    EnglandHouse,

    /// <summary>A wheelchair user dwelling in England: Approved Document M's M4(3) on top of the rest.</summary>
    EnglandWheelchairHouse,

    /// <summary>A house in the United States: the International Residential Code, the NEC, the jurisdiction's design temperature.</summary>
    UsHouse
}

/// <summary>
/// Everything the New Project steps ask: the template, the project's particulars, where it is
/// and the ground it stands on, and how many storeys it has and how tall they are.
/// </summary>
public sealed record NewProjectSpec
{
    public ProjectTemplate Template { get; init; } = ProjectTemplate.EnglandHouse;

    public string Name { get; init; } = "Untitled Project";

    public string Number { get; init; } = string.Empty;

    public string Client { get; init; } = string.Empty;

    public string Address { get; init; } = string.Empty;

    public string BuildingType { get; init; } = string.Empty;

    /// <summary>
    /// For England's house: no planning condition asks M4(2) of it, so it is checked as a visitable dwelling, M4(1) - all a new dwelling need
    /// meet where no condition is imposed (Approved Document M Volume 1, 0.3; round 148).
    /// </summary>
    public bool Visitable { get; init; }

    /// <summary>In England, the nearest of CIBSE Guide A's stations, and how high the site is over the sea, m.</summary>
    public HeatingLocation HeatingLocation { get; init; } = HeatingLocation.London;

    public double SiteAltitude { get; init; }

    public GroundType Ground { get; init; } = GroundType.FirmClay;

    /// <summary>In the US, the jurisdiction's winter design temperature (°F, Table R301.2), ground snow load (psf) and frost line depth (mm).</summary>
    public double? WinterDesignTemperature { get; init; }

    public double GroundSnowLoad { get; init; } = 20;

    public double FrostDepth { get; init; }

    /// <summary>The storeys above the ground, their height floor to floor (mm), and whether there is a basement under them.</summary>
    public int Storeys { get; init; } = 2;

    public double StoreyHeight { get; init; } = 2700;

    public bool Basement { get; init; }
}

/// <summary>New projects made from a template and the answers to the New Project steps.</summary>
public static class ProjectTemplates
{
    /// <summary>The most storeys the steps offer.</summary>
    public const int MostStoreys = 6;

    public static string Title(this ProjectTemplate template) => template switch
    {
        ProjectTemplate.EnglandWheelchairHouse => "Wheelchair user home - England",
        ProjectTemplate.UsHouse => "House - United States",
        _ => "House - England"
    };

    public static string Description(this ProjectTemplate template) => template switch
    {
        ProjectTemplate.EnglandWheelchairHouse =>
            "Approved Document M's wheelchair user dwelling (M4(3)) - wider doors, turning circles and clear spaces - with the rest of the Approved Documents, BS 7671 and CIBSE's climate.",
        ProjectTemplate.UsHouse =>
            "The International Residential Code, the National Electrical Code and ASHRAE 62.2 - clearances, egress, receptacles and the jurisdiction's design temperature.",
        _ => "The Approved Documents - an accessible and adaptable home (M4(2)) - with BS 7671 for the electrics, BS EN 12831 for the heat loss and CIBSE's climate."
    };

    /// <summary>The standard a template checks clearances, rooms and services to.</summary>
    public static ClearanceStandard StandardOf(ProjectTemplate template) => template switch
    {
        ProjectTemplate.EnglandWheelchairHouse => ClearanceStandard.ApprovedDocumentM3,
        ProjectTemplate.UsHouse => ClearanceStandard.Irc,
        _ => ClearanceStandard.ApprovedDocumentM
    };

    // The starter types made for one country's homes, where the other has its own: a load center,
    // duplex receptacles and a tank water heater for the US, its stock doors, beds, tub and shower in
    // inches, its bath fans in cfm, its pipes and ducts in inches, its parking space in feet, its
    // footings in inches; a consumer unit, BS 1363 sockets, a shaver socket and an unvented cylinder
    // for England, its doors, beds, baths, fans, pipes and ducts in metric sizes, its parking bays
    // and footings in millimetres.
    private static readonly HashSet<string> UsTypes = new(StringComparer.Ordinal)
    {
        "Load Center - 200 A 40 Space", "Receptacle - Duplex 15 A", "Receptacle - Duplex 20 A Countertop", "Switch - Single Pole", "Water Heater - Electric 50 gal", "Water Heater - Gas 50 gal", "Range - Gas 30 in", "Dryer - Gas 27 in", "Fireplace - Gas Direct Vent 36 in",
        "Exterior Door - 36 x 80 in", "Interior Door - 30 x 80 in", "Interior Door - 32 x 80 in", "Garage Entry Door - 36 x 80 in, 20 min", "Double Hung Twin - 60 x 60 in",
        "Double Hung - 36 x 60 in", "Casement - 24 x 48 in",
        "Bed - Twin 38 x 75 in", "Bed - Full 54 x 75 in", "Bed - Queen 60 x 80 in", "Bed - King 76 x 80 in", "Bed - California King 72 x 84 in",
        "Bathtub - 60 x 30 in", "Shower - 36 x 36 in", "Exhaust Fan - Bath 50 cfm", "Exhaust Fan - Bath 80 cfm", "HRV - 150 cfm", "Heat Pump - Air Source 3 ton", "Chiller - Air-Cooled 30 ton", "Fan Coil Unit - 400 cfm",
        "Air Handler - 4000 cfm", "VAV Box - 400 cfm", "Supply Diffuser - 24 x 24 in, 300 cfm", "Return Grille - 24 x 24 in, 300 cfm",
        "Round - Galvanized Steel (in)", "Flexible - Insulated (in)", "Rectangular - Galvanized Steel (in)", "PVC DWV - Schedule 40 (ASTM D2665)",
        "Copper - Type L (ASTM B88)", "PEX - CTS SDR 9 (ASTM F876)", "Steel - Schedule 40 Black (ASTM A53)",
        "Parking Space - 9 x 18 ft", "Parking Space - Accessible 96 + 60 in", "Turning Circle - 60 in",
        "Footing - 16 x 8 in", "Footing - 24 x 10 in", "Pad Footing - 24 x 24 x 12 in",
        "Townhouse Area Separation Wall - 2 hr Gypsum Liner Panels", "Unit Separation Wall - 2x4 Studs, 5/8 in Type X Each Side, 1 hr", "Floor - 2x10 Joists, 5/8 in Type X Ceiling, 1 hr",
        "Roof - Asphalt Shingles on Plywood, 2x8 Rafters", "Roof - Asphalt Shingles on FRT Plywood, 2x8 Rafters",
        "Wood Frame 2x6 - Board and Batten", "Wood Frame 2x6 - Cedar Shingles", "Wood Frame 2x6 - Stucco",
        "Double Hung - 36 x 60 in, Louvred Shutters", "Stair - Wood, 7 3/4 in Rise, 10 in Tread", "Casement - 30 x 48 in, Egress",
        "Stair - Concrete Pan, 7 in Rise, 11 in Tread", "Demising Wall - Staggered Studs, 5/8 in Type X Each Side, 1 hr, STC 51",
        "Base Cabinet - 24 in", "Base Cabinet - 36 in", "Sink Base - 36 in", "Roof - Standing Seam Steel on Plywood, 2x8 Rafters",
        "Cable Tray - Ventilated Trough, Galvanized (in)", "Cable Ladder - Aluminum (in)", "Wireway - Steel (in)",
        "Conduit - EMT (in)", "Conduit - Rigid Metal, RMC (in)", "Conduit - PVC Schedule 40 (in)", "Busway - Copper, Plug-in (in)",
        // The US's equivalents of England's specialist types (2026-12-04 audit).
        "Elevator - Car 80 x 51 in, Door 42 in Centered", "Elevator - Car 68 x 51 in, Door 36 in Side", "Elevator - Car 60 x 60 in, Door 36 in", "Platform Lift - Enclosed 36 x 60 in", "Wheelchair Space - 36 x 48 in", "Wheelchair Space - Side Entry 36 x 60 in", "Service Counter - 36 in Long at 36 in", "Check-out Counter - 38 in", "Assistive Listening - Induction Loop Driver", "Fire Alarm Control Unit - UL 864", "Manual Pull Station - Double Action, UL 38", "Horn/Strobe - Wall, 75 cd", "Strobe - Ceiling, 110 cd", "Smoke Detector - Photoelectric, UL 268", "Heat Detector - Fixed 135 °F, UL 521", "EV Charger - Level 2, 7.7 kW Wall", "EV Charger - Level 2, 2 x 7.7 kW Pedestal", "Grease Interceptor - Hydromechanical 50 gpm", "Grease Interceptor - Gravity 1000 gal", "Exit Sign - LED, UL 924", "Emergency Light - Twin Head, UL 924", "Network Interface Device - Fiber", "Fire Hydrant - Dry Barrel, AWWA C502"
    };

    private static readonly HashSet<string> EnglishTypes = new(StringComparer.Ordinal)
    {
        "Wheelchair Storage and Transfer Space - 1700 x 1100",
        "Consumer Unit - 12 Way", "Socket - Double", "Switch - One Gang", "Shaver Socket", "Hot Water Cylinder - Unvented 210 l", "Cooker - Gas 600", "Gas Fire - Inset 600",
        "Single - 900 x 2100", "Single - 1000 x 2100", "Front Door - 1000 x 2100", "Fire Door FD30S - 900 x 2100",
        "Double Hung - 900 x 1500", "Casement - 1200 x 1200",
        "Bed - Single 900 x 1900", "Bed - Small Double 1200 x 1900", "Bed - Double 1350 x 1900", "Bed - King 1500 x 2000", "Bed - Super King 1800 x 2000",
        "Bath - 1700 x 700", "Bath - 1800 x 800", "Shower Tray - 900 x 900", "Extract Fan - 100 (15 l/s)", "Extract Fan - 150 (60 l/s)",
        "Heat Recovery Unit - 75 l/s", "Background Ventilator - 5000 mm²", "Heat Pump - Air Source 7 kW",
        "Chiller - Air-Cooled 100 kW", "Fan Coil Unit - Ceiling Void 3.0 kW", "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe", "Chilled Beam - Passive 1200, 400 W", "Chilled Beam - Active 2400, 1200 W",
        "Air Handling Unit - 2.0 m³/s, Heat Recovery", "VAV Box - 200 l/s", "VAV Box - 250 l/s, Reheat", "Return Air Grille - Square 600, 80 l/s",
        "Round - Galvanised Spiral", "Round - PVC Rigid", "Flat Channel - PVC", "Flexible - Insulated", "Rectangular - Galvanised Steel",
        "PVC-U Soil and Waste - BS EN 1329", "PVC-U Drain - BS EN 1401", "Copper - BS EN 1057", "PE-X",
        "Parking Bay - 2400 x 4800", "Parking Bay - Accessible 3600 x 6000", "Turning Circle - 1500",
        "Strip Footing - 450 x 225", "Strip Footing - 600 x 225", "Strip Footing - 750 x 300", "Strip Footing - 900 x 300", "Strip Footing - 1100 x 400",
        "Pad Footing - 600 x 600 x 300", "Pad Footing - 900 x 900 x 350", "Pad Footing - 1200 x 1200 x 450", "Pad Footing - 1500 x 1500 x 600",
        "Cable Tray - Perforated, Galvanised", "Cable Ladder - Galvanised", "Cable Basket - Zinc Plated", "Cable Trunking - Galvanised", "Cable Tray - PVC",
        "Conduit - Galvanised Steel", "Conduit - PVC, Heavy Gauge", "Busbar Trunking - Aluminium",
        // Types made to England's rules - their descriptions citing the Approved Documents and British Standards - offered to England only (2026-12-04 audit).
        "Lift Landing Door - Sliding 900 x 2100", "Fire Exit Double - Panic Bars 1800 x 2100", "Automatic Sliding Entrance - 2000 x 2200", "Fire Door FD30S Vision Panel - 1000 x 2100",
        "Fire Door FD60S - 1000 x 2100", "Cot - 600 x 1200", "WC - Close Coupled, 480 Seat", "Basin - Finger Rinse 350",
        "Passenger Lift - 8 Person, Car 1100 x 1400", "Passenger Lift - 17 Person, Car 2000 x 1400", "Firefighting Lift - Car 1100 x 1400, BS EN 81-72", "Lifting Platform - Enclosed, 1100 x 1400",
        "Wheelchair Space - 900 x 1400", "Refuge - Wheelchair Space 900 x 1400", "Wheelchair Space - Removable Seats 900 x 1400", "Reception Counter - Lowered 1500 at 760, Knee Recess",
        "Bar Counter - Lowered 1200 at 850", "Induction Loop - Room Amplifier", "Wall Light - Outdoor, Dusk to Dawn", "Emergency Light - Non-maintained LED 3 h",
        "Exit Sign - Running Man, Maintained", "Pumping Station - Package 600 l", "Air Admittance Valve - 110", "Duct Smoke Detector",
        "Manual Call Point - BS EN 54-11 Type A", "Grease Separator - Below Ground NS 2", "Grease Trap - Under Sink 40 l", "Supply Diffuser - Square 600, 80 l/s",
        "Bank Counter - Lowered 1500 at 760, Knee Recess", "Door Entry Panel - Audio and Video", "Door Entry Handset - Video", "Fused Spur - Switched 13 A, Door Opener",
        "Emergency Door Release - Green, BS 7273-4 Type A", "Fire Alarm Sounder - BS EN 54-3", "Visual Alarm Beacon - BS EN 54-23", "Smoke Detector - Optical, BS EN 54-7",
        "Heat Detector - BS EN 54-5", "Fire Alarm Panel - BS EN 54-2", "EV Charge Point - 7.4 kW Wall", "EV Charge Point - 2 x 7.4 kW Pedestal",
        "EV Future Connection Location", "EV Future Connection Location - 2 Spaces", "Network Termination Point - Fibre", "Comms Access Point - External Box",
        "Common Access Point - Comms Cabinet", "Fire Hydrant - Underground, BS 750", "Ceiling - Acoustic Mineral Fibre Tile 15mm", "Separating Wall - Dense Blockwork 215mm",
        "Cavity Wall - Brick on Medium Dense Block 315mm", "Firefighting Shaft - Reinforced Concrete 200mm", "Ceiling - Two Layers Plasterboard under 200mm Mineral Wool", "Roof - Water Reed Thatch 300mm on Insulated Rafters",
        "Stone Wall - Rubble 500mm, Insulated Lining",
        // A school's, sized and cited for England's (round 194).
        "Pupil Desk - Double 1200 x 600", "Pupil Chair - 380 Seat", "Teacher's Desk - 1400 x 700", "Interactive Whiteboard - 1900 x 1200", "Medical Couch - 1850 x 600",
        // A hospital's (round 199).
        "Hospital Bed - 1000 x 2370", "Bed Passenger Lift - Car 1800 x 2700, HTM 08-02",
        // Healthcare premises' circulation (round 201).
        "Lift Landing Door - Sliding 1200 x 2100, HBN 00-04", "Lift Landing Door - Sliding 1500 x 2200, Bed Lift", "Bed Door - Double 1800 x 2100, FD30S Vision Panels",
        "Stair - Concrete, Healthcare 170 Rise, 300 Going",
        // Healthcare premises' acoustics (round 202).
        "Acoustic Door - 1000 x 2100, FD30S Rw 35 Seals", "Stud Wall - Two Layers Each Side 130mm, Rw 56",
        // Healthcare premises' ventilation (round 203).
        "Supply Diffuser - Four-Way Blow 600, 250 l/s, Theatre", "Extract Grille - Square 600, 80 l/s",
        // A hospital's in-patient rooms (round 204).
        "Basin - Clinical Wash-Hand 500, No Plug or Overflow",
        // A hospital's critical care unit (round 205).
        "Isolation Door - Unequal Pair 1500 x 2100, FD30S Sealed",
        // Healthcare premises' clinical rooms (round 206).
        "Examination Couch - Three-Section 1950 x 700",
        // A nursery's (round 207).
        "Nappy Changing Unit - 1200 x 700, with Steps",
        // Healthcare's assisted bathroom (round 208).
        "Bath - Assisted, Variable Height 2400 x 800",
        // Healthcare's medical gases (round 209).
        "Medical Gas Terminal Unit - Oxygen", "Medical Gas Terminal Unit - Medical Air 400 kPa", "Medical Gas Terminal Unit - Surgical Air 700 kPa",
        "Medical Gas Terminal Unit - Vacuum", "Medical Gas Terminal Unit - AGSS", "Medical Gas Area Valve Service Unit - 4 Gas", "Medical Gas Area Alarm Panel",
        // Healthcare's dirty utilities and cleaners' rooms (round 210).
        "Slop Hopper - Hospital Pattern 500 x 550", "Macerator - Pulp Disposal 450 x 600", "Janitorial Sink - Floor Standing 600 x 500",
        // Healthcare's Medical IT socket (round 214) and nurse call (round 216).
        "Socket - Double, Unswitched, Medical IT", "Nurse Call - Bedhead Unit, Patient Call, Staff Emergency and Reset", "Nurse Call - Cardiac Alarm Switch",
        "Nurse Call - Staff Emergency Switch", "Nurse Call - Reset Unit", "Nurse Call - Overdoor Indicator", "Nurse Call - Staff Base Indicator Panel",
        "Attack Alarm - Wall Push-Button",
        // Hospital pattern WCs (round 218).
        "WC - Back to Wall, Hospital Pattern, Rimless 550", "WC - Wall Hung, Hospital Pattern, Rimless 550", "WC - Back to Wall, Hospital Pattern, Rimless 750, 480 Seat"
    };

    /// <summary>
    /// Whether a type is one the project's country is offered: a US project is not offered a
    /// consumer unit, a 900 x 2100 door or a parking bay in millimetres, nor an English one a
    /// load center, a queen bed or a parking space in feet. A type made or brought in by hand is
    /// offered to both.
    /// </summary>
    public static bool Fits(BimDocument document, Elements.ElementType type) =>
        document.ProjectInformation.ClearanceStandard.IsUs() ? !EnglishTypes.Contains(type.Name) : !UsTypes.Contains(type.Name);

    /// <summary>What a storey is called, counting up from the ground: the UK's ground and first floors, the US's first and second.</summary>
    public static string StoreyName(ProjectTemplate template, int index)
    {
        string[] ordinals = { "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh" };
        if (template == ProjectTemplate.UsHouse) return $"{ordinals[Math.Min(index, ordinals.Length - 1)]} Floor";
        return index == 0 ? "Ground Floor" : $"{ordinals[Math.Min(index - 1, ordinals.Length - 1)]} Floor";
    }

    /// <summary>
    /// A new project as the steps set it out: the template's types and settings, the project's
    /// particulars, its site and ground, and a level for each storey - a basement under them if
    /// asked, and the roof's over the top one.
    /// </summary>
    public static BimDocument Create(NewProjectSpec spec)
    {
        var document = BimDocument.CreateDefault();
        var info = document.ProjectInformation;
        info.Name = string.IsNullOrWhiteSpace(spec.Name) ? "Untitled Project" : spec.Name.Trim();
        info.Number = spec.Number.Trim();
        info.Client = spec.Client.Trim();
        info.Address = spec.Address.Trim();
        info.BuildingType = spec.BuildingType.Trim();
        info.ClearanceStandard = spec.Template == ProjectTemplate.EnglandHouse && spec.Visitable ? ClearanceStandard.ApprovedDocumentM1 : StandardOf(spec.Template);
        info.Units = spec.Template == ProjectTemplate.UsHouse ? UnitSystem.Imperial : UnitSystem.Metric;
        info.Ground = spec.Ground;
        info.SiteAltitude = Math.Max(0, spec.SiteAltitude);
        if (spec.Template == ProjectTemplate.UsHouse)
        {
            info.WinterDesignTemperature = spec.WinterDesignTemperature;
            info.GroundSnowLoad = Math.Max(0, spec.GroundSnowLoad);
            info.FrostDepth = Math.Max(0, spec.FrostDepth);
        }
        else
        {
            info.HeatingLocation = spec.HeatingLocation;

            // An English project is set out on British National Grid; its survey point and site are left for the surveyor's figures.
            info.MapCrs = "EPSG:27700";
        }

        // A level for each storey from the ground up, and the roof's over the top one - the template's two levels the first of them.
        var storeys = Math.Clamp(spec.Storeys, 1, MostStoreys);
        var height = Math.Clamp(spec.StoreyHeight, 2000, 6000);
        var levels = document.Levels.OrderBy(level => level.Elevation).ToList();
        for (var i = 0; i <= storeys; i++)
        {
            var level = i < levels.Count ? levels[i] : new Level();
            level.Name = i == storeys ? "Roof" : StoreyName(spec.Template, i);
            level.Elevation = i * height;
            if (i >= levels.Count) document.AddLevel(level);
        }

        if (spec.Basement) document.AddLevel(new Level { Name = "Basement", Elevation = -height });
        return document;
    }
}
