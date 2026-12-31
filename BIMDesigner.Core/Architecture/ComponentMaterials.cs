namespace BIMDesigner.Core.Architecture;

/// <summary>What a fitting, piece of furniture or equipment is made of: the material's name, and the IFC4 category it falls in - "steel", "wood", "plastic".</summary>
public sealed record MadeOf(string Name, string Category);

/// <summary>
/// What fittings, furniture and equipment are made of (round 184). A component type says it in Made Of, as its specification would - "Vitreous china",
/// "Stainless steel" - which is the material the IFC gives it, unless one of the project's materials is set as its Material, which colours it in 3D and is
/// then what it is made of. The library's types say what such things are commonly made of, for the specifier to change to what is specified; what is not a
/// product - a person, a car, a parking bay, a turning circle, a wheelchair space, a tree - is made of nothing.
/// </summary>
public static class ComponentMaterials
{
    private static readonly MadeOf Timber = new("Timber", "wood"), Upholstered = new("Upholstery on a timber frame", "wood"), Board = new("Melamine-faced chipboard", "wood"),
        China = new("Vitreous china", "ceramic"), Acrylic = new("Acrylic", "plastic"), Stainless = new("Stainless steel", "steel"), Enamelled = new("Enamelled steel", "steel"),
        Steel = new("Steel", "steel"), Coated = new("Powder-coated steel", "steel"), Chromed = new("Chromed steel", "steel"), Aluminium = new("Aluminium", "aluminium"),
        Thermoplastic = new("Thermoplastic", "plastic"), Polycarbonate = new("Polycarbonate", "plastic"), Polypropylene = new("Polypropylene", "plastic"),
        Polyethylene = new("Polyethylene", "plastic"), PvcU = new("PVC-U", "plastic"), PeRt = new("PE-RT pipe", "plastic"), Brass = new("Brass", "copper"),
        Gunmetal = new("Gunmetal", "copper"), Copper = new("Copper", "copper"), DuctileIron = new("Ductile iron", "iron"), Concrete = new("Precast concrete", "concrete");

    /// <summary>What a component of such a form is commonly made of; a drain's access by its kind - a manhole of precast concrete rings, the rest polypropylene. Null for what is not a product.</summary>
    public static MadeOf? Typical(ComponentForm form, DrainAccessKind access = DrainAccessKind.InspectionChamber) => form switch
    {
        ComponentForm.Table or ComponentForm.Desk or ComponentForm.Chair or ComponentForm.Bed or ComponentForm.Shelving or ComponentForm.CoffeeTable
            or ComponentForm.TelevisionUnit or ComponentForm.Drawers or ComponentForm.RoundTable or ComponentForm.BunkBed or ComponentForm.Cot or ComponentForm.Gate => Timber,
        ComponentForm.Sofa or ComponentForm.Armchair or ComponentForm.CornerSofa or ComponentForm.Booth => Upholstered,
        ComponentForm.Counter or ComponentForm.Wardrobe or ComponentForm.WallUnit or ComponentForm.TallUnit or ComponentForm.OvenHousing or ComponentForm.ServiceCounter
            or ComponentForm.Checkout => Board,
        ComponentForm.Basin or ComponentForm.Toilet or ComponentForm.WallHungToilet or ComponentForm.Urinal => China,
        ComponentForm.Bath or ComponentForm.Shower => Acrylic,
        ComponentForm.Sink or ComponentForm.CookerHood or ComponentForm.ExtractCanopy or ComponentForm.HandDryer or ComponentForm.Fryer or ComponentForm.CombiOven
            or ComponentForm.PrepTable or ComponentForm.ColdRoom or ComponentForm.HotWaterCylinder => Stainless,
        ComponentForm.Fridge or ComponentForm.Cooker or ComponentForm.Dishwasher or ComponentForm.WashingMachine or ComponentForm.TumbleDryer => Enamelled,
        ComponentForm.Radiator or ComponentForm.Boiler or ComponentForm.GasFire or ComponentForm.GasMeter or ComponentForm.LpgTank or ComponentForm.LpgCylinders
            or ComponentForm.ConsumerUnit or ComponentForm.FireAlarmPanel or ComponentForm.HeatRecoveryUnit or ComponentForm.ExtractUnit or ComponentForm.SmokeOutlet
            or ComponentForm.Lift or ComponentForm.LiftingPlatform or ComponentForm.CashMachine or ComponentForm.Treadmill or ComponentForm.ExerciseBike
            or ComponentForm.RowingMachine or ComponentForm.WeightBench or ComponentForm.AudienceSeat or ComponentForm.DumbbellRack or ComponentForm.Safe
            or ComponentForm.ServerRack or ComponentForm.QueueBarrier or ComponentForm.FanCoilUnit or ComponentForm.VavBox or ComponentForm.HeatInterfaceUnit => Steel,
        ComponentForm.Copier => Thermoplastic,
        ComponentForm.HeatPump or ComponentForm.SupplyTerminal or ComponentForm.ExtractTerminal or ComponentForm.Locker or ComponentForm.Chiller
            or ComponentForm.ChilledBeam or ComponentForm.AirHandlingUnit or ComponentForm.ReturnTerminal => Coated,
        ComponentForm.TowelRail or ComponentForm.ClothesRail => Chromed,
        ComponentForm.WallLight or ComponentForm.CeilingLight or ComponentForm.OutsideTerminal => Aluminium,
        ComponentForm.EmergencyLight or ComponentForm.ExitSign => Polycarbonate,
        ComponentForm.Socket or ComponentForm.Switch or ComponentForm.ShaverSocket or ComponentForm.FusedSpur or ComponentForm.Thermostat or ComponentForm.SmokeAlarm
            or ComponentForm.HeatAlarm or ComponentForm.CarbonMonoxideAlarm or ComponentForm.DuctSmokeDetector or ComponentForm.SmokeDetector or ComponentForm.HeatDetector
            or ComponentForm.FireAlarmCallPoint or ComponentForm.FireAlarmSounder or ComponentForm.VisualAlarm or ComponentForm.AssistanceAlarm or ComponentForm.DoorRelease
            or ComponentForm.DoorEntryPanel or ComponentForm.DoorEntryHandset or ComponentForm.NetworkTerminationPoint or ComponentForm.CommsAccessPoint
            or ComponentForm.ExtractFan or ComponentForm.BackgroundVentilator or ComponentForm.EvChargePoint => Thermoplastic,
        ComponentForm.DrainAccess => access == DrainAccessKind.Manhole ? Concrete : Polypropylene,
        ComponentForm.AirAdmittanceValve or ComponentForm.Gully or ComponentForm.Soakaway => Polypropylene,
        ComponentForm.OilTank or ComponentForm.PumpingStation or ComponentForm.GreaseSeparator => Polyethylene,
        ComponentForm.FoulOutfall or ComponentForm.SurfaceWaterOutfall => PvcU,
        ComponentForm.UnderfloorHeating => PeRt,
        ComponentForm.StopValve or ComponentForm.Sprinkler => Brass,
        ComponentForm.SprinklerValve or ComponentForm.FireMainInlet or ComponentForm.FireMainOutlet => Gunmetal,
        ComponentForm.FireHydrant => DuctileIron,
        ComponentForm.HearingLoop => Copper,
        _ => null
    };

    /// <summary>Whether a form is a product, made of something: everything but people, cars, the spaces and zones drawn for checking, planting and the future connection only marked.</summary>
    public static bool IsProduct(ComponentForm form) => form is not (ComponentForm.Car or ComponentForm.Person or ComponentForm.WheelchairUser or ComponentForm.TurningCircle
        or ComponentForm.ParkingBay or ComponentForm.AccessibleParkingBay or ComponentForm.WheelchairSpace or ComponentForm.WheelchairStorage or ComponentForm.Tree
        or ComponentForm.Conifer or ComponentForm.Shrub or ComponentForm.Stump or ComponentForm.EvFutureConnection);

    /// <summary>
    /// The component types saying nothing of what they are made of given what such things commonly are, as a new project's are: a project saved
    /// before its library said it (2026-12-09 audit: an older project's sofas, shelves and basins went to IFC made of nothing).
    /// </summary>
    public static void Fill(Documents.BimDocument document)
    {
        foreach (var type in document.TypesOf<ComponentType>())
            if (type.MaterialId == Guid.Empty && string.IsNullOrWhiteSpace(type.MadeOf) && Typical(type.Form, type.Access) is { } typical)
                type.MadeOf = typical.Name;
    }

    /// <summary>The IFC4 category of a material named as a specification names it - steel, aluminium, wood, glass, concrete, plastic, stone, gypsum - or a few more; null where the name says none.</summary>
    public static string? CategoryOf(string name)
    {
        var said = name.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(word => said.Contains(word, StringComparison.Ordinal));
        if (Has("aluminium", "aluminum")) return "aluminium";
        if (Has("steel", "chrome")) return "steel";
        if (Has("iron")) return "iron";
        if (Has("brass", "bronze", "copper", "gunmetal")) return "copper";
        if (Has("glass", "glazed")) return "glass";
        if (Has("concrete", "cement")) return "concrete";
        if (Has("china", "ceramic", "porcelain", "fireclay")) return "ceramic";
        if (Has("stone", "granite", "marble", "slate", "quartz")) return "stone";
        if (Has("gypsum", "plaster")) return "gypsum";
        if (Has("acrylic", "plastic", "pvc", "poly", "abs", "nylon", "resin", "pe-rt", "thermoplastic", "grp")) return "plastic";
        if (Has("timber", "wood", "oak", "ash", "beech", "pine", "chipboard", "mdf", "plywood", "veneer", "bamboo")) return "wood";
        if (Has("fabric", "upholster", "leather", "textile", "wool")) return "textile";
        return null;
    }
}
