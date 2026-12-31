using BIMDesigner.Core;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Rendering;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Infrastructure.Serialization;

/// <summary>
/// The pieces of a project file a family file is made of too (round 242): a component family, its identity and its
/// material, each written and read the one way wherever it is kept.
/// </summary>
public static partial class ProjectFile
{
    /// <summary>How a family file is written and read leniently: as a project file is.</summary>
    internal static System.Text.Json.JsonSerializerOptions FileOptions => Options;

    /// <summary>How a family file is read first, refusing what is not known.</summary>
    internal static System.Text.Json.JsonSerializerOptions StrictOptions => Strict;

    /// <summary>A material as a project or family file keeps it.</summary>
    internal static MaterialDto WriteMaterial(Material material) => new()
    {
        Id = material.Id,
        Name = material.Name,
        Density = material.Density,
        ThermalConductivity = material.ThermalConductivity,
        SurfaceColour = material.SurfaceColour.ToString(),
        CutColour = material.CutColour.ToString(),
        Manufacturer = material.Manufacturer,
        ClassificationCode = material.ClassificationCode,
        CostPerCubicMetre = material.CostPerCubicMetre,
        Keynote = NullIfEmpty(material.Keynote),
        Pattern = material.Pattern.ToString(),
        UnitLength = material.UnitLength,
        UnitHeight = material.UnitHeight,
        JointWidth = material.JointWidth,
        UnitStrength = material.UnitStrength,
        Mortar = material.Mortar == MortarClass.M4 ? null : material.Mortar.ToString(),
        WaterAbsorption = material.WaterAbsorption,
        Group = material.Group.ToString(),
        Category = material.Category.ToString(),
        ReactionToFire = material.ReactionToFire.Length == 0 ? null : material.ReactionToFire,
        RoofCovering = material.RoofCovering.Length == 0 ? null : material.RoofCovering,
        Thermoplastic = material.Thermoplastic.Length == 0 ? null : material.Thermoplastic,
        SoundAbsorption = material.SoundAbsorption.Length == 0 ? null : material.SoundAbsorption,
        JointColour = material.JointColour.ToString(),
        Reflectance = material.Reflectance
    };

    /// <summary>A type's identity - its maker, model, link, cost, classification and warranty - as a project or family file keeps it.</summary>
    internal static TypeIdentityDto WriteIdentity(ElementType type) => new()
    {
        Id = type.Id, TypeMark = NullIfEmpty(type.TypeMark), AssemblyCode = NullIfEmpty(type.AssemblyCode), Keynote = NullIfEmpty(type.Keynote),
        Manufacturer = NullIfEmpty(type.Manufacturer), Url = NullIfEmpty(type.Url), Description = NullIfEmpty(type.Description), Cost = type.Cost,
        ClassificationCode = NullIfEmpty(type.ClassificationCode), ModelNumber = NullIfEmpty(type.ModelNumber),
        PartsWarranty = type.PartsWarranty > 0 ? type.PartsWarranty : null, LabourWarranty = type.LabourWarranty > 0 ? type.LabourWarranty : null,
        WarrantyGuarantor = NullIfEmpty(type.WarrantyGuarantor), ExpectedLife = type.ExpectedLife > 0 ? type.ExpectedLife : null
    };

    /// <summary>A component family as a project or family file keeps it.</summary>
    internal static ComponentTypeDto WriteComponentType(ComponentType type) => new()
    {
        Id = type.Id,
        Name = type.Name,
        MadeOf = type.MadeOf.Length == 0 ? null : type.MadeOf,
        Category = type.Kind.ToString(),
        Form = type.Form.ToString(),
        Placement = type.Placement.ToString(),
        AgainstWall = type.AgainstWall,
        Enclosure = type.Form == ComponentForm.Shower ? type.Enclosure.ToString() : null,
        ExtractRate = type.ExtractRate > 0 ? type.ExtractRate : null,
        Efficacy = type.Efficacy > 0 ? type.Efficacy : null,
        WaterDemand = type.WaterDemand == TreeWaterDemand.Unknown ? null : type.WaterDemand.ToString(),
        StemDiameter = type.StemDiameter > 0 ? type.StemDiameter : null,
        BotanicalName = string.IsNullOrWhiteSpace(type.BotanicalName) ? null : type.BotanicalName,
        NurserySize = string.IsNullOrWhiteSpace(type.NurserySize) ? null : type.NurserySize,
        HotWater = type.Form == ComponentForm.Boiler && type.HotWater != BoilerHotWater.Combi ? type.HotWater.ToString() : null,
        FlowRate = Kept(type.FlowRate), FlushVolume = Kept(type.FlushVolume),
        PartFlushVolume = Kept(type.PartFlushVolume), Capacity = Kept(type.Capacity),
        WaterPerUse = Kept(type.WaterPerUse),
        Access = type.Form == ComponentForm.DrainAccess ? type.Access.ToString() : null,
        HeatOutput = HeatsOrHeated(type.Form) ? type.HeatOutput : null,
        CoolingOutput = type.CoolingOutput > 0 ? type.CoolingOutput : null,
        Seer = type.Form == ComponentForm.Chiller ? Kept(type.Seer) : null,
        ChillerKind = type.Form == ComponentForm.Chiller ? type.ChillerKind.ToString() : null,
        GasInput = Kept(type.GasInput),
        Flue = type.Flue == ApplianceFlue.Usual ? null : type.Flue.ToString(),
        Coverage = Kept(type.Coverage), KFactor = Kept(type.KFactor),
        Candela = Kept(type.Candela), ListedSpacing = Kept(type.ListedSpacing), SoundOutput = Kept(type.SoundOutput),
        Temperature = Kept(type.Temperature), SupplyPressure = type.SupplyPressure > 0 ? type.SupplyPressure : null,
        HeatExponent = type.Form is ComponentForm.Radiator or ComponentForm.TowelRail ? type.HeatExponent : null,
        FloorOutput = type.Form == ComponentForm.UnderfloorHeating ? type.FloorOutput : null,
        FloorOutputLimit = type.Form == ComponentForm.UnderfloorHeating ? type.FloorOutputLimit : null,
        PipeSpacing = type.Form == ComponentForm.UnderfloorHeating ? type.PipeSpacing : null,
        Airflow = type.Form is ComponentForm.HeatRecoveryUnit or ComponentForm.ExtractUnit or ComponentForm.FanCoilUnit or ComponentForm.ChilledBeam
            or ComponentForm.AirHandlingUnit or ComponentForm.VavBox or ComponentForm.AirAdmittanceValve ? type.Airflow : null,
        AvailablePressure = type.Form is ComponentForm.HeatRecoveryUnit or ComponentForm.ExtractUnit or ComponentForm.AirHandlingUnit ? type.AvailablePressure : null,
        HeatRecovery = type.Form is ComponentForm.HeatRecoveryUnit or ComponentForm.AirHandlingUnit ? type.HeatRecovery : null,
        MinimumAirflow = type.Form == ComponentForm.VavBox && type.MinimumAirflow > 0 ? type.MinimumAirflow : null,
        OutdoorAirShare = type.Form == ComponentForm.AirHandlingUnit && type.OutdoorAirShare < 1 ? type.OutdoorAirShare : null,
        Safeguard = type.Form == ComponentForm.AirHandlingUnit && type.Safeguard != RecirculationSafeguard.None ? type.Safeguard.ToString() : null,
        Hepa = type.Form == ComponentForm.AirHandlingUnit && type.Hepa ? true : null,
        Humidifier = type.Form == ComponentForm.AirHandlingUnit && type.Humidifier ? true : null,
        SpecificFanPower = Kept(type.SpecificFanPower),
        SpaceEfficiency = Kept(type.SpaceEfficiency),
        WaterEfficiency = Kept(type.WaterEfficiency),
        StandingLoss = Kept(type.StandingLoss),
        PressureLoss = type.PressureLoss > 0 ? type.PressureLoss : null,
        RatedAirflow = type.RatedAirflow > 0 ? type.RatedAirflow : null,
        ContinuousRate = type.ContinuousRate > 0 ? type.ContinuousRate : null,
        VentArea = type.VentArea > 0 ? type.VentArea : null,
        Load = Kept(type.Load),
        Lumens = Kept(type.Lumens),
        Distribution = type.Kind == BuiltInCategory.LightingFixtures ? type.Distribution.ToString() : null,
        Photometry = type.Photometry is { } photometry
            ? new PhotometryDto
            {
                Source = photometry.Source, Lumens = photometry.Lumens, Watts = photometry.Watts, Planes = photometry.Planes.ToList(),
                Angles = photometry.Angles.ToList(), Candela = photometry.Candela.Select(plane => plane.ToList()).ToList()
            }
            : null,
        Ways = type.Form == ComponentForm.ConsumerUnit && type.Ways > 0 ? type.Ways : null,
        SupplyRating = type.Form == ComponentForm.ConsumerUnit ? Kept(type.SupplyRating) : null,
        ExternalImpedance = type.Form == ComponentForm.ConsumerUnit ? Kept(type.ExternalImpedance) : null,
        SurgeProtection = type.Form == ComponentForm.ConsumerUnit ? type.SurgeProtection : null,
        CombinedSewer = type.Form == ComponentForm.SurfaceWaterOutfall && type.CombinedSewer ? true : null,
        Fuel = type.Fuel == ApplianceFuel.Gas ? null : type.Fuel.ToString(),
        Bunded = type.Bunded ? true : null,
        Outlets = type.Outlets > 1 ? type.Outlets : null,
        Tethered = type.Tethered ? true : null,
        AutoSwitched = type.AutoSwitched ? true : null,
        SeatHeight = type.SeatHeight > 0 ? type.SeatHeight : null,
        KneeRecess = type.KneeRecess > 0 ? type.KneeRecess : null,
        Phases = type.Form == ComponentForm.ConsumerUnit && type.Phases == 3 ? 3 : null,
        Solids = type.Solids.Count == 0 ? null : type.Solids.Select(solid => new ComponentSolidDto
        {
            Name = solid.Name, Shape = solid.Shape.ToString(), Finish = solid.Finish.ToString(),
            From = solid.From, To = solid.To, Back = solid.Back, Front = solid.Front, Bottom = solid.Bottom, Top = solid.Top,
            Plane = solid.IsSketched && solid.Plane != SketchPlane.Top ? solid.Plane.ToString() : null,
            Profile = solid.Profile.Count == 0 ? null : solid.Profile.SelectMany(point => new[] { point.X, point.Y }).ToList(),
            Path = solid.Path.Count == 0 ? null : solid.Path.SelectMany(point => new[] { point.X, point.Y }).ToList(),
            ClosedPath = solid.ClosedPath ? true : null,
            Void = solid.IsVoid ? true : null,
            VoidCuts = solid.IsVoid && solid.Cuts != VoidCuts.Everything ? solid.Cuts.ToString() : null,
            ProfileBulges = SketchArcs.AnyArc(solid.ProfileBulges) ? solid.ProfileBulges.ToList() : null,
            PathBulges = SketchArcs.AnyArc(solid.PathBulges) ? solid.PathBulges.ToList() : null,
            Holes = solid.Holes.Count == 0 ? null : solid.Holes.Select(hole => new SketchLoopDto
            {
                Points = hole.Points.SelectMany(point => new[] { point.X, point.Y }).ToList(),
                Bulges = SketchArcs.AnyArc(hole.Bulges) ? hole.Bulges.ToList() : null
            }).ToList(),
            Formulas = solid.Formulas.Count(entry => !string.IsNullOrWhiteSpace(entry.Value)) == 0
                ? null
                : solid.Formulas.Where(entry => !string.IsNullOrWhiteSpace(entry.Value)).ToDictionary(entry => entry.Key, entry => entry.Value)
        }).ToList(),
        Parameters = type.Parameters.Count == 0 ? null : type.Parameters.Select(parameter => new FamilyParameterDto
        {
            Name = parameter.Name, Kind = parameter.Kind.ToString(), Value = parameter.Value,
            Formula = parameter.IsWorkedOut ? parameter.Formula : null,
            Instance = parameter.Instance ? true : null
        }).ToList(),
        SizeFormulas = type.SizeFormulas.Count(entry => !string.IsNullOrWhiteSpace(entry.Value)) == 0
            ? null
            : type.SizeFormulas.Where(entry => !string.IsNullOrWhiteSpace(entry.Value)).ToDictionary(entry => entry.Key, entry => entry.Value),
        Mesh = type.Mesh is not { } model ? null : new ComponentMeshDto
        {
            Source = model.Source,
            Positions = Packed(model.Positions.SelectMany(p => new[] { (float)p.X, (float)p.Y, (float)p.Z }).ToArray()),
            Triangles = Packed(model.Triangles.ToArray()),
            Edges = Packed(model.Edges.ToArray())
        },
        Width = type.Width,
        Depth = type.Depth,
        Height = type.Height,
        DefaultElevation = type.DefaultElevation,
        MaterialId = type.MaterialId,
        Colour = type.Colour.ToString(),
        TypeMark = type.TypeMark,
        AssemblyCode = type.AssemblyCode,
        Keynote = type.Keynote,
        Manufacturer = type.Manufacturer,
        Url = type.Url,
        Description = type.Description,
        Cost = type.Cost
    };

    /// <summary>A material read back from a project or family file.</summary>
    internal static Material ReadMaterial(MaterialDto material)
    {
        var read = new Material(material.Name)
        {
            Id = material.Id,
            Density = material.Density,
            ThermalConductivity = material.ThermalConductivity,
            SurfaceColour = ParseColour(material.SurfaceColour, new ColourRgb(0x9A, 0x9A, 0x9A)),
            CutColour = ParseColour(material.CutColour, new ColourRgb(0x7A, 0x7A, 0x7A)),
            Manufacturer = material.Manufacturer,
            ClassificationCode = material.ClassificationCode,
            CostPerCubicMetre = material.CostPerCubicMetre,
            Keynote = material.Keynote ?? string.Empty
        };

        // Its face as saved; a material saved before patterns laid as its name says.
        if (material.Pattern is null) SurfacePatterns.Settle(read);
        else
        {
            read.Pattern = ParseEnum(material.Pattern, SurfacePattern.None);
            read.UnitLength = Finite(material.UnitLength, 0, 100000);
            read.UnitHeight = Finite(material.UnitHeight, 0, 100000);
            read.JointWidth = Finite(material.JointWidth, 0, 1000);
            read.UnitStrength = Finite(material.UnitStrength, 0, 110);
            read.Mortar = ParseEnum(material.Mortar, MortarClass.M4);
            read.WaterAbsorption = Finite(material.WaterAbsorption, 0, 100);
            read.Group = ParseEnum(material.Group, MasonryGroup.Group1);
            read.Category = ParseEnum(material.Category, UnitCategory.CategoryII);
            read.ReactionToFire = Euroclass.TryParse(material.ReactionToFire, out var fire) ? fire.ToString() : string.Empty;
            read.RoofCovering = RoofDesignation.TryParse(material.RoofCovering, out var roof) ? roof.ToString() : UsRoofClass.TryParse(material.RoofCovering, out var usRoof) ? usRoof.ToString() : string.Empty;
            read.Thermoplastic = Core.Materials.Thermoplastic.TryParse(material.Thermoplastic, out var plastic) ? Core.Materials.Thermoplastic.Said(plastic) : string.Empty;
            read.SoundAbsorption = Core.Materials.SoundAbsorption.TryParse(material.SoundAbsorption, out var absorber) ? Core.Materials.SoundAbsorption.Said(absorber) : string.Empty;
            read.JointColour = ParseColour(material.JointColour, new ColourRgb(0xC8, 0xC2, 0xB4));
            read.Reflectance = Finite(material.Reflectance, 0, 1);
        }

        return read;
    }

    /// <summary>A component family read back from a project or family file.</summary>
    internal static ComponentType ReadComponentType(ComponentTypeDto type) =>
        new ComponentType(
            type.Name,
            ParseEnum(type.Category, BuiltInCategory.Furniture),
            ParseEnum(type.Form, ComponentForm.Box),
            Size(type.Width, 600), Size(type.Depth, 600), Size(type.Height, 600))
        {
            Id = type.Id,
            MadeOf = type.MadeOf?.Trim() ?? string.Empty,
            Placement = ParseEnum(type.Placement, ComponentPlacement.Freestanding),
            DefaultElevation = Math.Max(0, type.DefaultElevation),
            AgainstWall = type.AgainstWall ?? ComponentType.BacksOntoWallByDefault(ParseEnum(type.Form, ComponentForm.Box)),
            Enclosure = ParseEnum(type.Enclosure, ShowerEnclosure.None),
            ExtractRate = type.ExtractRate is >= 0 and < 10000 ? type.ExtractRate.Value : 0,
            Efficacy = type.Efficacy is >= 0 and < 1000 ? type.Efficacy.Value : 0,
            WaterDemand = ParseEnum(type.WaterDemand, TreeWaterDemand.Unknown),
            StemDiameter = type.StemDiameter is >= 0 and < 10000 ? type.StemDiameter.Value : 0,
            BotanicalName = type.BotanicalName?.Trim() ?? string.Empty,
            NurserySize = type.NurserySize?.Trim() ?? string.Empty,
            HotWater = ParseEnum(type.HotWater, BoilerHotWater.Combi),
            Access = ParseEnum(type.Access, DrainAccessKind.InspectionChamber),
            HeatOutput = type.HeatOutput is >= 0 and < 1e7 ? type.HeatOutput.Value : TemplateHeat(type.Name, type.Width)?.HeatOutput ?? 0,
            CoolingOutput = type.CoolingOutput is >= 0 and < 1e7 ? type.CoolingOutput.Value : 0,
            Seer = type.Seer is >= 0 and <= 20 ? type.Seer.Value : 0,
            ChillerKind = ParseEnum(type.ChillerKind, ChillerKind.AirCooled),
            GasInput = type.GasInput is >= 0 and < 1e7 ? type.GasInput.Value : TemplateElectric(type.Name, type.Form)?.GasInput ?? 0,
            Flue = ParseEnum(type.Flue, ApplianceFlue.Usual),
            Coverage = type.Coverage is >= 0 and < 1e5 ? type.Coverage.Value : TemplateElectric(type.Name, type.Form)?.Coverage ?? 0,
            KFactor = type.KFactor is >= 0 and < 1e4 ? type.KFactor.Value : TemplateElectric(type.Name, type.Form)?.KFactor ?? 0,
            Candela = type.Candela is >= 0 and < 1e5 ? type.Candela.Value : TemplateElectric(type.Name, type.Form)?.Candela ?? 0,
            ListedSpacing = type.ListedSpacing is >= 0 and < 1e5 ? type.ListedSpacing.Value : TemplateElectric(type.Name, type.Form)?.ListedSpacing ?? 0,
            SoundOutput = type.SoundOutput is >= 0 and < 200 ? type.SoundOutput.Value : TemplateElectric(type.Name, type.Form)?.SoundOutput ?? 0,
            Temperature = type.Temperature is >= 0 and < 1000 ? type.Temperature.Value : TemplateElectric(type.Name, type.Form)?.Temperature ?? 0,
            SupplyPressure = type.SupplyPressure is >= 0 and < 1000 ? type.SupplyPressure.Value : 0,
            HeatExponent = type.HeatExponent is >= 1 and <= 2 ? type.HeatExponent.Value : TemplateHeat(type.Name, type.Width)?.HeatExponent ?? 1.3,
            FloorOutput = type.FloorOutput is >= 0 and < 1000 ? type.FloorOutput.Value : 0,
            FloorOutputLimit = type.FloorOutputLimit is >= 0 and < 10000 ? type.FloorOutputLimit.Value : 0,
            PipeSpacing = type.PipeSpacing is >= 0 and < 10000 ? type.PipeSpacing.Value : 0,
            Airflow = type.Airflow is >= 0 and < 100000 ? type.Airflow.Value : 0,
            AvailablePressure = type.AvailablePressure is >= 0 and < 100000 ? type.AvailablePressure.Value : 0,
            HeatRecovery = type.HeatRecovery is >= 0 and <= 1 ? type.HeatRecovery.Value : 0,
            MinimumAirflow = type.MinimumAirflow is >= 0 and < 100000 ? type.MinimumAirflow.Value : 0,
            OutdoorAirShare = type.OutdoorAirShare is >= 0 and <= 1 ? type.OutdoorAirShare.Value : 1,
            Safeguard = ParseEnum(type.Safeguard, RecirculationSafeguard.None),
            Hepa = type.Hepa ?? false,
            Humidifier = type.Humidifier ?? false,
            SpecificFanPower = type.SpecificFanPower is >= 0 and <= 10 ? type.SpecificFanPower.Value : TemplateElectric(type.Name, type.Form)?.SpecificFanPower ?? 0,
            SpaceEfficiency = type.SpaceEfficiency is >= 0 and <= 1000 ? type.SpaceEfficiency.Value : TemplateElectric(type.Name, type.Form)?.SpaceEfficiency ?? 0,
            WaterEfficiency = type.WaterEfficiency is >= 0 and <= 1000 ? type.WaterEfficiency.Value : TemplateElectric(type.Name, type.Form)?.WaterEfficiency ?? 0,
            StandingLoss = type.StandingLoss is >= 0 and < 100 ? type.StandingLoss.Value : TemplateElectric(type.Name, type.Form)?.StandingLoss ?? 0,
            PressureLoss = type.PressureLoss is >= 0 and < 100000 ? type.PressureLoss.Value : 0,
            RatedAirflow = type.RatedAirflow is >= 0 and < 100000 ? type.RatedAirflow.Value : 0,
            ContinuousRate = type.ContinuousRate is >= 0 and < 100000 ? type.ContinuousRate.Value : 0,
            VentArea = type.VentArea is >= 0 and < 1e7 ? type.VentArea.Value : 0,
            Load = type.Load is >= 0 and < 1e7 ? type.Load.Value : TemplateElectric(type.Name, type.Form)?.Load ?? 0,
            Lumens = type.Lumens is >= 0 and < 1e7 ? type.Lumens.Value : TemplateElectric(type.Name, type.Form)?.Lumens ?? 0,
            Distribution = type.Distribution is not null ? ParseEnum(type.Distribution, LightDistribution.Diffuse) : TemplateElectric(type.Name, type.Form)?.Distribution ?? LightDistribution.Diffuse,
            Photometry = PhotometryOf(type.Photometry),
            Ways = type.Ways is > 0 and < 1000 ? type.Ways.Value : TemplateElectric(type.Name, type.Form)?.Ways ?? 0,
            SupplyRating = type.SupplyRating is >= 0 and < 1e5 ? type.SupplyRating.Value : TemplateElectric(type.Name, type.Form)?.SupplyRating ?? 0,
            ExternalImpedance = type.ExternalImpedance is >= 0 and < 1000 ? type.ExternalImpedance.Value : TemplateElectric(type.Name, type.Form)?.ExternalImpedance ?? 0,
            SurgeProtection = type.SurgeProtection ?? TemplateElectric(type.Name, type.Form)?.SurgeProtection ?? false,
            CombinedSewer = type.CombinedSewer == true,
            Fuel = ParseEnum(type.Fuel, ApplianceFuel.Gas),
            Bunded = type.Bunded == true,
            Outlets = type.Outlets is > 1 and <= 12 ? type.Outlets.Value : 1,
            Tethered = type.Tethered == true,
            AutoSwitched = type.AutoSwitched == true,
            SeatHeight = type.SeatHeight is > 0 and < 1000 ? type.SeatHeight.Value : 0,
            KneeRecess = type.KneeRecess is > 0 and < 5000 ? type.KneeRecess.Value : 0,
            Phases = type.Phases == 3 ? 3 : 1,
            FlowRate = Water(type.FlowRate, ParseEnum(type.Form, ComponentForm.Box) switch { ComponentForm.Basin => 6, ComponentForm.Sink => 8, ComponentForm.Shower => 10, _ => 0 }),
            FlushVolume = Water(type.FlushVolume, ParseEnum(type.Form, ComponentForm.Box) is ComponentForm.Toilet or ComponentForm.WallHungToilet ? 6 : 0),
            PartFlushVolume = type.PartFlushVolume is >= 0 and < 100 ? type.PartFlushVolume.Value
                : type.FlushVolume is null && ParseEnum(type.Form, ComponentForm.Box) is ComponentForm.Toilet or ComponentForm.WallHungToilet ? 4 : 0,
            Capacity = Water(type.Capacity, ParseEnum(type.Form, ComponentForm.Box) switch
            {
                ComponentForm.Bath => 185, ComponentForm.HotWaterCylinder => TemplateElectric(type.Name, type.Form)?.Capacity ?? 0, _ => 0
            }),
            WaterPerUse = Water(type.WaterPerUse, ParseEnum(type.Form, ComponentForm.Box) switch { ComponentForm.Dishwasher => 1.25, ComponentForm.WashingMachine => 8.17, _ => 0 }),
            Mesh = MeshFrom(type.Mesh),
            MaterialId = type.MaterialId,
            Colour = ParseColour(type.Colour, new ColourRgb(0xB4, 0x9A, 0x74)),
            TypeMark = type.TypeMark,
            AssemblyCode = type.AssemblyCode,
            Keynote = type.Keynote,
            Manufacturer = type.Manufacturer,
            Url = type.Url,
            Description = type.Description,
            Cost = type.Cost
        }.WithSolids((type.Solids ?? new List<ComponentSolidDto>()).Select(solid => new ComponentSolid
        {
            Name = solid.Name,
            Shape = ParseEnum(solid.Shape, SolidShape.Box),
            Finish = ParseEnum(solid.Finish, Core.Views.ComponentModel.PartFinish.Body),
            From = solid.From, To = solid.To, Back = solid.Back, Front = solid.Front, Bottom = solid.Bottom, Top = solid.Top,
            Plane = ParseEnum(solid.Plane, SketchPlane.Top),
            Profile = PointsFrom(solid.Profile),
            Path = PointsFrom(solid.Path),
            ClosedPath = solid.ClosedPath == true,
            IsVoid = solid.Void == true,
            Cuts = ParseEnum(solid.VoidCuts, VoidCuts.Everything),
            ProfileBulges = BulgesFrom(solid.ProfileBulges),
            PathBulges = BulgesFrom(solid.PathBulges),
            Holes = (solid.Holes ?? new List<SketchLoopDto>())
                .Select(hole => new SketchLoop { Points = PointsFrom(hole.Points), Bulges = BulgesFrom(hole.Bulges) })
                .Where(hole => hole.Points.Count >= 2).ToList(),
            Formulas = FormulasFrom(solid.Formulas)
        })).WithParameters((type.Parameters ?? new List<FamilyParameterDto>())
            .Where(parameter => !string.IsNullOrWhiteSpace(parameter.Name))
            .Select(parameter => new FamilyParameter
            {
                Name = parameter.Name.Trim(),
                Kind = ParseEnum(parameter.Kind, FamilyParameterKind.Length),
                Value = double.IsFinite(parameter.Value) ? parameter.Value : 0,
                Formula = parameter.Formula ?? string.Empty,
                Instance = parameter.Instance == true
            })).WithSizeFormulas(type.SizeFormulas ?? new Dictionary<string, string>());

    /// <summary>A type's identity read back onto it: what was saved replaces what it had, and a figure out of range is kept within it.</summary>
    internal static void ReadIdentity(TypeIdentityDto identity, ElementType type)
    {
        if (identity.TypeMark is { } mark) type.TypeMark = mark;
        if (identity.AssemblyCode is { } code) type.AssemblyCode = code;
        if (identity.Keynote is { } keynote) type.Keynote = keynote;
        if (identity.Manufacturer is { } maker) type.Manufacturer = maker;
        if (identity.Url is { } url) type.Url = url;
        if (identity.Description is { } description) type.Description = description;
        type.Cost = identity.Cost;
        if (identity.ClassificationCode is { } classification) type.ClassificationCode = classification;
        if (identity.ModelNumber is { } model) type.ModelNumber = model;
        if (identity.PartsWarranty is { } parts && double.IsFinite(parts)) type.PartsWarranty = Math.Clamp(parts, 0, 50);
        if (identity.LabourWarranty is { } labour && double.IsFinite(labour)) type.LabourWarranty = Math.Clamp(labour, 0, 50);
        if (identity.WarrantyGuarantor is { } guarantor) type.WarrantyGuarantor = guarantor;
        if (identity.ExpectedLife is { } life && double.IsFinite(life)) type.ExpectedLife = Math.Clamp(life, 0, 200);
    }
}
