using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// The bill of quantities as a spreadsheet (round 188): each work section under its heading, each item with its reference, its NRM2 rule, its description,
/// quantity and unit, and the rate and amount columns empty for pricing, as a bill goes out to tender; and what the model holds that it could not measure.
/// </summary>
public static class BillReports
{
    public static void WriteXlsx(Stream output, BimDocument document)
    {
        var bill = BillOfQuantities.Of(document);
        var sheet = new XlsxSheet("Bill of quantities", new[]
        {
            ("Item", HeadingKind.Plain), ("NRM2 rule", HeadingKind.Plain), ("Description", HeadingKind.Plain), ("Quantity", HeadingKind.Plain),
            ("Unit", HeadingKind.Plain), ("Rate", HeadingKind.Optional), ("Amount", HeadingKind.Optional)
        });
        foreach (var section in bill.Sections)
        {
            sheet.Add(string.Empty, $"/{section.Number:00}", $"WORK SECTION {section.Number}: {section.Title.ToUpperInvariant()}", null, null, null, null);
            foreach (var item in section.Items)
                sheet.Add(item.Reference, item.Rule, item.Description, item.Quantity, item.UnitSaid, null, null);
            sheet.Add(string.Empty, string.Empty, $"Work section {section.Number} carried to collection", null, null, null, null);
        }

        var missing = new XlsxSheet("Not measured", new[] { ("What the model holds that was not measured, and why", HeadingKind.Plain) });
        foreach (var note in bill.NotMeasured) missing.Add(note);
        XlsxWriter.Write(output, new[] { sheet, missing });
    }
}
