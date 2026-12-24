using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.UI.Export;

/// <summary>
/// The home's energy and overheating report: a PDF to hand on - to the client, to the energy assessor, to
/// building control as the design stands - setting out what the Energy Rating window works out. Its SAP 10.3
/// and environmental impact ratings on their bands; its emission, primary energy and fabric energy efficiency
/// rates against the notional home's targets and each other thing Approved Document L 2026 asks; the home as
/// SAP takes it, its fabric, its thermal bridges and its solar arrays; what was taken that the model does not
/// say; its overheating by Approved Document O's simplified method, room by room and opening by opening, and by the dynamic method where it has been run; and,
/// as appendices, the worksheets box by box. It says plainly that it is a design-stage calculation, not an
/// accredited assessor's: the as-designed and as-built SAP calculations and their BREL reports are theirs.
///
/// A building of several homes is summed up first - every home's ratings and rates in one table, the averages, what is asked of the building as one -
/// and then each home has a chapter of its own, and one table of its worksheets (round 249).
/// </summary>
public static class EnergyReport
{
    private static string F(double value, string format) => value.ToString(format, CultureInfo.CurrentCulture);

    /// <summary>An enum's words as a sentence has them: "Point of use", not "Point Of Use".</summary>
    private static string Said<T>(T value) where T : struct, Enum
    {
        var words = EnumText.Humanise(value);
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..].ToLowerInvariant();
    }

    private static ReportCell Tick(bool met) => new(met ? "Met" : "Not met", met ? ReportTone.Met : ReportTone.Unmet);

    /// <summary>Why a project has no report: a US one, or no home to rate; null where it has one.</summary>
    public static string? WhyNot(BimDocument document) =>
        document.ProjectInformation.ClearanceStandard.IsUs() ? "SAP and the Future Homes Standard rate new homes in England; this is a US project."
        : !Domestic.HasHomes(document) ? Domestic.NotHomes(document)
        : SapSurvey.Homes(document) is var homes && homes.All(home => home.Empty) ? homes.SelectMany(home => home.Notes).FirstOrDefault() ?? "There is no heated room enclosed by walls to rate yet."
        : null;

    /// <summary>The report laid out, or null where the project has none; with what Approved Document O's dynamic method found of the model as it stands, where it has been run.</summary>
    public static ReportDocument? Build(BimDocument document, string version, DateTime on, DynamicAssessment? dynamic = null)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs() || !Domestic.HasHomes(document)) return null;
        var building = FutureHomesStandard.Building(document);
        if (building.Homes.Count == 0) return null;
        var several = building.Homes.Count + building.Unrated.Count > 1 || building.Checks.Count > 0;
        var units = Overheating.All(document);
        var project = document.ProjectInformation;
        var report = new ReportDocument($"{project.Name} - energy and overheating report, {on.ToString("d MMMM yyyy", CultureInfo.CurrentCulture)} - BIMDesigner {version}");

        // ---- what it is ----------------------------------------------------------------
        report.Title("Energy and Overheating Report", $"{project.Name}{(string.IsNullOrWhiteSpace(project.Address) ? string.Empty : $", {project.Address}")}");
        var postcode = string.IsNullOrWhiteSpace(project.Energy.Postcode) ? Overheating.District(project.Address) : project.Energy.Postcode;
        report.Facts(new[]
        {
            ("Project", string.IsNullOrWhiteSpace(project.Number) ? project.Name : $"{project.Number} - {project.Name}"),
            ("Client", string.IsNullOrWhiteSpace(project.Client) ? "-" : project.Client),
            ("Address", string.IsNullOrWhiteSpace(project.Address) ? "-" : project.Address),
            ("Postcode", string.IsNullOrWhiteSpace(postcode) ? "-" : postcode),
            several ? ("The building", Homes(building)) : ("The home", What(building.Homes[0].Model.Home)),
            ("Date", on.ToString("d MMMM yyyy", CultureInfo.CurrentCulture)),
            ("Worked out by", $"BIMDesigner {version}, from the building model"),
            ("Method", "SAP 10.3 (12 June 2026), UK average climate; Approved Document L, Volume 1, 2026 edition (the Future Homes Standard, in force from 24 March 2027); Approved Document O, 2021 edition, simplified method" + (dynamic is null ? string.Empty : " and dynamic method, to CIBSE TM59:2017"))
        });
        report.Paragraph(
            "This is a design-stage calculation, worked from the building model as it stands. It is not an accredited SAP assessment: for building control, " +
            "an accredited energy assessor's as-designed and as-built SAP calculations, with their Building Regulations England Part L (BREL) reports, are needed. " +
            "This report sets out the same ratings, rates and checks, so the design can be checked before then and handed to them with what was assumed.", ReportTone.Muted);

        // ---- the verdict and the ratings ---------------------------------------------------
        report.Heading("Summary");
        if (several) Verdict(report, building);
        else Verdict(report, building, building.Homes[0], "The home");

        // Part O of each residential unit by itself - a block's flats one by one (1.4), and each one's checks in its own section below.
        if (units is [var unit])
            report.Paragraph(unit.Complies
                    ? $"{(unit.Unit.Length == 0 ? "It" : unit.Unit)} meets requirement O1 by Approved Document O's simplified method."
                    : $"{(unit.Unit.Length == 0 ? "It" : unit.Unit)} does not meet requirement O1 by Approved Document O's simplified method: {unit.Checks.Count(check => !check.Met)} of its {unit.Checks.Count} checks are not met.",
                unit.Complies ? ReportTone.Met : ReportTone.Unmet, 10.5);
        else if (units.Count > 1)
        {
            var hot = units.Where(each => !each.Complies).Select(each => each.Unit).ToList();
            report.Paragraph(hot.Count == 0 ? $"All {units.Count} homes meet requirement O1 by Approved Document O's simplified method."
                    : $"{(hot.Count == units.Count ? $"None of the {units.Count} homes meets" : $"{hot.Count} of the {units.Count} homes do{(hot.Count == 1 ? "es" : string.Empty)} not meet")} requirement O1 by Approved Document O's simplified method{(hot.Count == units.Count ? string.Empty : $": {string.Join(", ", hot)}")}.",
                hot.Count == 0 ? ReportTone.Met : ReportTone.Unmet, 10.5);
        }

        if (dynamic is not null)
        {
            var (said, tone) = OverheatingReport.Verdict(dynamic);
            report.Paragraph($"By its dynamic method: {char.ToLowerInvariant(said[0])}{said[1..]}", tone, 10.5);
        }

        if (several) Table(report, building);
        else Ratings(report, building.Homes[0]);

        // ---- Part L, and each home as SAP takes it ---------------------------------------------
        if (several)
            foreach (var home in building.Homes)
            {
                report.NewPage();
                report.Heading(home.Name);
                report.Paragraph($"{What(home.Model.Home)}.");
                Verdict(report, building, home, home.Name);
                Ratings(report, home);
                Chapter(report, building, home, 2);
            }
        else Chapter(report, building, building.Homes[0], 1);

        // ---- Part O ------------------------------------------------------------------------
        foreach (var overheating in units)
        {
            report.Heading($"Overheating{(overheating.Unit.Length == 0 ? string.Empty : $" - {overheating.Unit}")} - Approved Document O, simplified method");
            report.Facts(new[]
            {
                ("Location", $"{overheating.Said} is {overheating.Location}"),
                ("Cross-ventilation", overheating.CrossVentilation),
                ("Floor and glazing", $"{F(overheating.FloorArea, "0.0")} m² of floor; {F(overheating.Glazing, "0.00")} m² of glazing, {F(overheating.Glazing / Math.Max(overheating.FloorArea, 1e-9) * 100, "0.#")}%, most of it facing {overheating.Facade}"),
                ("Free area", $"{F(overheating.TotalFree, "0.00")} m² of equivalent area against {F(overheating.TotalFreeRequired, "0.00")} m²")
            });
            report.Table(new[] { new ReportColumn("Requirement", 2.6), new ReportColumn("", 0.8), new ReportColumn("How the home stands", 5) },
                overheating.Checks.Select(check => (IReadOnlyList<ReportCell>)new[] { (ReportCell)check.Requirement, Tick(check.Met), check.Detail }));
            report.Heading("Its rooms", 2);
            report.Table(new[] { new ReportColumn("Room", 2.4), new ReportColumn("Floor, m²", 1, Right: true), new ReportColumn("Glazing, m²", 1, Right: true), new ReportColumn("Share", 0.8, Right: true), new ReportColumn("Facing", 1), new ReportColumn("At night, m²", 1.1, Right: true) },
                overheating.Rooms.OrderByDescending(room => room.Share).Select(room => (IReadOnlyList<ReportCell>)new ReportCell[]
                {
                    room.Name, F(room.FloorArea, "0.0"), F(room.Glazing, "0.00"), $"{F(room.Share * 100, "0.#")}%", room.Facade, room.Bedroom ? F(room.NightFree, "0.00") : "-"
                }));
            report.Heading("Its openings - their equivalent areas by Appendix D", 2);
            report.Table(new[] { new ReportColumn("Opening", 2.2), new ReportColumn("Room", 1.6), new ReportColumn("Glass, m²", 0.9, Right: true), new ReportColumn("By day, m²", 0.9, Right: true), new ReportColumn("At night, m²", 0.9, Right: true), new ReportColumn("How it opens", 3) },
                overheating.Openings.Select(opening => (IReadOnlyList<ReportCell>)new ReportCell[]
                {
                    $"{opening.Name}{(opening.Bearing is { } way ? $", facing {EnergyRatingWindow.Compass(way)}" : string.Empty)}", opening.Room.Name, F(opening.Glazing, "0.00"), F(opening.Equivalent, "0.00"), F(opening.NightEquivalent, "0.00"), opening.Note
                }));
        }

        if (dynamic is not null) OverheatingReport.Section(report, dynamic, version);

        // ---- the worksheets -----------------------------------------------------------------
        if (several)
            foreach (var home in building.Homes)
            {
                report.NewPage();
                report.Heading($"Appendix {building.Homes.ToList().IndexOf(home) + 1} - {home.Name}'s worksheets");
                Worksheets(report, home);
            }
        else
        {
            var only = building.Homes[0];
            var appendices = new[]
            {
                ("Appendix A - the home's worksheet, for its emission and primary energy rates", only.Dwelling),
                ("Appendix B - the notional home's worksheet, for the targets", only.Target),
                ("Appendix C - the home's worksheet for its ratings, at typical occupancy", only.Rating),
                ("Appendix D - the home's fabric energy efficiency", only.DwellingFabric),
                ("Appendix E - the notional home's fabric energy efficiency", only.TargetFabric)
            };
            foreach (var (title, result) in appendices)
            {
                report.NewPage();
                report.Heading(title);
                report.Table(new[] { new ReportColumn("Box", 0.7), new ReportColumn("What", 5), new ReportColumn("Value", 1.3, Right: true), new ReportColumn("Unit", 1.2) },
                    result.Lines.Select(line => (IReadOnlyList<ReportCell>)new ReportCell[] { $"({line.Box})", line.What, Figure(line.Value), line.Unit }));
            }
        }

        return report;
    }

    /// <summary>A worksheet's figure, to the places it is worth.</summary>
    private static string Figure(double value) => value.ToString(Math.Abs(value) >= 100 ? "#,0" : "0.###", CultureInfo.CurrentCulture);

    /// <summary>What a home is, as a line has it: a flat or a house, its storeys and its floor.</summary>
    private static string What(SapDwelling home) =>
        $"{(home.Flat ? "A flat" : "A house")} of {home.Storeys} storey{(home.Storeys == 1 ? string.Empty : "s")}, {F(home.FloorArea, "0.0")} m² of floor";

    /// <summary>What a building's homes are: how many flats and houses, and their floor.</summary>
    private static string Homes(FhsBuilding building)
    {
        static string Count(int count, string what) => $"{count} {what}{(count == 1 ? string.Empty : "s")}";
        var (flats, houses) = (building.Homes.Count(home => home.Model.Home.Flat), building.Homes.Count(home => !home.Model.Home.Flat));
        var said = string.Join(" and ", new[] { flats > 0 ? Count(flats, "flat") : string.Empty, houses > 0 ? Count(houses, "house") : string.Empty }.Where(part => part.Length > 0));
        return $"{said}, {F(building.Homes.Sum(home => home.Model.Home.FloorArea), "0.0")} m² of floor between them"
               + (building.Checks.Count > 0 ? $", in {F(building.Block.TotalArea, "0")} m² over {Count(building.Block.Storeys, "storey")}" : string.Empty);
    }

    /// <summary>Whether a building's homes meet the Future Homes Standard, and which do not.</summary>
    private static void Verdict(ReportDocument report, FhsBuilding building)
    {
        var behind = building.Homes.Where(home => building.Missed(home).Count > 0).ToList();
        var asked = building.Checks.Count(check => !check.Met);
        report.Paragraph(building.Complies
                ? $"The building's homes meet the Future Homes Standard: each thing Approved Document L 2026 asks of {(building.Homes.Count == 1 ? building.Homes[0].Name : $"all {building.Homes.Count} of them")}{(building.Checks.Count > 0 ? ", and of the building," : string.Empty)} is met."
                : "The building's homes do not meet the Future Homes Standard: " + string.Join(", and ", new[]
                {
                    behind.Count == 0 ? string.Empty
                        : $"{(behind.Count == building.Homes.Count ? behind.Count == 1 ? behind[0].Name : $"all {behind.Count}" : $"{behind.Count} of the {building.Homes.Count}")} fall{(behind.Count == 1 ? "s" : string.Empty)} short of what is asked of a home",
                    asked == 0 ? string.Empty : asked == building.Checks.Count ? "neither thing asked of the building as one is met" : "one of the two things asked of the building as one is not met",
                    building.Unrated.Count > 0 ? $"{string.Join(", ", building.Unrated.Select(home => home.Name))} could not be rated" : string.Empty
                }.Where(part => part.Length > 0)) + ".",
            building.Complies ? ReportTone.Met : ReportTone.Unmet, 10.5);
    }

    /// <summary>Whether a home meets the Future Homes Standard - its own targets missed, and made up for by the building's average, said.</summary>
    private static void Verdict(ReportDocument report, FhsBuilding building, FhsAssessment home, string said)
    {
        var missed = building.Missed(home);
        report.Paragraph(missed.Count > 0
                ? $"{said} does not meet the Future Homes Standard: {missed.Count} of the {home.Checks.Count} things Approved Document L 2026 asks below {(missed.Count == 1 ? "is" : "are")} not met."
                : home.Complies ? $"{said} meets the Future Homes Standard: each thing Approved Document L 2026 asks below is met."
                : $"{said} meets the Future Homes Standard with the building's other flats: it misses its own targets, but the building's are met on average (2.6b), and the rest of what is asked is met.",
            missed.Count == 0 ? ReportTone.Met : ReportTone.Unmet, 10.5);
    }

    /// <summary>A building's homes in one table - their ratings, their rates each over its target - with the flats' averages, what is asked of the building, and what was taken.</summary>
    private static void Table(ReportDocument report, FhsBuilding building)
    {
        report.Heading("The homes, each by itself", 2);
        report.Paragraph("Each home's rates against its own notional twin's targets (SAP 10.3 Appendix R): emissions, kgCO2e/m² a year; primary energy and fabric energy efficiency, kWh/m² a year.", ReportTone.Muted);
        static ReportCell Against(double ours, double theirs) => new($"{F(ours, "0.00")} / {F(theirs, "0.00")}", Math.Round(ours, 2) <= Math.Round(theirs, 2) ? ReportTone.Met : ReportTone.Unmet);
        var rows = building.Homes.Select(home => (IReadOnlyList<ReportCell>)new[]
        {
            (ReportCell)home.Name, F(home.Model.Home.FloorArea, "0.0"), $"{home.Rating.SapRating} {SapCalculation.Band(home.Rating.SapRating)}", $"{home.Rating.EnvironmentalImpact} {SapCalculation.Band(home.Rating.EnvironmentalImpact)}",
            Against(home.DwellingEmissionRate, home.TargetEmissionRate), Against(home.DwellingPrimaryEnergyRate, home.TargetPrimaryEnergyRate), Against(home.DwellingFabricEnergyEfficiency, home.TargetFabricEnergyEfficiency),
            Tick(building.Missed(home).Count == 0)
        }).ToList();
        if (building.Averages is { } mean && building.Homes.Count(home => home.Model.Block) > 1)
            rows.Add(new[]
            {
                (ReportCell)"The flats, on average", F(mean.FloorArea, "0.0"), string.Empty, string.Empty, Against(mean.EmissionRate, mean.TargetEmissionRate), Against(mean.PrimaryEnergyRate, mean.TargetPrimaryEnergyRate),
                Against(mean.FabricEnergyEfficiency, mean.TargetFabricEnergyEfficiency), Tick(mean.Met)
            });
        report.Table(new[]
        {
            new ReportColumn("Home", 2), new ReportColumn("Floor, m²", 0.9, Right: true), new ReportColumn("SAP", 0.7, Right: true), new ReportColumn("Impact", 0.75, Right: true), new ReportColumn("DER / target", 1.35, Right: true),
            new ReportColumn("DPER / target", 1.5, Right: true), new ReportColumn("DFEE / target", 1.5, Right: true), new ReportColumn("", 0.8)
        }, rows);
        foreach (var home in building.Unrated) report.Paragraph(home.Notes.FirstOrDefault() ?? $"{home.Name} could not be rated.", ReportTone.Unmet);

        if (building.Checks.Count > 0)
        {
            report.Heading("What is asked of the building as one", 2);
            report.Table(new[] { new ReportColumn("Requirement", 2.6), new ReportColumn("", 0.8), new ReportColumn("How it stands", 5) },
                building.Checks.Select(check => (IReadOnlyList<ReportCell>)new[] { (ReportCell)check.Requirement, Tick(check.Met), check.Detail }));
        }

        if (building.Block.Notes.Count + building.Alike.Count == 0) return;
        report.Heading("What was taken of every home that the model does not say", 2);
        foreach (var note in building.Block.Notes.Concat(building.Alike)) report.Paragraph($"•  {note}");
    }

    /// <summary>A home's two ratings on their bands, and what it uses and costs.</summary>
    private static void Ratings(ReportDocument report, FhsAssessment assessment)
    {
        var (home, rating) = (assessment.Model.Home, assessment.Rating);
        report.Block(150, (dc, area) =>
        {
            Bands(dc, new Rect(area.X, area.Y, 220, area.Height), "Energy efficiency rating (SAP)", rating.SapRating, EnergyRatingWindow.CostColours);
            Bands(dc, new Rect(area.X + 245, area.Y, 220, area.Height), "Environmental impact rating", rating.EnvironmentalImpact, EnergyRatingWindow.ImpactColours);
        });
        report.Facts(new[]
        {
            ("Running costs", $"£{F(rating.Cost, "#,0")} a year at SAP's fuel prices, for the home's typical occupancy"),
            ("Space heating", $"{F(rating.SpaceHeating, "#,0")} kWh a year, {F(rating.SpaceHeating / Math.Max(rating.FloorArea, 1), "0")} kWh/m²"),
            ("Hot water", $"{F(rating.WaterHeating, "#,0")} kWh a year"),
            ("Solar electricity", home.Photovoltaics.Count == 0 ? "None" : $"{F(home.Photovoltaics.Sum(array => array.PeakPower), "0.00")} kWp, {F(rating.PhotovoltaicGenerated, "#,0")} kWh a year")
        });
    }

    /// <summary>A home's rates against its targets, what is asked of it, and the home as SAP takes it: its fabric, its thermal bridges, its solar arrays and what was taken.</summary>
    private static void Chapter(ReportDocument report, FhsBuilding building, FhsAssessment assessment, int level)
    {
        var home = assessment.Model.Home;
        report.Heading("Approved Document L 2026 - the Future Homes Standard", level);
        report.Paragraph("The home's rates against the targets its notional twin sets (SAP 10.3 Appendix R): the same size and shape, built and serviced as the notional home specification has it.");
        report.Table(new[] { new ReportColumn("Rate", 3.2), new ReportColumn("The home", 1.4, Right: true), new ReportColumn("Target", 1.4, Right: true), new ReportColumn("", 1.1) }, new[]
        {
            Rate("Dwelling emission rate (DER), kgCO2e/m² a year", assessment.DwellingEmissionRate, assessment.TargetEmissionRate, "0.00"),
            Rate("Dwelling primary energy rate (DPER), kWh/m² a year", assessment.DwellingPrimaryEnergyRate, assessment.TargetPrimaryEnergyRate, "0.0"),
            Rate("Dwelling fabric energy efficiency (DFEE), kWh/m² a year", assessment.DwellingFabricEnergyEfficiency, assessment.TargetFabricEnergyEfficiency, "0.0")
        });
        report.Heading("What it asks, each in turn", 2);
        report.Table(new[] { new ReportColumn("Requirement", 2.6), new ReportColumn("", 0.8), new ReportColumn("How the home stands", 5) },
            assessment.Checks.Select(check => (IReadOnlyList<ReportCell>)new[] { (ReportCell)check.Requirement, Tick(check.Met), check.Detail }));

        // ---- the home ----------------------------------------------------------------------
        report.Heading("The home as SAP takes it", level);
        report.Facts(new[]
        {
            ("Floor area", $"{F(home.FloorArea, "0.0")} m² over {home.Storeys} storey{(home.Storeys == 1 ? string.Empty : "s")}; {F(home.GroundFloorArea, "0.0")} m² on the ground floor; living area {F(home.LivingArea, "0.0")} m²"),
            ("Volume", $"{F(home.Volume, "0")} m³"),
            ("Air permeability", $"{F(home.AirPermeability, "0.0#")} m³/h·m² at 50 Pa"),
            ("Ventilation", $"{Said(home.Ventilation)}{(home.SpecificFanPower > 0 ? $", specific fan power {F(home.SpecificFanPower, "0.00")} W/(l/s)" : string.Empty)}{(home.HeatRecovery > 0 ? $", heat recovery {F(home.HeatRecovery * 100, "0")}%" : string.Empty)}"),
            ("Heating", home.Heating.Source == SapHeatSource.HeatNetwork && home.Network is { } network
                ? $"{home.Heating.Name}, a {(network.District ? network.Sleeved ? "district heat network, sleeved" : "district heat network" : "communal heat network")}: its heat from {network.SourcesSaid}; " +
                  $"distribution loss factor {F(network.LossFactor, "0.00")}, charging factor {F(network.SpaceFactor, "0.00")}; {home.Heating.ControlsSaid}"
                : $"{home.Heating.Name}: {F(home.Heating.SpaceEfficiency, "0")}% seasonal efficiency heating, {F(home.Heating.WaterEfficiency, "0")}% hot water; {home.Heating.ControlsSaid}"),
            ("Hot water", home.HotWater.Heater == SapWaterHeater.HeatNetwork
                ? "From the heat network" + (home.Network?.InterfaceLoss is { } unit ? $", through a heat interface unit losing {F(unit, "0.00")} kWh a day" : string.Empty)
                  + (home.HotWater.CylinderVolume > 0 ? $", to a cylinder of {F(home.HotWater.CylinderVolume, "0")} litres" : home.Network?.InterfaceLoss is null ? ", neither unit nor cylinder known" : string.Empty)
                  + (home.Heating.Source != SapHeatSource.HeatNetwork && home.Network is { } water ? $"; its heat from {water.SourcesSaid}, distribution loss factor {F(water.LossFactor, "0.00")}" : string.Empty)
                : home.HotWater.CylinderVolume > 0 ? $"{Said(home.HotWater.Heater)}, a cylinder of {F(home.HotWater.CylinderVolume, "0")} litres" : Said(home.HotWater.Heater)),
            ("Showers and baths", $"{home.Showers.Count} shower{(home.Showers.Count == 1 ? string.Empty : "s")}, {home.Baths} bath{(home.Baths == 1 ? string.Empty : "s")}{(home.WasteWaterRecovery > 0 ? $"; waste water heat recovery {F(home.WasteWaterRecovery * 100, "0")}%" : string.Empty)}"),
            ("Lighting", home.LightingWatts > 0 ? $"{F(home.LightingLumens, "#,0")} lm from {F(home.LightingWatts, "#,0")} W, {F(home.LightingLumens / home.LightingWatts, "0")} lm/W" : "Not given - SAP's default taken"),
            ("Thermal mass", $"{F(home.ThermalMass, "0")} kJ/m²K"),
            ("Shelter and shading", $"{home.ShelteredSides} sheltered side{(home.ShelteredSides == 1 ? string.Empty : "s")}; overshading {Said(home.Overshading).ToLowerInvariant()}")
        });

        report.Heading("Its fabric", 2);
        report.Paragraph($"Each surface losing heat, its U-value as its layers or its maker give it. ΣAU {F(home.Elements.Sum(element => element.Area * element.U), "0.0")} W/K.");
        report.Table(new[] { new ReportColumn("Surface", 3.6), new ReportColumn("Kind", 1.4), new ReportColumn("Area, m²", 1.0, Right: true), new ReportColumn("U, W/m²K", 1.0, Right: true), new ReportColumn("Glazing", 2.4) },
            home.Elements.OrderBy(element => element.Kind).ThenBy(element => element.Name, StringComparer.CurrentCultureIgnoreCase).Select(element => (IReadOnlyList<ReportCell>)new ReportCell[]
            {
                element.Name, Said(element.Kind), F(element.Area, "0.00"), F(element.U, "0.00"),
                element.Glazed ? $"facing {EnergyRatingWindow.Compass(element.Orientation)}{(element.Kind == SapSurface.Window ? string.Empty : $" at {F(element.Tilt, "0")}°")}, g {F(element.SolarTransmittance, "0.00")}, frame {F(element.FrameFactor, "0.0")}" : string.Empty
            }));

        report.Heading("Its thermal bridges", 2);
        if (home.Junctions.Count == 0)
            report.Paragraph($"Taken as a y-value of {F(home.YValue, "0.00")} W/m²K over the area facing outside.");
        else
        {
            report.Paragraph($"Each junction measured round the rooms, its ψ as set or as the setting gives it: {F(home.Junctions.Sum(junction => junction.Loss), "0.0")} W/K in all. A junction's own ψ is to come from its calculated detail."
                             + (home.Junctions.Any(junction => junction.Dwellings > 1) ? " SAP's default ψ, or one calculated, is the whole junction's: one shared by two homes is half in each." : string.Empty));
            report.Table(new[] { new ReportColumn("Junction", 4.4), new ReportColumn("Length, m", 1.1, Right: true), new ReportColumn("ψ, W/m·K", 1.1, Right: true), new ReportColumn("W/K", 1.0, Right: true) },
                home.Junctions.Select(junction => (IReadOnlyList<ReportCell>)new ReportCell[] { $"{junction.Code} {junction.What}{junction.Counted}", F(junction.Length, "0.00"), F(junction.Psi, "0.000"), F(junction.Loss, "0.00") }));
        }

        if (home.Photovoltaics.Count > 0)
        {
            report.Heading(assessment.Model.Block ? "Its part of the building's solar arrays" : "Its solar arrays", 2);
            report.Table(new[] { new ReportColumn("Array", 3), new ReportColumn("kWp", 1, Right: true), new ReportColumn("Facing", 1.2), new ReportColumn("Tilt", 0.8, Right: true), new ReportColumn("Overshading", 1.2, Right: true) },
                home.Photovoltaics.Select(array => (IReadOnlyList<ReportCell>)new ReportCell[] { array.Name, F(array.PeakPower, "0.00"), EnergyRatingWindow.Compass(array.Orientation), $"{F(array.Tilt, "0")}°", F(array.Shading, "0.00") }));
        }

        // What was taken of every home alike is said once, with the building - or, there being no more to it, here.
        var notes = (level == 1 ? assessment.Model.Notes.Concat(building.Block.Notes) : assessment.Model.Notes.Except(building.Alike)).ToList();
        if (notes.Count > 0)
        {
            report.Heading("What was taken that the model does not say", 2);
            report.Paragraph("To be confirmed with the products chosen, or changed in the Energy Rating window and the types' properties:", ReportTone.Muted);
            foreach (var note in notes) report.Paragraph($"•  {note}");
        }
    }

    /// <summary>
    /// A home's worksheets side by side, box by box: for its rates and its notional twin's, for its ratings, and for the fabric energy efficiency of both.
    /// </summary>
    private static void Worksheets(ReportDocument report, FhsAssessment home)
    {
        var sheets = new[] { home.Dwelling, home.Target, home.Rating, home.DwellingFabric, home.TargetFabric };
        var found = sheets.Select(sheet => sheet.Lines.GroupBy(line => line.Box).ToDictionary(box => box.Key, box => box.Last())).ToList();

        // Every box of any of them, in the order the worksheet has them.
        var order = new List<string>();
        foreach (var sheet in sheets)
        {
            var at = -1;
            foreach (var box in sheet.Lines.Select(line => line.Box))
                if (order.IndexOf(box) is >= 0 and var there) at = there;
                else order.Insert(++at, box);
        }

        report.Table(new[]
        {
            new ReportColumn("Box", 0.65), new ReportColumn("What", 3.7), new ReportColumn("The home", 1, Right: true), new ReportColumn("Notional", 1, Right: true), new ReportColumn("Ratings", 1, Right: true),
            new ReportColumn("Fabric", 0.9, Right: true), new ReportColumn("Notional", 0.95, Right: true), new ReportColumn("Unit", 1)
        }, order.Select(box =>
        {
            var line = found.First(sheet => sheet.ContainsKey(box))[box];
            return (IReadOnlyList<ReportCell>)new ReportCell[] { $"({box})", line.What }.Concat(found.Select(sheet => (ReportCell)(sheet.TryGetValue(box, out var value) ? Figure(value.Value) : "-"))).Append(line.Unit).ToArray();
        }));
        report.Paragraph("The home and Notional: for the emission and primary energy rates. Ratings: at typical occupancy, for the SAP and environmental impact ratings. Fabric: for the fabric energy efficiency.", ReportTone.Muted);
    }

    /// <summary>A rate of the home against its target: the lower is the better, met at or under it.</summary>
    private static IReadOnlyList<ReportCell> Rate(string what, double home, double target, string format) =>
        new[] { (ReportCell)what, F(home, format), F(target, format), Tick(home <= target + 1e-9) };

    /// <summary>A rating on its A to G bands, as an energy performance certificate draws it: each band longer than the one above, the rating marked against its own.</summary>
    private static void Bands(DrawingContext dc, Rect area, string title, int rating, Color[] colours)
    {
        var bands = new[] { ('A', "92+"), ('B', "81-91"), ('C', "69-80"), ('D', "55-68"), ('E', "39-54"), ('F', "21-38"), ('G', "1-20") };
        var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        FormattedText Text(string text, double size, Brush brush) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, brush, 1);
        dc.DrawText(Text(title, 9.5, Brushes.Black), new Point(area.X, area.Y));
        var band = SapCalculation.Band(rating);
        var height = (area.Height - 22) / bands.Length;
        for (var i = 0; i < bands.Length; i++)
        {
            var (letter, range) = bands[i];
            var y = area.Y + 18 + i * height;
            var width = 80 + i * 14;
            var fill = new SolidColorBrush(colours[i]);
            var ink = i is 2 or 3 or 4 ? Brushes.Black : Brushes.White;
            dc.DrawRectangle(fill, null, new Rect(area.X, y, width, height - 2));
            var label = Text($"{range}   {letter}", 8.5, ink);
            dc.DrawText(label, new Point(area.X + width - label.Width - 5, y + (height - 2 - label.Height) / 2));
            if (letter != band) continue;
            var mark = new Rect(area.Right - 46, y, 46, height - 2);
            dc.DrawRectangle(fill, null, mark);
            var said = Text($"{rating} {letter}", 10, ink);
            dc.DrawText(said, new Point(mark.X + (mark.Width - said.Width) / 2, y + (height - 2 - said.Height) / 2));
        }
    }

    /// <summary>The report written to a PDF file.</summary>
    public static void ToPdf(ReportDocument report, string path) => PdfWriter.Write(path, report.Pages());

    /// <summary>A suggested file name: the project's, as an energy report.</summary>
    public static string SuggestedFileName(BimDocument document)
    {
        var name = new string(document.ProjectInformation.Name.Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim();
        return $"{(name.Length == 0 ? "Home" : name)} - Energy and Overheating Report.pdf";
    }
}
