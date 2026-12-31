using System.Text.RegularExpressions;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Parameters;

/// <summary>
/// The Uniclass 2015 code each type in the library is classified to as a project starts: a system's from the Systems table (Ss, v1.25)
/// for what is built up of several products - a wall, a floor, a roof, a ceiling, a stair, a frame, a foundation - and a product's from
/// the Products table (Pr, v1.25) for what is bought as one: a doorset, a window, a basin, a boiler, a luminaire, a pipe. Each code and
/// title as NBS publishes it; a type nothing in the tables names - a person, a car, a turning circle - left uncoded. What a schedule, the
/// IFC's IfcClassificationReference and COBie's Type sheet carry.
/// </summary>
public static class LibraryClassification
{
    /// <summary>A curtain wall's glazed panels and the brackets anchoring its mullions to the floors: parts of it no type of the model's names (2026-12-04 audit).</summary>
    public const string CurtainPanels = "Pr_25_71_33_42", CurtainAnchor = "Pr_20_85_09_23";

    /// <summary>The Systems and Products codes the library is classified to, with their titles as published.</summary>
    public static readonly IReadOnlyDictionary<string, string> Titles = new Dictionary<string, string>
    {
        // Walls
        ["Ss_20_60"] = "Retaining wall systems",
        ["Ss_25_10_20"] = "Curtain walling systems",
        ["Ss_25_10_20_85"] = "Stick curtain walling systems",
        ["Pr_25_71_33_42"] = "Insulated glass units (IGUs)",
        ["Pr_20_85_09_23"] = "Curtain wall adjustable support brackets",
        ["Ss_25_10_30_35"] = "Gypsum board partition systems",
        ["Ss_25_10_32_90"] = "Timber wall framing systems",
        ["Ss_25_10_35_35"] = "Glazed screen systems",
        ["Ss_25_11_16_70"] = "Reinforced concrete wall structure systems",
        ["Ss_25_11_90"] = "Timber wall systems",
        ["Ss_25_13_50"] = "Masonry wall systems",
        ["Ss_25_13_50_56"] = "Masonry internal partition systems",
        ["Ss_25_14_63"] = "Post, rail and board fence systems",
        ["Ss_25_60_05_05"] = "Balustrade and guarding systems",
        // Floors, roofs, ceilings
        ["Ss_30_12_33_90"] = "Timber-framed floor systems",
        ["Ss_30_12_85_70"] = "Reinforced concrete deck systems",
        ["Ss_30_25_10"] = "Board and sheet ceiling systems",
        ["Ss_30_25_10_26"] = "External ceiling systems",
        ["Ss_30_25_22_51"] = "Modular suspended ceiling systems",
        ["Ss_30_40_30"] = "Flat roof covering systems",
        ["Ss_30_40_32"] = "Framed glazed roof systems",
        ["Ss_30_40_92_85"] = "Thatch roofing systems",
        ["Ss_30_40_95"] = "Unit roofing systems",
        ["Ss_30_40_95_10"] = "Bitumen membrane shingle roofing systems",
        ["Ss_30_40_95_40"] = "Interlocking tile roofing systems",
        ["Ss_30_40_95_55"] = "Natural slate roofing systems",
        ["Ss_30_40_95_65"] = "Plain tile roofing systems",
        ["Ss_30_40_95_74"] = "Roofing edges and junction systems",
        // Stairs and ramps
        ["Ss_35_10_25_83"] = "Suspended external ramp systems",
        ["Ss_35_10_40_42"] = "Internal stair systems",
        ["Ss_35_10_85_15"] = "Concrete stair or ramp systems",
        ["Ss_35_10_85_35"] = "Heavy steel stair or ramp systems",
        // Frame and foundations
        ["Ss_20_05_15_70"] = "Reinforced concrete pad and strip foundation systems",
        ["Ss_20_05_15_91"] = "Unreinforced concrete pad and strip foundation systems",
        ["Ss_20_20_75_35"] = "Heavy steel beam systems",
        ["Ss_20_20_75_70"] = "Reinforced concrete beam systems",
        ["Ss_20_20_75_85"] = "Timber beam systems",
        ["Ss_20_30_75_35"] = "Heavy steel column systems",
        ["Ss_20_30_75_70"] = "Reinforced concrete column systems",
        ["Ss_20_30_75_85"] = "Timber column systems",
        // Chimneys, lifts, cold rooms
        ["Ss_37_17_13"] = "Chimney systems",
        ["Ss_37_17_13_50"] = "Masonry chimney stack systems",
        ["Ss_80_50_60"] = "Passenger and goods lift systems",
        ["Ss_60_60_15_10"] = "Catering cold room systems",
        ["Ss_50_70_85_34"] = "Geocellular soakaway systems",
        // Doors, windows, roof windows
        ["Pr_30_59_24"] = "Doorsets",
        ["Pr_30_59_24_28"] = "Fire doorsets",
        ["Pr_30_59_34"] = "Gates and turnstiles",
        ["Pr_30_59_24_75"] = "Sectional overhead doorsets",
        ["Pr_30_59_24_81"] = "Sliding folding doorsets",
        ["Pr_30_59_46_46"] = "Lift landing doorsets",
        ["Pr_30_59_98"] = "Window units",
        ["Pr_30_59_72_42"] = "Individual rooflights",
        // Roof edges, trims, mullions
        ["Pr_65_50_35_06"] = "Aluminium eaves gutters",
        ["Pr_65_50_35_15"] = "Copper eaves gutters",
        ["Pr_65_50_35_31"] = "Galvanized steel eaves gutters",
        ["Pr_65_50_35_92"] = "Unplasticized polyvinyl chloride (PVC-U) eaves gutters",
        ["Pr_65_50_35_98"] = "Zinc eaves gutters",
        ["Pr_35_90_28_02"] = "Aluminium fascias",
        ["Pr_35_90_28_11"] = "Carbon steel fascias",
        ["Pr_35_90_28_83"] = "Stainless steel fascias",
        ["Pr_35_90_28_97"] = "Wood trim boards",
        ["Pr_35_90_28"] = "External trims and sills",
        // Skirtings, cornices and mouldings
        ["Pr_35_90_43"] = "Interior wall and ceiling trims",
        ["Pr_35_90_43_02"] = "Aluminium skirtings",
        ["Pr_35_90_43_54"] = "Medium-density fibreboard (MDF) mouldings and trims",
        ["Pr_35_90_43_58"] = "Medium-density fibreboard (MDF) skirtings",
        ["Pr_35_90_43_59"] = "Metal skirtings",
        ["Pr_35_90_43_62"] = "Plaster cornices",
        ["Pr_35_90_43_63"] = "Plastics skirtings",
        ["Pr_35_90_43_67"] = "Preformed plasterboard cornices",
        ["Pr_35_90_43_74"] = "Rubber cove skirtings",
        ["Pr_35_90_43_85"] = "Stainless steel skirtings",
        ["Pr_35_90_43_94"] = "Wood mouldings and trims",
        ["Pr_35_90_43_98"] = "Wood skirtings",
        ["Pr_25_93_51_56"] = "Natural stone cornices",
        ["Pr_65_50_35_02"] = "Aluminium combined fascias, soffits and gutters",
        ["Pr_65_50_35_91"] = "Unplasticized polyvinyl chloride (PVC-U) combined fascias, soffits and gutters",
        ["Pr_65_52_03_04"] = "Aluminium rainwater pipes and fittings",
        ["Pr_65_52_03_11"] = "Cast iron rainwater pipes and fittings",
        ["Pr_65_52_03_19"] = "Copper rainwater pipes and fittings",
        ["Pr_65_52_03_31"] = "Galvanized steel rainwater pipes and fittings",
        ["Pr_65_52_03_80"] = "Stainless steel rainwater pipes and fittings",
        ["Pr_65_52_03_88"] = "Unplasticized polyvinyl chloride (PVC-U) rainwater pipes and fittings",
        ["Pr_65_52_03_99"] = "Zinc rainwater pipes and fittings",
        ["Pr_35_90_43_58"] = "Medium-density fibreboard (MDF) skirtings",
        ["Pr_35_90_43_51"] = "Medium-density fibreboard (MDF) dado rails",
        ["Pr_35_90_43_62"] = "Plaster cornices",
        ["Pr_20_76_51_51"] = "Metal mullions and transoms",
        ["Pr_20_76_88_89"] = "Timber mullions and transoms",
        // Pipes and ducts
        ["Pr_65_52_63_17"] = "Copper pipelines",
        ["Pr_65_52_63_18"] = "Copper pipeline fittings",
        ["Pr_65_52_63_79"] = "Stainless steel pipeline fittings",
        ["Pr_65_52_63_83"] = "Steel pipeline fittings",
        ["Pr_65_52_63_23"] = "Cross-linked polyethylene (PE-X) pipes and fittings",
        ["Pr_65_52_63_78"] = "Stainless steel pipelines",
        ["Pr_65_52_63_82"] = "Steel pipelines",
        ["Pr_65_52_03_87"] = "Unplasticized polyvinyl chloride (PVC-U) above-ground drainage pipes and fittings",
        ["Pr_65_52_07_88"] = "Unplasticized polyvinyl chloride (PVC-U) solid wall below-ground drainage pipes and fittings",
        ["Pr_65_70_11_12"] = "Cable baskets",
        ["Pr_65_70_11_14"] = "Cable ladders",
        ["Pr_65_70_11_17"] = "Cable trays",
        ["Pr_65_70_11_18"] = "Cable trunking",
        ["Pr_65_70_11_41"] = "Insulating cable trays",
        ["Pr_65_70_11_71"] = "Rigid conduit",
        ["Pr_65_70_11_20"] = "Conduit fittings",
        ["Pr_60_70_48_66"] = "Power busbar trunking",
        ["Pr_60_70_48_09"] = "Busbar trunking tap-off units",
        ["Pr_60_70_48_07"] = "Busbar trunking feed units",
        ["Pr_80_77_28_08"] = "Cable junction boxes",
        ["Pr_65_65_25_13"] = "Circular plastics ductwork and fittings",
        ["Pr_65_65_25_14"] = "Circular sheet metal ductwork and fittings",
        ["Pr_65_65_25_32"] = "Flexible ductwork",
        ["Pr_65_65_25_71"] = "Rectangular plastics ductwork and fittings",
        ["Pr_65_65_25_72"] = "Rectangular sheet metal ductwork and fittings",
        // Air terminals and ventilation
        ["Pr_30_59_94_90"] = "Trickle vents",
        ["Pr_70_65_04"] = "Air terminals and diffusers",
        ["Pr_70_65_04_02"] = "Air diffusers",
        ["Pr_70_65_04_03"] = "Air grilles",
        ["Pr_70_65_04_24"] = "Domestic air diffusers and grilles",
        ["Pr_70_65_04_56"] = "Natural smoke and heat exhaust ventilators",
        ["Pr_70_65_04_91"] = "Variable air volume (VAV) fan-assisted and heated terminal units",
        ["Pr_70_65_04_92"] = "Variable air volume (VAV) heated terminal units",
        ["Pr_70_65_04_93"] = "Variable air volume (VAV) fan-assisted terminal units",
        ["Pr_70_65_04_94"] = "Variable air volume (VAV) terminal units",
        ["Pr_60_65_03_86"] = "Supply air-handling units",
        ["Pr_60_65_03_87"] = "Supply and return air-handling units",
        ["Pr_65_67_29"] = "Fans",
        ["Pr_60_60_36"] = "Heat recovery distribution equipment",
        ["Pr_60_65_94_45"] = "Kitchen canopies",
        ["Pr_60_65_94_46"] = "Kitchen extractor hoods",
        // Casework and furniture
        ["Pr_40_30_87"] = "Storage units and cupboards",
        ["Pr_40_30_87_25"] = "Drawer units",
        ["Pr_40_30_87_31"] = "Floor-standing kitchen cupboards",
        ["Pr_40_30_87_48"] = "Lockers",
        ["Pr_40_30_87_95"] = "Wall-mounted kitchen cupboards",
        ["Pr_40_30_87_96"] = "Wardrobes",
        ["Pr_40_30_78"] = "Shelves, hangers and racks",
        ["Pr_40_30_78_16"] = "Clothes rails",
        ["Pr_40_30_78_35"] = "Gym weights storage racks",
        ["Pr_40_30_30_79"] = "Servery counters",
        ["Pr_40_30_75_38"] = "Home and office safes",
        ["Pr_40_30_65_65"] = "Point of sale units",
        ["Pr_40_50_06"] = "Beds",
        ["Pr_40_50_06_10"] = "Bunk beds",
        ["Pr_40_50_06_16"] = "Cots",
        ["Pr_40_50_12"] = "Chairs, seats and benches",
        ["Pr_40_50_12_05"] = "Auditorium chairs",
        ["Pr_40_50_12_26"] = "Easy chairs",
        ["Pr_40_50_12_81"] = "Sofas",
        ["Pr_40_50_21"] = "Desks and tables",
        ["Pr_40_50_21_14"] = "Coffee tables",
        ["Pr_40_50_21_32"] = "Food preparation tables",
        ["Pr_40_50_31_71"] = "Restaurant booths",
        ["Pr_40_50_51"] = "Medical chairs and couches",
        ["Pr_40_50_51_28"] = "Examination and treatment couches",
        ["Pr_40_30_25_42"] = "Interactive whiteboards",
        ["Pr_40_70_22_05"] = "Automated teller machines",
        ["Pr_70_75_15_14"] = "Combined photocopier-printer-scanners",
        ["Pr_80_77_27_42"] = "IT and telecommunications equipment racks",
        ["Pr_70_55_51_52"] = "Terminal units",
        ["Pr_65_54_33_55"] = "Medical gas valve service units",
        ["Pr_75_50_51_52"] = "Medical gas area alarm panels",
        ["Pr_40_70_84"] = "Sports equipment",
        ["Pr_40_70_84_27"] = "Exercise bikes",
        ["Pr_40_70_84_91"] = "Treadmills",
        // Appliances
        ["Pr_40_70_17_22"] = "Commercial electric deep fat fryers",
        ["Pr_40_70_17_43"] = "Commercial general-purpose electric ovens",
        ["Pr_40_70_21_24"] = "Domestic dishwashers",
        ["Pr_40_70_24_25"] = "Electric free-standing cookers",
        ["Pr_40_70_25_47"] = "Laundry washing machines",
        ["Pr_40_70_26_72"] = "Refrigerators",
        ["Pr_40_70_47_91"] = "Tumble dryers",
        ["Pr_40_70_62_37"] = "Hand dryers",
        // Sanitary
        ["Pr_40_20_06_08"] = "Baths",
        ["Pr_40_20_06_84"] = "Shower trays",
        ["Pr_40_20_93_82"] = "Wall-hung urinals",
        ["Pr_40_20_93_94"] = "WC pans",
        ["Pr_40_20_93_97"] = "WC suites",
        ["Pr_40_20_76_06"] = "Baby changing units",
        ["Pr_40_20_93_36"] = "Health care macerators",
        ["Pr_40_20_93_37"] = "Hospital pattern disposal units",
        ["Pr_40_20_96_35"] = "Healthcare clinical washbasins",
        ["Pr_40_20_96_44"] = "Janitorial sinks",
        ["Pr_40_20_96_95"] = "Wall-hung hand rinse basins",
        ["Pr_40_20_96"] = "Washbasins, sinks and troughs",
        ["Pr_40_20_96_45"] = "Kitchen sinks",
        ["Pr_65_54_24_02"] = "Air admittance valves",
        ["Pr_65_54_95_19"] = "Copper alloy stop valves",
        // Drainage
        ["Pr_65_52_01_01"] = "Access and inspection chambers",
        ["Pr_65_52_24_60"] = "Plastics one-piece gullies",
        ["Pr_65_52_25_06"] = "Below-ground grease separators and converters",
        ["Pr_65_52_25_32"] = "Free-standing grease separators and converters",
        ["Pr_70_55_76_62"] = "Private packaged pumping stations",
        ["Ss_50_70_05_95"] = "Below-ground drainage outfall systems",
        // Heating and hot water
        ["Pr_60_60_08"] = "Boilers",
        ["Pr_60_60_38_36"] = "Heat interface units",
        ["Pr_60_60_08_15"] = "Combination gas-fired condensing boilers",
        ["Pr_60_60_08_56"] = "Oil-fired condensing boilers",
        ["Pr_70_60_37"] = "Heat pumps",
        ["Pr_60_60_13"] = "Chillers",
        ["Pr_60_60_13_04"] = "Air-cooled chillers",
        ["Pr_60_60_13_38"] = "Hot-water-fired absorption chillers",
        ["Pr_60_60_13_96"] = "Water-cooled chillers",
        ["Pr_70_65_03_29"] = "Fan coil units",
        ["Pr_70_60_14_47"] = "Linear active climatic beams",
        ["Pr_70_60_14_60"] = "Passive climatic beams",
        ["Pr_70_60_37_04"] = "Air-to-water heat pumps",
        ["Pr_60_50_20"] = "Cylinders and buffer vessels",
        ["Pr_70_60_36_73"] = "Radiators",
        ["Pr_70_60_36_35"] = "Gas fires",
        ["Pr_70_60_36_48"] = "Low-temperature hot water heated towel rails",
        ["Pr_70_60_36_49"] = "Low-temperature hot water underfloor heating",
        ["Pr_80_51_51_33"] = "Gas meters",
        ["Pr_60_50_33_46"] = "Liquefied gas cylinders",
        ["Pr_60_50_67_48"] = "Liquefied petroleum gas (LPG) storage vessels",
        ["Pr_60_50_47_63"] = "Plastics oil tanks",
        // Electrical, lighting, communications
        ["Pr_60_70_22_22"] = "Distribution boards",
        ["Pr_65_72_97_29"] = "Electric vehicle charging points",
        ["Pr_65_72_97_31"] = "Fused connection units",
        ["Pr_65_72_97_46"] = "Light switches",
        ["Pr_65_72_97_78"] = "Shaver supply units",
        ["Pr_65_72_97_84"] = "Standard socket outlets",
        ["Pr_70_70_48"] = "Luminaires, lighting track and lighting accessories",
        ["Pr_70_70_48_77"] = "Self-contained emergency luminaires",
        ["Pr_70_70_48_85"] = "Surface luminaires",
        ["Pr_40_10_57_45"] = "Internally illuminated emergency exit signs",
        ["Pr_70_75_04_88"] = "Telecommunications outlet plates",
        ["Pr_70_75_36_40"] = "Induction loop amplifiers",
        ["Pr_75_30_30_42"] = "Intercom entrance panels",
        ["Pr_75_30_30_43"] = "Intercom remote handsets",
        ["Pr_75_75_04_28"] = "Emergency assistance call pull cord units",
        ["Pr_75_75_04_57"] = "Nurse call units",
        ["Pr_75_75_04_58"] = "Nurse call cardiac alarm switches",
        ["Pr_75_75_04_60"] = "Nurse call overdoor indicators",
        ["Pr_75_75_04_64"] = "Nurse call reset units",
        ["Pr_75_75_04_65"] = "Nurse call indicator panels",
        ["Pr_75_75_04_66"] = "Nurse call staff emergency switches",
        ["Pr_75_80_42_22"] = "Deliberately operated intruder alarm devices",
        ["Pr_75_50_20"] = "Controllers and control components",
        // Fire
        ["Pr_75_30_23_26"] = "Electromagnetic door holders",
        ["Pr_75_50_76_12"] = "Carbon monoxide detectors",
        ["Pr_75_80_30_22"] = "Duct smoke detectors",
        ["Pr_75_80_30_29"] = "Fire alarm panels",
        ["Pr_75_80_30_30"] = "Fire alarm sounders",
        ["Pr_75_80_30_37"] = "Heat alarms",
        ["Pr_75_80_30_50"] = "Manual call points",
        ["Pr_75_80_30_64"] = "Point heat detectors",
        ["Pr_75_80_30_65"] = "Point smoke detectors",
        ["Pr_75_80_30_80"] = "Smoke alarms",
        ["Pr_75_80_30_97"] = "Visual alarm signal devices",
        ["Pr_70_55_97_01"] = "Above-ground fire hydrants",
        ["Pr_65_54_30_42"] = "Inlet breechings",
        ["Pr_65_54_30_24"] = "Dry riser landing valves",
        ["Pr_70_55_97_84"] = "Sprinkler heads",
        ["Pr_65_54_30_85"] = "Sprinkler system alarm valves",
        // Lifts and planting
        ["Pr_65_80_47_95"] = "Vertical lifting platforms",
        ["Pr_45_30_90"] = "Trees",
        ["Pr_45_30_90_17"] = "Container-grown conifers",
        ["Pr_45_30_80_20"] = "Container-grown shrubs"
    };

    /// <summary>The entries the library's codes add to the project's classification table.</summary>
    public static IEnumerable<ClassificationEntry> Entries => Titles.Select(entry => new ClassificationEntry(entry.Key, entry.Value));

    /// <summary>The library types left uncoded, and their codes given: what is new in a project gets its code as the project starts.</summary>
    public static void Classify(BimDocument document)
    {
        foreach (var type in document.ElementTypes)
            if (string.IsNullOrWhiteSpace(type.ClassificationCode) && CodeFor(type, document) is { } code)
                type.ClassificationCode = code;
    }

    private static bool Is(string name, string pattern) => Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase);

    /// <summary>A material's name, or nothing: what a type's name and its material together say it is made of.</summary>
    private static string Named(BimDocument? document, Guid materialId) => document?.FindMaterial(materialId)?.Name ?? string.Empty;

    /// <summary>
    /// What an element is coded as in an IFC file: its type's code - or, a stair, ramp, railing or chimney with no type set, built and named
    /// as the library's own, the code the library gives that (2026-12-10: a chimney placed with none went out named for it but uncoded).
    /// </summary>
    public static string? CodeOf(BimDocument document, Element element)
    {
        if (document.ElementTypes.FirstOrDefault(type => type.Id == element.TypeId) is { } own) return own.ClassificationCode;
        ElementType? builtAs = element switch
        {
            Stair stair => Stairs.TypeOf(document, stair),
            Ramp ramp => Ramps.TypeOf(document, ramp),
            Railing railing => Railings.TypeOf(document, railing),
            Chimney chimney => Chimneys.TypeOf(document, chimney),
            _ => null
        };
        return builtAs is null ? null : builtAs.ClassificationCode is { Length: > 0 } code ? code : CodeFor(builtAs, document);
    }

    /// <summary>
    /// A type's code, by what it is: its class, its function or kind, and its name - none where the tables name nothing like it. Given the
    /// project, a fascia's or soffit's material says what it is where its name does not, and a wall named for nothing is coded by its layers.
    /// </summary>
    public static string? CodeFor(ElementType type, BimDocument? document = null)
    {
        var name = type.Name;
        return type switch
        {
            WallType wall => Wall(wall, name) ?? WallByLayers(wall, document),
            CurtainWallType => Is(name, "Stick") ? "Ss_25_10_20_85" : Is(name, "Storefront") ? "Ss_25_10_35_35" : "Ss_25_10_20",
            FloorType => Is(name, "Joist|Timber") ? "Ss_30_12_33_90" : "Ss_30_12_85_70",
            RoofType => Roof(name),
            CeilingType => Is(name, "Tile") ? "Ss_30_25_22_51" : Is(name, "Soffit") ? "Ss_30_25_10_26" : "Ss_30_25_10",
            DoorType => Is(name, @"Fire|FD\d") ? "Pr_30_59_24_28" : Is(name, "Garage Door - Sectional") ? "Pr_30_59_24_75"
                : Is(name, "Bi-fold") ? "Pr_30_59_24_81" : Is(name, "Lift Landing") ? "Pr_30_59_46_46" : "Pr_30_59_24",
            WindowType => "Pr_30_59_98",
            RoofWindowType => Is(name, "Rooflight") ? "Pr_30_59_72_42" : "Pr_30_59_98",
            StairType => Is(name, "Concrete") ? "Ss_35_10_85_15" : Is(name, "Steel") ? "Ss_35_10_85_35" : "Ss_35_10_40_42",
            RampType => Is(name, "Concrete") ? "Ss_35_10_85_15" : "Ss_35_10_25_83",
            RailingType => Is(name, "Fence") ? "Ss_25_14_63" : "Ss_25_60_05_05",
            ColumnType column => column.StructuralMaterial switch
            {
                BeamMaterial.Steel => "Ss_20_30_75_35",
                BeamMaterial.Concrete => "Ss_20_30_75_70",
                _ => "Ss_20_30_75_85"
            },
            BeamType beam => beam.Material switch
            {
                BeamMaterial.Steel => "Ss_20_20_75_35",
                BeamMaterial.Concrete => "Ss_20_20_75_70",
                _ => "Ss_20_20_75_85"
            },
            FootingType footing => footing.Kind == FootingKind.Pad ? "Ss_20_05_15_70" : "Ss_20_05_15_91",
            ChimneyType => Is(name, "Masonry|Pumice|Brick") ? "Ss_37_17_13_50" : "Ss_37_17_13",
            GutterType => Is(name, "Aluminium") ? "Pr_65_50_35_06" : Is(name, "Copper") ? "Pr_65_50_35_15" : Is(name, "Galvanised") ? "Pr_65_50_35_31"
                : Is(name, "Zinc") ? "Pr_65_50_35_98" : "Pr_65_50_35_92",
            FasciaType fascia => Fascia($"{name} {Named(document, fascia.MaterialId)}"),
            SoffitType soffit => Soffit($"{name} {Named(document, soffit.MaterialId)}"),
            WallSweepType sweep => SweepCode(sweep.Kind, sweep.Profile, $"{name} {Named(document, sweep.MaterialId)}"),
            EaveType => "Ss_30_40_95_74",
            MullionType => Is(name, "Timber") ? "Pr_20_76_88_89" : "Pr_20_76_51_51",
            WallSweepType or SweepProfileType => Is(name, "Skirting") ? "Pr_35_90_43_58" : Is(name, "Dado") ? "Pr_35_90_43_51" : Is(name, "Cornice") ? "Pr_35_90_43_62" : null,
            PipeType pipe => pipe.Material switch
            {
                PipeMaterial.Copper or PipeMaterial.CopperTypeL => "Pr_65_52_63_17",
                PipeMaterial.PeX or PipeMaterial.PexCts => "Pr_65_52_63_23",
                PipeMaterial.StainlessSteel => "Pr_65_52_63_78",
                PipeMaterial.GalvanisedSteel or PipeMaterial.SteelSchedule40 => "Pr_65_52_63_82",
                PipeMaterial.PvcU when Is(name, "Drain|1401") => "Pr_65_52_07_88",
                _ => "Pr_65_52_03_87"
            },
            CableTrayType tray => tray.Kind switch
            {
                CarrierKind.Ladder => "Pr_65_70_11_14",
                CarrierKind.Basket => "Pr_65_70_11_12",
                CarrierKind.Trunking => "Pr_65_70_11_18",
                _ => tray.Material == CarrierMaterial.Pvc ? "Pr_65_70_11_41" : "Pr_65_70_11_17"
            },
            ConduitType => "Pr_65_70_11_71",
            BuswayType => "Pr_60_70_48_66",
            DuctType => Is(name, "Flexible") ? "Pr_65_65_25_32" : Is(name, "Round.*PVC") ? "Pr_65_65_25_13" : Is(name, "PVC") ? "Pr_65_65_25_71"
                : Is(name, "Round") ? "Pr_65_65_25_14" : "Pr_65_65_25_72",
            ComponentType component => Component(component, name),
            _ => null
        };
    }

    /// <summary>
    /// The code for a fitting on a run whose type is coded so (round 187): copper, stainless and steel pipelines' fittings have codes of their own; the rest of
    /// the pipes' and ducts' codes are for "pipes and fittings", "ductwork and fittings" already - a flexible duct's fittings circular sheet metal's.
    /// </summary>
    public static string? FittingCode(string? run) => run?.Trim() switch
    {
        null or "" => null,
        "Pr_65_52_63_17" => "Pr_65_52_63_18",
        "Pr_65_52_63_78" => "Pr_65_52_63_79",
        "Pr_65_52_63_82" => "Pr_65_52_63_83",
        "Pr_65_65_25_32" => "Pr_65_65_25_14",
        var code => code
    };

    /// <summary>The code for a cable tray's, a conduit's or a busway's fitting (round 245): a conduit's bends and boxes, a busway's units their own; the rest their runs'.</summary>
    public static string? FittingCode(BimDocument document, CarrierFitting fitting)
    {
        var run = document.ElementTypes.FirstOrDefault(type => type.Id == fitting.Owner.TypeId)?.ClassificationCode?.Trim();
        return run switch
        {
            null or "" => null,
            "Pr_65_70_11_71" => fitting.Kind == CarrierFittingKind.Box ? "Pr_80_77_28_08" : "Pr_65_70_11_20",
            "Pr_60_70_48_66" => fitting.Kind switch { CarrierFittingKind.TapOff => "Pr_60_70_48_09", CarrierFittingKind.EndFeed => "Pr_60_70_48_07", _ => run },
            _ => run
        };
    }

    private static string? Wall(WallType wall, string name)
    {
        if (wall.Function == WallFunction.Retaining) return "Ss_20_60";
        if (Is(name, "Log Wall")) return "Ss_25_11_90";
        if (Is(name, "Timber Frame|Wood Frame")) return "Ss_25_10_32_90";
        if (Is(name, "Concrete")) return "Ss_25_11_16_70";
        if (Is(name, "Stud|Gypsum|Partition")) return "Ss_25_10_30_35";
        if (Is(name, "Party|Separating|Cavity|Brick|Stone|Exterior|Half-Timbered")) return "Ss_25_13_50";
        if (Is(name, "Block")) return wall.Function == WallFunction.Interior ? "Ss_25_13_50_56" : "Ss_25_13_50";
        return null;
    }

    /// <summary>A wall whose name says nothing - "Generic - 200mm" - by what it is built of: all of concrete, a concrete wall (2026-12-09 audit).</summary>
    private static string? WallByLayers(WallType wall, BimDocument? document)
    {
        var layers = wall.Structure.Layers.Select(layer => Named(document, layer.MaterialId)).ToList();
        return layers.Count > 0 && layers.All(material => Is(material, "Concrete")) ? "Ss_25_11_16_70" : null;
    }

    /// <summary>
    /// A fascia by what its name and material say it is: aluminium, stainless or carbon steel, PVC-U, or a timber board - else an external trim,
    /// as fascias are, whatever it is made of.
    /// </summary>
    private static string Fascia(string said) =>
        Is(said, "Aluminium") ? "Pr_35_90_28_02" : Is(said, "Stainless") ? "Pr_35_90_28_83" : Is(said, "Steel") ? "Pr_35_90_28_11"
        : Is(said, @"uPVC|PVC-U|\bPVC\b") ? "Pr_65_50_35_91" : Is(said, "Timber|Wood|Softwood") ? "Pr_35_90_28_97" : "Pr_35_90_28";

    /// <summary>
    /// A soffit by what its name and material say it is: PVC-U or aluminium, as fascias, soffits and gutters are; a timber board - else an
    /// external trim, a fibre cement board as much as any.
    /// </summary>
    private static string Soffit(string said) =>
        Is(said, @"uPVC|PVC-U|\bPVC\b") ? "Pr_65_50_35_91" : Is(said, "Aluminium") ? "Pr_65_50_35_02" : Is(said, "Timber|Wood|Softwood") ? "Pr_35_90_28_97" : "Pr_35_90_28";

    /// <summary>
    /// A sweep by its profile and what it is made of (2026-12-09 audit: none was coded): a skirting of MDF, wood, aluminium, stainless or other
    /// metal, plastics or rubber, else an interior trim; a cornice of plasterboard, plaster or stone, else an interior trim; a moulding or a rail
    /// of MDF or wood - one of anything else, a brick band as likely as a dado, left uncoded. A reveal is cut, not put up: none.
    /// </summary>
    public static string? SweepCode(SweepKind kind, SweepProfile profile, string said) => kind == SweepKind.Reveal ? null : profile switch
    {
        SweepProfile.Skirting => Is(said, @"\bMDF\b|fibreboard") ? "Pr_35_90_43_58" : Is(said, "Aluminium") ? "Pr_35_90_43_02" : Is(said, "Stainless") ? "Pr_35_90_43_85"
            : Is(said, "Steel|Metal") ? "Pr_35_90_43_59" : Is(said, @"\bPVC|Plastic|Vinyl") ? "Pr_35_90_43_63" : Is(said, "Rubber") ? "Pr_35_90_43_74"
            : Is(said, "Timber|Wood|Oak|Pine|Softwood|Hardwood") ? "Pr_35_90_43_98" : "Pr_35_90_43",
        SweepProfile.Cornice => Is(said, "Plasterboard") ? "Pr_35_90_43_67" : Is(said, "Plaster") ? "Pr_35_90_43_62" : Is(said, "Stone") ? "Pr_25_93_51_56" : "Pr_35_90_43",
        _ => Is(said, @"\bMDF\b|fibreboard") ? "Pr_35_90_43_54" : Is(said, "Timber|Wood|Oak|Pine|Softwood|Hardwood") ? "Pr_35_90_43_94" : null
    };

    /// <summary>A sweep a wall's type carries, which has no type of its own: by its profile and its material, as a placed one is by its type's.</summary>
    public static string? SweepCode(WallSweep sweep, BimDocument? document = null) => SweepCode(sweep.Kind, sweep.Profile, Named(document, sweep.MaterialId));

    /// <summary>
    /// A downpipe's code, by what its gutter is made of (2026-12-09 audit: they had none): the rainwater pipes and fittings of that material,
    /// PVC-U where nothing says otherwise, as a gutter is.
    /// </summary>
    public static string DownpipeCode(GutterType gutter, BimDocument? document = null)
    {
        var said = $"{gutter.Name} {Named(document, gutter.MaterialId)}";
        return Is(said, "Aluminium") ? "Pr_65_52_03_04" : Is(said, "Cast Iron|Iron") ? "Pr_65_52_03_11" : Is(said, "Copper") ? "Pr_65_52_03_19"
            : Is(said, "Galvani[sz]ed") ? "Pr_65_52_03_31" : Is(said, "Stainless") ? "Pr_65_52_03_80" : Is(said, "Zinc") ? "Pr_65_52_03_99" : "Pr_65_52_03_88";
    }

    /// <summary>A code's title as the library has it, or none.</summary>
    public static string? TitleOf(string code) => Titles.TryGetValue(code.Trim(), out var title) ? title : null;

    private static string Roof(string name) =>
        Is(name, "Thatch") ? "Ss_30_40_92_85"
        : Is(name, "Slate") ? "Ss_30_40_95_55"
        : Is(name, "Plain Clay") ? "Ss_30_40_95_65"
        : Is(name, "Interlocking") ? "Ss_30_40_95_40"
        : Is(name, "Shingles") ? "Ss_30_40_95_10"
        : Is(name, "Flat") ? "Ss_30_40_30"
        : Is(name, "Glazing") ? "Ss_30_40_32"
        : "Ss_30_40_95";

    private static string? Component(ComponentType type, string name) => type.Form switch
    {
        ComponentForm.BackgroundVentilator => "Pr_30_59_94_90",
        ComponentForm.ExtractTerminal => "Pr_70_65_04_24",
        ComponentForm.SupplyTerminal => "Pr_70_65_04_02",
        ComponentForm.OutsideTerminal => "Pr_70_65_04",
        ComponentForm.SmokeOutlet => "Pr_70_65_04_56",
        ComponentForm.Counter => "Pr_40_30_87_31",
        ComponentForm.OvenHousing or ComponentForm.TallUnit or ComponentForm.TelevisionUnit => "Pr_40_30_87",
        ComponentForm.WallUnit => "Pr_40_30_87_95",
        ComponentForm.DrainAccess => "Pr_65_52_01_01",
        ComponentForm.GreaseSeparator => type.Kind == BuiltInCategory.Drainage ? "Pr_65_52_25_06" : "Pr_65_52_25_32",
        ComponentForm.Gully => "Pr_65_52_24_60",
        ComponentForm.PumpingStation => "Pr_70_55_76_62",
        ComponentForm.Soakaway => "Ss_50_70_85_34",
        ComponentForm.AssistanceAlarm => "Pr_75_75_04_28",
        ComponentForm.CommsAccessPoint or ComponentForm.NetworkTerminationPoint => "Pr_70_75_04_88",
        ComponentForm.ConsumerUnit => "Pr_60_70_22_22",
        ComponentForm.EvChargePoint => "Pr_65_72_97_29",
        ComponentForm.HandDryer => "Pr_40_70_62_37",
        ComponentForm.HearingLoop => "Pr_70_75_36_40",
        ComponentForm.DoorEntryHandset => "Pr_75_30_30_43",
        ComponentForm.DoorEntryPanel => "Pr_75_30_30_42",
        ComponentForm.FusedSpur => "Pr_65_72_97_31",
        ComponentForm.ShaverSocket => "Pr_65_72_97_78",
        ComponentForm.Socket => "Pr_65_72_97_84",
        ComponentForm.CarbonMonoxideAlarm => "Pr_75_50_76_12",
        ComponentForm.DoorRelease => "Pr_75_30_23_26",
        ComponentForm.DuctSmokeDetector => "Pr_75_80_30_22",
        ComponentForm.FireAlarmCallPoint => "Pr_75_80_30_50",
        ComponentForm.FireAlarmPanel => "Pr_75_80_30_29",
        ComponentForm.FireAlarmSounder => "Pr_75_80_30_30",
        ComponentForm.HeatAlarm => "Pr_75_80_30_37",
        ComponentForm.HeatDetector => "Pr_75_80_30_64",
        ComponentForm.SmokeAlarm => "Pr_75_80_30_80",
        ComponentForm.SmokeDetector => "Pr_75_80_30_65",
        ComponentForm.VisualAlarm => "Pr_75_80_30_97",
        ComponentForm.Armchair => "Pr_40_50_12_26",
        ComponentForm.AudienceSeat => "Pr_40_50_12_05",
        ComponentForm.Chair => "Pr_40_50_12",
        ComponentForm.Sofa or ComponentForm.CornerSofa => "Pr_40_50_12_81",
        ComponentForm.Bed => "Pr_40_50_06",
        ComponentForm.BunkBed => "Pr_40_50_06_10",
        ComponentForm.Cot => "Pr_40_50_06_16",
        ComponentForm.ClothesRail => "Pr_40_30_78_16",
        ComponentForm.Shelving => "Pr_40_30_78",
        ComponentForm.CoffeeTable => "Pr_40_50_21_14",
        ComponentForm.Desk or ComponentForm.Table or ComponentForm.RoundTable => "Pr_40_50_21",
        ComponentForm.Drawers => "Pr_40_30_87_25",
        ComponentForm.Locker => "Pr_40_30_87_48",
        ComponentForm.Wardrobe => "Pr_40_30_87_96",
        ComponentForm.ServiceCounter => "Pr_40_30_30_79",
        ComponentForm.Checkout => "Pr_40_30_65_65",
        ComponentForm.Thermostat => "Pr_75_50_20",
        ComponentForm.FoulOutfall or ComponentForm.SurfaceWaterOutfall => "Ss_50_70_05_95",
        ComponentForm.DumbbellRack => "Pr_40_30_78_35",
        ComponentForm.ExerciseBike => "Pr_40_70_84_27",
        ComponentForm.Treadmill => "Pr_40_70_84_91",
        ComponentForm.RowingMachine or ComponentForm.WeightBench => "Pr_40_70_84",
        ComponentForm.Lift => "Ss_80_50_60",
        ComponentForm.LiftingPlatform => "Pr_65_80_47_95",
        ComponentForm.Switch => "Pr_65_72_97_46",
        ComponentForm.CeilingLight => "Pr_70_70_48",
        ComponentForm.WallLight => "Pr_70_70_48_85",
        ComponentForm.EmergencyLight => "Pr_70_70_48_77",
        ComponentForm.ExitSign => "Pr_40_10_57_45",
        ComponentForm.Boiler => Is(name, @"\bOil\b") ? "Pr_60_60_08_56" : Is(name, "Combi") ? "Pr_60_60_08_15" : "Pr_60_60_08",
        ComponentForm.ExtractCanopy => "Pr_60_65_94_45",
        ComponentForm.ExtractFan or ComponentForm.ExtractUnit => "Pr_65_67_29",
        ComponentForm.GasFire => "Pr_70_60_36_35",
        ComponentForm.GasMeter => "Pr_80_51_51_33",
        ComponentForm.HeatPump => Is(name, @"\bAir\b") ? "Pr_70_60_37_04" : "Pr_70_60_37",
        ComponentForm.HeatRecoveryUnit => "Pr_60_60_36",
        ComponentForm.Chiller => type.ChillerKind switch
        {
            ChillerKind.AirCooled => "Pr_60_60_13_04",
            ChillerKind.WaterCooled => "Pr_60_60_13_96",
            ChillerKind.Absorption => "Pr_60_60_13_38",
            _ => "Pr_60_60_13"
        },
        ComponentForm.FanCoilUnit => "Pr_70_65_03_29",
        // An air handling unit taking air back from the rooms, or one that only supplies; a VAV box, fan-assisted or heated or both; a return grille.
        ComponentForm.AirHandlingUnit => type.HeatRecovery > 0 || type.OutdoorAirShare < 1 ? "Pr_60_65_03_87" : "Pr_60_65_03_86",
        ComponentForm.VavBox => (type.SpecificFanPower > 0, type.HeatOutput > 0) switch
        {
            (true, true) => "Pr_70_65_04_91",
            (false, true) => "Pr_70_65_04_92",
            (true, false) => "Pr_70_65_04_93",
            _ => "Pr_70_65_04_94"
        },
        ComponentForm.ReturnTerminal => "Pr_70_65_04_03",
        ComponentForm.ChilledBeam => type.Airflow > 0 ? "Pr_70_60_14_47" : "Pr_70_60_14_60",
        ComponentForm.HotWaterCylinder => "Pr_60_50_20",
        ComponentForm.HeatInterfaceUnit => "Pr_60_60_38_36",
        ComponentForm.LpgCylinders => "Pr_60_50_33_46",
        ComponentForm.LpgTank => "Pr_60_50_67_48",
        ComponentForm.OilTank => "Pr_60_50_47_63",
        ComponentForm.Radiator => "Pr_70_60_36_73",
        ComponentForm.TowelRail => "Pr_70_60_36_48",
        ComponentForm.UnderfloorHeating => "Pr_70_60_36_49",
        ComponentForm.Tree => "Pr_45_30_90",
        ComponentForm.Conifer => "Pr_45_30_90_17",
        ComponentForm.Shrub => "Pr_45_30_80_20",
        ComponentForm.Gate => "Pr_30_59_34",
        ComponentForm.AirAdmittanceValve => "Pr_65_54_24_02",
        ComponentForm.Basin => Is(name, "Clinical") ? "Pr_40_20_96_35" : Is(name, "Hand Rinse|Finger Rinse") ? "Pr_40_20_96_95" : "Pr_40_20_96",
        ComponentForm.Bath => "Pr_40_20_06_08",
        ComponentForm.Shower => "Pr_40_20_06_84",
        ComponentForm.Sink => "Pr_40_20_96_45",
        ComponentForm.StopValve => "Pr_65_54_95_19",
        ComponentForm.Toilet => "Pr_40_20_93_97",
        ComponentForm.WallHungToilet => "Pr_40_20_93_94",
        ComponentForm.Urinal => "Pr_40_20_93_82",
        ComponentForm.ColdRoom => "Ss_60_60_15_10",
        ComponentForm.CombiOven => "Pr_40_70_17_43",
        ComponentForm.Cooker => "Pr_40_70_24_25",
        ComponentForm.CookerHood => "Pr_60_65_94_46",
        ComponentForm.Dishwasher => "Pr_40_70_21_24",
        ComponentForm.Fridge => "Pr_40_70_26_72",
        ComponentForm.Fryer => "Pr_40_70_17_22",
        ComponentForm.PrepTable => "Pr_40_50_21_32",
        ComponentForm.Safe => "Pr_40_30_75_38",
        ComponentForm.TumbleDryer => "Pr_40_70_47_91",
        ComponentForm.WashingMachine => "Pr_40_70_25_47",
        ComponentForm.FireHydrant => "Pr_70_55_97_01",
        ComponentForm.FireMainInlet => "Pr_65_54_30_42",
        ComponentForm.FireMainOutlet => "Pr_65_54_30_24",
        ComponentForm.Sprinkler => "Pr_70_55_97_84",
        ComponentForm.SprinklerValve => "Pr_65_54_30_85",
        ComponentForm.Booth => "Pr_40_50_31_71",
        ComponentForm.CashMachine => "Pr_40_70_22_05",
        ComponentForm.Copier => "Pr_70_75_15_14",
        ComponentForm.ServerRack => "Pr_80_77_27_42",
        ComponentForm.Box => Is(name, "Nappy|Baby Chang") ? "Pr_40_20_76_06" : Is(name, "Examination Couch") ? "Pr_40_50_51_28"
            : Is(name, "Couch") ? "Pr_40_50_51" : Is(name, "Interactive Whiteboard") ? "Pr_40_30_25_42"
            : Is(name, "Terminal Unit") ? "Pr_70_55_51_52" : Is(name, "Area Valve Service Unit") ? "Pr_65_54_33_55" : Is(name, "Area Alarm") ? "Pr_75_50_51_52"
            : Is(name, "Slop Hopper") ? "Pr_40_20_93_37" : Is(name, "Macerator") ? "Pr_40_20_93_36" : Is(name, "Janitorial") ? "Pr_40_20_96_44"
            : Is(name, "Nurse Call - Bedhead Unit") ? "Pr_75_75_04_57" : Is(name, "Cardiac") ? "Pr_75_75_04_58" : Is(name, "Overdoor") ? "Pr_75_75_04_60"
            : Is(name, "Indicator Panel") ? "Pr_75_75_04_65" : Is(name, "Staff Emergency") ? "Pr_75_75_04_66" : Is(name, "Nurse Call - Reset") ? "Pr_75_75_04_64"
            : Is(name, "Nurse Call") ? "Pr_75_75_04_57" : Is(name, "Attack Alarm") ? "Pr_75_80_42_22" : null,
        _ => null
    };
}
