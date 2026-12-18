using System.Globalization;
using System.IO;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.UI.Export;

/// <summary>
/// What Approved Document O asks the building control body to be given where its dynamic method is used (Appendix B, Part 2b), as a PDF or as a
/// part of the energy report: the verdict; each room against CIBSE TM59's limits; the shared corridors' warmth; the program and the weather file,
/// who is in the rooms, what runs in them and when the windows open, as they were modelled; the weather of the year; and the warmest rooms' weeks.
/// </summary>
public static class OverheatingReport
{
    /// <summary>The most rooms whose warmest weeks are drawn.</summary>
    private const int Drawn = 4;

    private static string F(double value, string format) => value.ToString(format, CultureInfo.CurrentCulture);

    /// <summary>The verdict as a sentence, and how it reads: met only with the weather TM59 asks for.</summary>
    public static (string Said, ReportTone Tone) Verdict(DynamicAssessment assessment)
    {
        var rooms = assessment.Units.SelectMany(unit => unit.Rooms).ToList();
        var over = rooms.Count(room => !room.Complies);
        var what = assessment.Units.Count == 1 ? "The home" : $"All {assessment.Units.Count} homes";
        if (rooms.Count == 0) return ("No living room, kitchen or bedroom was found to judge.", ReportTone.Unmet);
        if (over > 0) return ($"{over} of {rooms.Count} rooms {(over == 1 ? "is" : "are")} over CIBSE TM59's limits: requirement O1 is not met by the dynamic method.", ReportTone.Unmet);
        return assessment.Weather.IsDesignSummer
            ? ($"{what} meet{(assessment.Units.Count == 1 ? "s" : string.Empty)} requirement O1 by the dynamic method: every room is within CIBSE TM59's limits.", ReportTone.Met)
            : ("Every room is within CIBSE TM59's limits with this weather. It is not the file TM59 asks for, so this does not show compliance.", ReportTone.Plain);
    }

    /// <summary>A report of the dynamic method alone.</summary>
    public static ReportDocument Build(BimDocument document, DynamicAssessment assessment, string version, DateTime on)
    {
        var project = document.ProjectInformation;
        var date = on.ToString("d MMMM yyyy", CultureInfo.CurrentCulture);
        var report = new ReportDocument($"{project.Name} - overheating report, {date} - BIMDesigner {version}");
        report.Title("Overheating Report", $"{project.Name}{(string.IsNullOrWhiteSpace(project.Address) ? string.Empty : $", {project.Address}")}");
        report.Facts(new[]
        {
            ("Project", string.IsNullOrWhiteSpace(project.Number) ? project.Name : $"{project.Number} - {project.Name}"),
            ("Client", string.IsNullOrWhiteSpace(project.Client) ? "-" : project.Client),
            ("Address", string.IsNullOrWhiteSpace(project.Address) ? "-" : project.Address),
            ("Date", date),
            ("Method", "Approved Document O, 2021 edition, Section 2: dynamic thermal modelling to CIBSE TM59:2017, with the limits of paragraph 2.6")
        });
        Section(report, assessment, version, alone: true);
        return report;
    }

    /// <summary>The dynamic method's part of a report.</summary>
    public static void Section(ReportDocument report, DynamicAssessment assessment, string version, bool alone = false)
    {
        report.Heading(alone ? "Summary" : "Overheating - Approved Document O, dynamic method (CIBSE TM59)");
        var (said, tone) = Verdict(assessment);
        report.Paragraph(said, tone, 10.5);
        report.Paragraph(
            "A design-stage calculation, worked hour by hour from the building model as it stands" +
            (assessment.Weather.IsDesignSummer ? "." : ", with weather that shows how the homes behave and not whether they comply: for building control, CIBSE's design summer year 1 for the 2020s, high emissions, 50th percentile, for the nearest place is needed."),
            ReportTone.Muted);

        report.Heading("Each room against TM59's limits", 2);
        report.Table(new[]
            {
                new ReportColumn("Home", 1.2), new ReportColumn("Room", 1.7), new ReportColumn("Warmest, °C", 0.9, Right: true), new ReportColumn("Limit", 2.8), new ReportColumn("Hours over", 2.6), new ReportColumn("", 0.8)
            },
            assessment.Units.SelectMany(unit => unit.Rooms.SelectMany(room => room.Checks.Select((check, at) => (IReadOnlyList<ReportCell>)new[]
            {
                (ReportCell)(at == 0 ? unit.Said : string.Empty), at == 0 ? room.Name : string.Empty, at == 0 ? F(room.Warmest.Temperature, "0.0") : string.Empty, check.Requirement, check.Detail,
                new ReportCell(check.Met ? "Met" : "Not met", check.Met ? ReportTone.Met : ReportTone.Unmet)
            }))));
        if (assessment.Corridors.Count > 0)
        {
            report.Heading("Shared corridors and stairs", 2);
            report.Paragraph("TM59 sets no limit a shared corridor fails: over 28 °C for more than 3% of the year is to be reported as a significant risk of overheating.");
            report.Table(new[] { new ReportColumn("Corridor", 2.4), new ReportColumn("Warmest, °C", 1, Right: true), new ReportColumn("Hours over 28 °C", 3.4), new ReportColumn("", 1) },
                assessment.Corridors.Select(room => (IReadOnlyList<ReportCell>)new[]
                {
                    (ReportCell)room.Name, F(room.Warmest.Temperature, "0.0"), room.Checks[0].Detail, new ReportCell(room.Complies ? "No risk" : "A risk", room.Complies ? ReportTone.Met : ReportTone.Unmet)
                }));
        }

        report.Heading("How it was modelled (Appendix B, Part 2b)", 2);
        var weather = assessment.Weather;
        report.Facts(new[] { ("Program", $"BIMDesigner {version}") }
            .Concat(assessment.Modelled)
            .Append(("The weather's year", $"{weather.Place}, {F(Math.Abs(weather.Latitude), "0.00")}° {(weather.Latitude < 0 ? "S" : "N")}: mean {F(weather.MeanTemperature, "0.0")} °C, warmest hour {F(weather.Warmest, "0.0")} °C{(weather.Source.Length > 0 ? $"; {weather.Source}" : string.Empty)}"))
            .Append(("Judged by", assessment.Route == OverheatingRoute.Natural
                ? "TM59's criteria for homes mainly naturally ventilated: (a) a degree or more over the adaptive limit for no more than 3% of the hours occupied from May to September; (b) bedrooms over 26 °C for no more than 1% of the year's hours from 10 pm to 7 am"
                : "TM59's criterion for homes mainly mechanically ventilated: over 26 °C for no more than 3% of the hours occupied in the year"))
            .Append(("The program's checks", "Its engine is tested against ASHRAE Standard 140's free-floating and heated test buildings (600, 620, 650 and 900 series), its results within those of the standard's reference programs")));
        if (assessment.Notes.Count > 0)
        {
            report.Heading("What this method takes that the model does not say", 2);
            foreach (var note in assessment.Notes) report.Paragraph($"•  {note}");
        }

        var warmest = assessment.Units.SelectMany(unit => unit.Rooms).OrderBy(room => room.Complies).ThenByDescending(room => room.Warmest.Temperature).Take(Drawn).ToList();
        if (warmest.Count == 0) return;
        report.Heading(warmest.Count == 1 ? "Its warmest week" : "The warmest rooms' warmest weeks", 2);
        foreach (var room in warmest)
            report.Block(150, (dc, area) => TemperatureChart.Draw(dc, area, assessment, room, TemperatureChart.Paper, 7.5, 1));
    }

    /// <summary>A suggested file name: the project's, as an overheating report.</summary>
    public static string SuggestedFileName(BimDocument document)
    {
        var name = new string(document.ProjectInformation.Name.Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim();
        return $"{(name.Length == 0 ? "Homes" : name)} - Overheating Report.pdf";
    }
}
