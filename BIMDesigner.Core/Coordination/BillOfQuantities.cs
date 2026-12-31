using System.Globalization;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Coordination;

/// <summary>
/// One item of a bill of quantities (round 188): its reference in its work section, the NRM2 tabulated rule it is measured by - work section, item,
/// level one, two and three, "14.1.2.1" - its description, its quantity rounded as NRM2 3.2.1 asks, its unit, and the elements it was measured from.
/// </summary>
public sealed record BillItem(string Reference, string Rule, string Description, double Quantity, string Unit, IReadOnlyList<Guid> From)
{
    /// <summary>Its quantity as a bill gives it: tonnes to two places, all else whole.</summary>
    public string Said => Quantity.ToString(Unit == "t" ? "#,0.00" : "#,0", CultureInfo.InvariantCulture);

    /// <summary>Its unit as printed: m², m³.</summary>
    public string UnitSaid => Unit switch { "m2" => "m²", "m3" => "m³", _ => Unit };
}

/// <summary>A work section of a bill: its NRM2 number and title, and its items.</summary>
public sealed record BillSection(int Number, string Title, IReadOnlyList<BillItem> Items);

/// <summary>A bill: its work sections, and what the model holds that could not be measured from it, and why.</summary>
public sealed record Bill(IReadOnlyList<BillSection> Sections, IReadOnlyList<string> NotMeasured)
{
    public int Count => Sections.Sum(section => section.Items.Count);
}

/// <summary>
/// A bill of quantities measured from the model by RICS's NRM 2, Detailed measurement for building works (2nd edition, 2021), in its work sectional
/// breakdown structure (2.8.3): each item described by its tabulated rule's item, its level one, two and three information, and measured as that rule
/// measures it. As 3.2.1 asks, work measured net as fixed in position; each item's quantity to the nearest whole unit - less than one given as one - and
/// tonnes to two places; dimensions measured from the model stated to the nearest 10 mm, 5 rounded up, sizes specified as they are; voids deducted as each work section has it - masonry's over
/// 0.50 m² (WS14), linings', finishes', insulation's and coverings' over 1 m² (WS20, 28, 31, 18), formwork's over 5 m² (WS11), concrete's over 0.05 m³.
/// <para>
/// What is measured: excavating and filling - topsoil, bulk and foundation excavation, support, groundwater, disposal, filling, hardcore and
/// membranes under ground floors - from the ground as surveyed (WS5); in-situ concrete by horizontal, sloping and vertical work and its formwork, bars by size and shape, and mesh (WS11); masonry by skin, the
/// cavity and its insulation (WS14); structural steel by length and weight a metre, its fittings and bolts (WS15); timber members and boarding (WS16); roof
/// coverings (WS17, 18); framed partitions and dry linings (WS20); cladding and curtain walling (WS21); windows, doors, stairs and balustrades (WS23 to 25);
/// screeds and finishes (WS28); suspended ceilings (WS30); insulation (WS31); fixtures and fittings (WS32); drainage above and below ground with their fittings
/// (WS33, 34); mechanical services' equipment, pipework, ductwork, their fittings, ancillaries and insulation (WS38); electrical equipment, cable containment
/// and final circuits (WS39); bored piles (WS7). The bill is unpriced, as one goes out to tender. A layer is taken to be what its material's name says it is.
/// </para>
/// </summary>
public static class BillOfQuantities
{
    /// <summary>NRM2's work sections (Table 2.4).</summary>
    public static readonly IReadOnlyDictionary<int, string> WorkSections = new Dictionary<int, string>
    {
        [1] = "Preliminaries", [2] = "Off-site manufactured materials, components and buildings", [3] = "Demolitions", [4] = "Alterations, repairs and conservation",
        [5] = "Excavating and filling", [6] = "Ground remediation and soil stabilisation", [7] = "Piling", [8] = "Underpinning", [9] = "Diaphragm walls and embedded retaining walls",
        [10] = "Crib walls, gabions and reinforced earth", [11] = "In-situ concrete works", [12] = "Precast/composite concrete", [13] = "Precast concrete", [14] = "Masonry",
        [15] = "Structural metalwork", [16] = "Carpentry", [17] = "Sheet roof coverings", [18] = "Tile and slate roof and wall coverings", [19] = "Waterproofing",
        [20] = "Proprietary linings and partitions", [21] = "Cladding and covering", [22] = "General joinery", [23] = "Windows, screens and lights",
        [24] = "Doors, shutters and hatches", [25] = "Stairs, walkways and balustrades", [26] = "Metalwork", [27] = "Glazing", [28] = "Floor, wall, ceiling and roof finishings",
        [29] = "Decoration", [30] = "Suspended ceilings", [31] = "Insulation, fire stopping and fire protection", [32] = "Furniture, fittings and equipment",
        [33] = "Drainage above ground", [34] = "Drainage below ground", [35] = "Site works", [36] = "Fencing", [37] = "Soft landscaping", [38] = "Mechanical services",
        [39] = "Electrical services", [40] = "Transportation", [41] = "Builder's work in connection with mechanical, electrical and transportation installations"
    };

    private sealed record Take(int Section, string Rule, string Description, string Unit, double Quantity, Guid From);

    private sealed class Takeoff
    {
        private readonly Func<Guid, bool> _measured;

        /// <summary>A takeoff that measures from what the work builds: what is there before it and kept, or comes later, is not measured (round 259).</summary>
        public Takeoff(Func<Guid, bool> measured) => _measured = measured;

        public List<Take> Takes { get; } = new();
        public SortedSet<string> NotMeasured { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// A measurement: so much of the item a rule describes, from an element - mm, mm², mm³ or kg turned to the unit. Not from
        /// what the work does not build, outside demolitions and alterations (WS3 and WS4), trees and growth cleared from the site
        /// (5.2 to 5.4, round 260) and paving and site items taken up (5.5.3, 5.5.4, round 261), which measure what it takes down - and
        /// what else is measured from what is taken down, said so: the sub-base of paving taken up dug out and taken away.
        /// </summary>
        public void Add(string rule, string description, string unit, double raw, Guid from, bool takenDown = false)
        {
            var section = int.Parse(rule[..rule.IndexOf('.')], CultureInfo.InvariantCulture);
            var removing = takenDown || section is 3 or 4 || new[] { "5.2.", "5.3.", "5.4.", "5.5.3.", "5.5.4." }.Any(prefix => rule.StartsWith(prefix, StringComparison.Ordinal));
            if (!removing && from != Guid.Empty && !_measured(from)) return;
            var quantity = unit switch
            {
                "m" => raw / 1000,
                "m2" => raw / 1e6,
                "m3" => raw / 1e9,
                "t" => raw / 1000,
                _ => raw
            };
            if (quantity <= 0 || double.IsNaN(quantity)) return;
            Takes.Add(new Take(section, rule, description, unit, quantity, from));
        }

        /// <summary>One item, from all the elements it is made up of: each its share of it, so picking the item picks them all.</summary>
        public void Item(string rule, string description, IReadOnlyList<Guid> from)
        {
            var section = int.Parse(rule[..rule.IndexOf('.')], CultureInfo.InvariantCulture);
            foreach (var id in from) Takes.Add(new Take(section, rule, description, "item", 1.0 / from.Count, id));
        }
    }

    /// <summary>What the work builds of a kind: new, or put up for a while - not what was there before it, nor what comes after.</summary>
    private static IEnumerable<T> Work<T>(BimDocument document) where T : Element => document.All<T>().Where(Phasing.Built);

    /// <summary>The bill measured from the model, work section by work section, each section's items in the order of its rules.</summary>
    public static Bill Of(BimDocument document)
    {
        using var cache = ModelCache.Begin(document);
        var take = new Takeoff(id => document.FindElement(id) is not { } element || element is Toposurface || Phasing.Built(element));
        Walls(document, take);
        Floors(document, take);
        Roofs(document, take);
        Ceilings(document, take);
        Openings(document, take);
        Stairs(document, take);
        Members(document, take);
        Foundations(document, take);
        Earth(document, take);
        Bars(document, take);
        Joints(document, take);
        Components(document, take);
        Pipework(document, take);
        Ductwork(document, take);
        Electrical(document, take);
        RainwaterGoods(document, take);
        Alterations(document, take);
        SiteWorks(document, take);

        var sections = take.Takes.GroupBy(each => each.Section).OrderBy(group => group.Key).Select(section =>
        {
            var items = section.GroupBy(each => (each.Rule, each.Description, each.Unit))
                .OrderBy(group => RuleKey(group.Key.Rule), StringComparer.Ordinal).ThenBy(group => group.Key.Description, StringComparer.Ordinal)
                .Select((group, index) => new BillItem($"{section.Key}/{index + 1}", group.Key.Rule, group.Key.Description, Rounded(group.Sum(each => each.Quantity), group.Key.Unit),
                    group.Key.Unit, group.Select(each => each.From).Distinct().ToList()))
                .ToList();
            return new BillSection(section.Key, WorkSections[section.Key], items);
        }).ToList();
        return new Bill(sections, take.NotMeasured.ToList());
    }

    /// <summary>A rule's numbers padded, so 11.2 comes before 11.13.</summary>
    private static string RuleKey(string rule) => string.Join(".", rule.Split('.').Select(part => part.PadLeft(3, '0')));

    /// <summary>NRM2 3.2.1: a quantity to the nearest whole unit, one where it is less; tonnes to two places.</summary>
    public static double Rounded(double quantity, string unit) =>
        quantity <= 0 ? 0 : unit == "t" ? Math.Max(0.01, Math.Round(quantity, 2, MidpointRounding.AwayFromZero)) : Math.Max(1, Math.Round(quantity, MidpointRounding.AwayFromZero));

    /// <summary>NRM2 3.2.1: a dimension to the nearest 10 mm, 5 mm and over counted as 10.</summary>
    public static double Nearest10(double millimetres) => Math.Floor(millimetres / 10 + 0.5) * 10;

    /// <summary>A dimension measured from the model, as a description states it: to the nearest 10 mm.</summary>
    private static string Mm(double millimetres) => Nearest10(millimetres).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>A size as specified - a type's thickness, a door's width - stated as it is, not rounded: NRM2 rounds what is measured, not what is specified.</summary>
    private static string Size(double millimetres) => millimetres.ToString("0.#", CultureInfo.InvariantCulture);

    // ---- what a layer is ------------------------------------------------------------------------------

    private enum Stuff { Brick, Block, Stone, Concrete, Timber, Rafters, Board, Plaster, Screed, Insulation, Air, Sheathing, Cladding, Tiles, Sheet, Thatch, Glass, CeilingTile, Fill, Membrane, Other }

    private static Stuff StuffOf(string name)
    {
        bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        if (Has("Air Cavity")) return Stuff.Air;

        // What a ground floor is laid on (round 252): its hardcore or base course and blinding, and the membranes under it.
        if (Has("Hardcore") || Has("Granular Fill") || Has("Crushed Stone") || Has("Crushed Rock") || Has("Type 1") || Has("Sub-base") || Has("Blinding") || Has("Gravel Base") || Has("Base Course"))
            return Stuff.Fill;
        if (Has("DPM") || Has("Damp-proof Membrane") || Has("Damp Proof Membrane") || Has("Polythene") || Has("Polyethylene") || Has("Radon") || Has("Methane") || Has("Geotextile") || Has("Vapor Retarder"))
            return Stuff.Membrane;
        if (Has("Rafters")) return Stuff.Rafters;
        if (Has("Insulation") || Has("Mineral Wool") || Has("PIR")) return Stuff.Insulation;
        if (Has("Ceiling Tile")) return Stuff.CeilingTile;
        if (Has("Roof Slate") || Has("Roof Tile") || Has("Asphalt Shingles")) return Stuff.Tiles;
        if (Has("Thatch")) return Stuff.Thatch;
        if (Has("Standing Seam") || Has("Roof Panels")) return Stuff.Sheet;
        if (Has("Brick")) return Stuff.Brick;
        if (Has("Block") || Has("Aircrete")) return Stuff.Block;
        if (Has("Stone")) return Stuff.Stone;
        if (Has("Concrete")) return Stuff.Concrete;
        if (Has("Gypsum") || Has("Plasterboard")) return Stuff.Board;
        if (Has("Screed")) return Stuff.Screed;
        if (Has("Plaster") || Has("Stucco") || Has("Render")) return Stuff.Plaster;
        if (Has("Plywood") || Has("OSB") || Has("Sheathing")) return Stuff.Sheathing;
        if (Has("Cedar") || Has("Board and Batten") || Has("Shingles") || Has("Siding") || Has("Half-Timbering") || Has("Fibre Cement")) return Stuff.Cladding;
        if (Has("Timber") || Has("Softwood") || Has("Glulam")) return Stuff.Timber;
        if (Has("Glass")) return Stuff.Glass;
        return Stuff.Other;
    }

    private static bool Masonry(Stuff stuff) => stuff is Stuff.Brick or Stuff.Block or Stuff.Stone;

    private static string MasonryWord(Stuff stuff) => stuff switch { Stuff.Brick => "brickwork", Stuff.Block => "blockwork", _ => "natural stone" };

    private static int MasonryLevel(Stuff stuff) => stuff switch { Stuff.Brick => 1, Stuff.Block => 2, _ => 4 };

    /// <summary>NRM2 3.2.2's background, from what a wall is built of: masonry (concrete, block, brick, stone), timber (building boards too), metal.</summary>
    private static string Background(BimDocument document, Wall? wall)
    {
        if (wall is null || document.GetWallType(wall) is not { } type) return "masonry";
        var stuffs = type.Structure.Layers.Where(layer => layer.Function == Materials.LayerFunction.Structure)
            .Select(layer => StuffOf(document.FindMaterial(layer.MaterialId)?.Name ?? string.Empty)).ToList();
        return stuffs.Any(stuff => Masonry(stuff) || stuff == Stuff.Concrete) ? "masonry" : "timber";
    }

    /// <summary>The holes in a wall by their area, mm².</summary>
    private static IReadOnlyList<double> Holes(BimDocument document, Wall wall) =>
        WallOpenings.Of(document, wall).Select(opening => (opening, type: document.FindType<OpeningType>(opening.TypeId)))
            .Where(entry => entry.type is not null).Select(entry => entry.opening.WidthOf(entry.type) * entry.opening.HeightOf(entry.type)).ToList();

    private static double Net(double gross, IEnumerable<double> holes, double least) => Math.Max(0, gross - holes.Where(hole => hole > least).Sum());

    private static string Height1m(double millimetres)
    {
        var metres = (int)Math.Ceiling(millimetres / 1000 - 1e-9);
        return $"height {Math.Max(0, metres - 1)}-{Math.Max(1, metres)}m";
    }

    // ---- walls --------------------------------------------------------------------------------------

    private static void Walls(BimDocument document, Takeoff take)
    {
        foreach (var wall in Work<Wall>(document))
        {
            if (document.IsCurtainWall(wall))
            {
                var name = document.FindType<CurtainWallType>(wall.TypeId)?.Name ?? "Curtain wall";
                take.Add("21.1.1.3.2", $"Walls; curtain walling, {name}; over 600mm wide; vertical; external", "m2", wall.GetArea(document), wall.Id);
                continue;
            }

            if (document.GetWallType(wall) is not { } type)
            {
                take.NotMeasured.Add("Stacked walls: each part is not measured - give them single wall types to bill them");
                continue;
            }

            var gross = wall.GetArea(document);
            if (gross <= 0) continue;
            var holes = Holes(document, wall);
            var height = wall.GetHeight(document);
            var layers = type.Structure.Layers.Select(layer => (Layer: layer, Name: document.FindMaterial(layer.MaterialId)?.Name ?? "Material", Stuff: StuffOf(document.FindMaterial(layer.MaterialId)?.Name ?? string.Empty))).ToList();
            var skins = layers.Count(layer => Masonry(layer.Stuff));
            var structure = layers.Where(layer => layer.Layer.Function == Materials.LayerFunction.Structure).ToList();
            var framed = skins == 0 && structure.Count > 0 && structure.All(layer => layer.Stuff is Stuff.Air or Stuff.Insulation or Stuff.Board);
            var timberFramed = framed && (type.Name.Contains("Timber Frame", StringComparison.OrdinalIgnoreCase) || type.Name.Contains("Wood Frame", StringComparison.OrdinalIgnoreCase)
                || type.Name.Contains("2x", StringComparison.OrdinalIgnoreCase) || type.Name.Contains("Stud", StringComparison.OrdinalIgnoreCase));
            var outer = layers.FindIndex(layer => Masonry(layer.Stuff));
            var inner = layers.FindLastIndex(layer => Masonry(layer.Stuff));

            // A proprietary framed partition: the whole as one item (WS20 item 1), its boards, insulation and finish said with it.
            if (framed && !timberFramed)
            {
                var with = string.Join(", ", layers.Where(layer => layer.Stuff is Stuff.Insulation).Select(layer => $"{layer.Name} insulation").Concat(
                    layers.Where(layer => layer.Stuff == Stuff.Board).GroupBy(layer => (layer.Name, layer.Layer.Thickness)).Select(group => $"{group.Count()} x {Size(group.Key.Thickness)}mm {group.Key.Name}")));
                take.Add("20.1", $"Proprietary metal framed system to form walls; {Size(type.Width)}mm finished thickness; {Height1m(height)}; {with}", "m2", Net(gross, holes, 1e6), wall.Id);
                continue;
            }

            if (framed && WallFramings.Of(document, wall) is null)
                take.NotMeasured.Add($"{type.Name}: its studs are not modelled - put Wall Framing on the walls to measure them as partition and wall members (16.1.1.7)");

            // CLT walls: engineered or prefabricated members, wall panels, by number - panels a panel wide standing along it, the last cut - each size its
            // own item, its lay-up and lamellas said, one over 6 m long so said (16.2.1.4, round 240).
            var panelled = Clts.In(document, type.Structure);
            if (panelled is { } clt)
            {
                var panel = clt.Panel;
                var tall = height > 6000 ? "; length > 6m in one continuous length" : string.Empty;
                foreach (var group in Clts.WallPanels(wall.Length, panel).GroupBy(width => Math.Round(width)))
                    take.Add("16.2.1.4", $"Engineered or prefabricated members; wall panels, {Size(group.Key)} x {Size(Math.Round(height))}mm, {Size(panel.Thickness)}mm cross laminated timber in {panel.Lamellas.Count} layers {panel.LayUp}mm of {panel.Grade} lamellas{tall}",
                        "nr", group.Count(), wall.Id);
            }

            for (var i = 0; i < layers.Count; i++)
            {
                var (layer, name, stuff) = layers[i];
                var t = layer.Thickness;
                if (panelled is { } ownPanels && ReferenceEquals(layer, ownPanels.Layer)) continue;
                switch (stuff)
                {
                    case Stuff.Brick or Stuff.Block or Stuff.Stone:
                        take.Add($"14.1.{MasonryLevel(stuff)}{(skins > 1 ? ".1" : string.Empty)}",
                            $"Walls, {Size(t)}mm thick; {MasonryWord(stuff)} in {name}{(skins > 1 ? "; skins of hollow walls" : string.Empty)}", "m2", Net(gross, holes, 0.5e6), wall.Id);
                        break;
                    case Stuff.Air or Stuff.Insulation when i > outer && i < inner:
                        // The cavity between two skins: formed once, its whole width; its insulation as it is.
                        if (layers.FindIndex(outer + 1, each => each.Stuff is Stuff.Air or Stuff.Insulation) == i)
                        {
                            var width = layers.Skip(outer + 1).Take(inner - outer - 1).Where(each => each.Stuff is Stuff.Air or Stuff.Insulation).Sum(each => each.Layer.Thickness);
                            take.Add("14.14.1", $"Forming cavity; {Size(width)}mm wide; with wall ties", "m2", Net(gross, holes, 0.5e6), wall.Id);
                        }
                        if (stuff == Stuff.Insulation)
                            take.Add("14.15.1", $"Cavity insulation; {name}, {Size(t)}mm thick", "m2", Net(gross, holes, 0.5e6), wall.Id);
                        break;
                    case Stuff.Insulation:
                        take.Add(framed ? "31.3.1.3.2" : "31.1.1.1.2", framed
                            ? $"Quilts, {Size(t)}mm thick; {name}; laid between partition framing; vertical"
                            : $"Boards, {Size(t)}mm thick; {name}; plain areas; vertical", "m2", Net(gross, holes, 1e6), wall.Id);
                        break;
                    case Stuff.Concrete:
                    {
                        var thick = t <= 300 ? "1" : "2";
                        var reinforced = Concrete(document, wall);
                        var voids = holes.Where(hole => hole * t > 0.05e9).Sum() * t;
                        take.Add($"11.5.{thick}.1", $"{reinforced} in-situ concrete; vertical work, {(t <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (walls)", "m3", Math.Max(0, gross * t - voids), wall.Id);
                        take.Add("11.23.1", "Formwork; faces of walls and other vertical work; plain formwork; vertical", "m2", 2 * Net(gross, holes, 5e6), wall.Id);
                        break;
                    }
                    case Stuff.Plaster:
                        take.Add("28.7.2", $"Finish to walls; {name}, {Size(t)}mm overall thickness; over 600mm wide; to {(i < outer || (outer < 0 && layer.Function == Materials.LayerFunction.Finish1) ? "external" : "internal")} face", "m2", Net(gross, holes, 1e6), wall.Id);
                        break;
                    case Stuff.Board:
                        take.Add("20.11.1", $"Proprietary linings to walls; {name}, {Size(t)}mm; over 300mm wide on face; nature of base: {(framed ? "timber framing" : panelled is not null ? "cross laminated timber panels" : "masonry")}", "m2", Net(gross, holes, 1e6), wall.Id);
                        break;
                    case Stuff.Sheathing:
                        take.Add("16.4.2.3", $"Sheathing; {name}, {Size(t)}mm finished thickness; over 600mm wide; vertical", "m2", Net(gross, holes, 1e6), wall.Id);
                        break;
                    case Stuff.Cladding:
                        take.Add("21.1.1.3.2", $"Walls; {name}, {Size(t)}mm; over 600mm wide; vertical; external", "m2", Net(gross, holes, 1e6), wall.Id);
                        break;
                    case Stuff.Timber when !framed:
                        take.NotMeasured.Add($"{type.Name}: solid timber walling has no NRM2 rule of its own - measure it as described");
                        break;
                }
            }

            // Its studs, plates and noggings where they are drawn: partition and wall members by their nominal size (16.1).
            if (WallFramings.Of(document, wall) is { } framing)
            {
                var section = framing.SectionSize;
                var length = WallFramings.Layout(document, framing).Sum(member => Math.Max(member.To - member.From, member.Top - member.Bottom));
                take.Add("16.1.1.7", $"Primary or structural timbers; {Size(section.Thickness)} x {Size(section.Depth)}mm nominal; partition and wall members", "m", length, wall.Id);
            }
        }
    }

    // ---- floors, roofs, ceilings ----------------------------------------------------------------------

    private static double PropBand(double height) => height <= 3000 ? 1 : height <= 4500 ? 2 : 3;

    private static void Floors(BimDocument document, Takeoff take)
    {
        var lowest = document.Levels.OrderBy(level => level.Elevation).FirstOrDefault();
        foreach (var floor in Work<Floor>(document))
        {
            if (document.FindType<SlabType>(floor.TypeId) is not { } type) continue;
            var gross = Polygon2D.Area(floor.Boundary);
            var net = Math.Min(gross, Shafts.NetArea(document, floor));
            var level = document.FindLevel(floor.LevelId);
            var onGround = level is not null && lowest is not null && level.Id == lowest.Id;
            var below = level is null ? null : document.Levels.Where(each => each.Elevation < level.Elevation - 1).OrderByDescending(each => each.Elevation).FirstOrDefault();

            // A profiled deck, its sheet the slab's permanent formwork: measured as structural metalwork, 15.8 - the area of concrete cast on it, by the
            // height of its underside over the floor under it in 5 m bands - with edge trims round it, 15.9.1.1; its concrete net, the ribs' with it (round 238).
            var decked = Decks.In(document, type.Structure);
            var filled = decked is { } found ? Decks.FillOf(type.Structure, found.Index) : null;
            if (decked is { } deck)
            {
                var high = below is not null && level is not null ? level.Elevation - type.Thickness - below.Elevation : 0;
                var band = Math.Max(1, (int)Math.Ceiling(high / 5000 - 1e-9));
                var heights = band == 1 ? "height not exceeding 5m" : $"height exceeding {(band - 1) * 5}m but not exceeding {band * 5}m";
                take.Add($"15.8.{band}", $"Profiled metal decking; {deck.Deck.Name}, {deck.Deck.Thickness.ToString("0.0#", CultureInfo.InvariantCulture)}mm galvanised steel, {Size(deck.Deck.Depth)}mm deep ribs at {deck.Deck.Pitch.ToString("0.#", CultureInfo.InvariantCulture)}mm; {heights}",
                    "m2", Net(gross, new[] { gross - net }, 5e6), floor.Id);
                take.Add("15.9.1.1", $"Extra over profiled metal decking for edge trims; {Size(type.Thickness)}mm girth to the slab's edge; straight", "m", floor.Perimeter, floor.Id);
            }

            // Hollowcore units: precast concrete goods, 13.1.3.1.2, stating their thickness, their strands as their reinforcement and their span - or under a
            // structural topping cast on them, composite concrete work, 12.1.3.1.1, the two at their combined thickness, the topping not measured again;
            // voids of 1 m² or less not deducted (round 239).
            var laid = Hollowcores.In(document, type.Structure);
            var topped = laid is { } placed ? Hollowcores.ToppingOf(document, type.Structure, placed.Index) : null;
            if (laid is { } units)
            {
                var unit = units.Unit;
                var strands = $"{unit.Strands} nr {unit.StrandDiameter.ToString("0.0", CultureInfo.InvariantCulture)}mm pre-tensioned strands a unit";
                var longest = Hollowcores.Planks(floor, unit).SelectMany(plank => plank.Stretches).Select(each => each.To - each.From).DefaultIfEmpty(0).Max();
                var area = Net(gross, new[] { gross - net }, 1e6);
                if (topped is { } topping)
                    take.Add("12.1.3.1.1", $"Composite concrete work; prestressed hollowcore floor units, {Size(unit.Width)}mm wide, with an in-situ concrete structural topping; {Size(unit.Depth)}mm units and {Size(topping.Thickness)}mm topping, {Size(unit.Depth + topping.Thickness)}mm combined thickness; horizontal; reinforcement: {strands}",
                        "m2", area, floor.Id);
                else
                    take.Add("13.1.3.1.2", $"Precast concrete goods; prestressed hollowcore floor units, {Size(unit.Depth)}mm thick, {Size(unit.Width)}mm wide; reinforcement: {strands}; span {(longest / 1000).ToString("0.00", CultureInfo.InvariantCulture)}m",
                        "m2", area, floor.Id);
            }

            // CLT panels: NRM2's engineered or prefabricated members have no floor panels, so decking over 600 mm wide, its thickness, lay-up and
            // lamellas said, 16.4.2.1; voids of 1 m² or less not deducted (round 240).
            var panelled = Clts.In(document, type.Structure);
            if (panelled is { } clt)
            {
                var panel = clt.Panel;
                take.Add("16.4.2.1", $"Decking; cross laminated timber floor panels, {Size(panel.Thickness)}mm finished thickness, {panel.Lamellas.Count} layers {panel.LayUp}mm of {panel.Grade} lamellas, panels {Size(panel.Width)}mm wide; over 600mm wide; horizontal",
                    "m2", Net(gross, new[] { gross - net }, 1e6), floor.Id);
            }

            // Framed in timber: its joists are measured as they are laid out, below, and here what is laid between them (round 251).
            var framing = SlabFramings.Of(document, floor);
            var framed = framing is null ? null : SlabFramings.LayerOf(document, type)?.Layer;
            foreach (var layer in type.Structure.Layers)
            {
                var name = document.FindMaterial(layer.MaterialId)?.Name ?? "Material";
                var t = layer.Thickness;
                if (framing is not null && ReferenceEquals(layer, framed))
                {
                    if (SlabFramings.IsFilled(document, layer))
                        Between(take, name, t, framing, "joists", "horizontal", Net(gross, new[] { gross - net }, 1e6) - SlabFramings.FaceOf(document, framing), floor.Id);
                    continue;
                }

                if (decked is { } own && ReferenceEquals(layer, own.Layer)) continue;
                if (laid is { } ownUnits && (ReferenceEquals(layer, ownUnits.Layer) || ReferenceEquals(layer, topped))) continue;
                if (onGround && Laid(take, layer, name, net, floor.Id)) continue;
                if (panelled is { } ownPanels && ReferenceEquals(layer, ownPanels.Layer)) continue;
                switch (StuffOf(name))
                {
                    case Stuff.Concrete when decked is { } onDeck && ReferenceEquals(layer, filled):
                        var overall = t + onDeck.Deck.Depth;
                        take.Add($"11.2.{(overall <= 300 ? 1 : 2)}.2", $"{Concrete(document, floor)} in-situ concrete; horizontal work, {(overall <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (slabs); laid on profiled metal decking, {Size(overall)}mm overall",
                            "m3", net * Decks.Held(document, type.Structure, layer), floor.Id);
                        break;
                    case Stuff.Concrete:
                        var reinforced = Concrete(document, floor);
                        take.Add($"11.2.{(t <= 300 ? 1 : 2)}.2{(onGround ? ".1" : string.Empty)}",
                            $"{reinforced} in-situ concrete; horizontal work, {(t <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (slabs){(onGround ? "; poured on or against earth or unblinded hardcore" : string.Empty)}", "m3", net * t, floor.Id);
                        take.Add("11.15.1", $"Formwork; edges of horizontal work; plain formwork; ≤ 500mm high, {Size(type.Thickness)}mm wide", "m", floor.Perimeter, floor.Id);
                        if (!onGround && below is not null && level is not null)
                        {
                            var prop = level.Elevation - type.Thickness - below.Elevation;
                            take.Add($"11.16.{(t <= 300 ? 1 : t <= 450 ? 2 : 3)}.{PropBand(prop)}",
                                $"Formwork; soffits of horizontal work; plain formwork; for concrete {(t <= 300 ? "≤ 300mm" : t <= 450 ? "300 to 450mm" : "> 450mm")} thick; propping {(prop <= 3000 ? "≤ 3m" : prop <= 4500 ? "over 3m but not exceeding 4.5m" : "over 4.5m")} high",
                                "m2", Net(gross, new[] { gross - net }, 5e6), floor.Id);
                        }
                        break;
                    case Stuff.Screed or Stuff.Plaster when layer.Function == Materials.LayerFunction.Finish1:
                        take.Add("28.1.2.1", $"Screeds, beds and toppings, {Size(t)}mm thick, one coat; {name}; over 600mm wide; level and to falls only ≤ 15° from horizontal", "m2", Net(gross, new[] { gross - net }, 1e6), floor.Id);
                        break;
                    case Stuff.Insulation:
                        take.Add("31.1.1.1.1", $"Boards, {Size(t)}mm thick; {name}; plain areas; horizontal", "m2", Net(gross, new[] { gross - net }, 1e6), floor.Id);
                        break;
                    case Stuff.Sheathing or Stuff.Board when layer.Function == Materials.LayerFunction.Finish1:
                        take.Add("16.4.2.1", $"Flooring; {name}, {Size(t)}mm finished thickness; over 600mm wide; horizontal", "m2", Net(gross, new[] { gross - net }, 1e6), floor.Id);
                        break;
                    case Stuff.Board:
                        take.Add("20.13.1", $"Proprietary linings to ceilings; {name}, {Size(t)}mm; over 300mm wide on face", "m2", Net(gross, new[] { gross - net }, 1e6), floor.Id);
                        break;
                    case Stuff.Air when layer.Function == Materials.LayerFunction.Structure:
                        if (!document.All<BeamSystem>().Any(system => system.LevelId == floor.LevelId))
                            take.NotMeasured.Add($"{type.Name}: its joists are not modelled - select the floor and Frame Floor, or lay them out with Beam System, to measure them as floor joists (16.1.1.4)");
                        break;
                }
            }
        }

        // Joist layouts: each joist and trimmer as a floor joist by its nominal size.
        foreach (var system in Work<BeamSystem>(document))
            foreach (var joist in BeamSystems.Members(document, system))
            {
                var joistType = Beams.TypeOf(document, joist);
                take.Add("16.1.1.4", $"Primary or structural timbers; {Size(joistType.Width)} x {Size(joistType.Depth)}mm nominal; roof and floor joists", "m", joist.Length, system.Id);
            }

        foreach (var framing in Work<SlabFraming>(document)) Frame(document, framing, take);
    }

    /// <summary>
    /// A floor's or roof's timber frame (round 251): each timber by its nominal size under what it is - rafters and associated roof timbers, a
    /// purlin, a wall plate, a roof or floor joist, strutting measured through the joists it stiffens - one over 6 m long in one piece so said.
    /// </summary>
    private static void Frame(BimDocument document, SlabFraming framing, Takeoff take)
    {
        var pitched = SlabFramings.Host(document, framing) is Roof roof && SlabFramings.IsPitched(document, roof);
        foreach (var member in SlabFramings.Layout(document, framing))
        {
            var (rule, what) = member.Role switch
            {
                FrameRole.Purlin => ("16.1.1.2", "purlins"),
                FrameRole.WallPlate => ("16.1.1.3", "wall plates"),
                FrameRole.Strutting => ("16.1.1.8", "strutting"),
                FrameRole.CeilingJoist or FrameRole.Joist or FrameRole.RimJoist => ("16.1.1.4", "roof and floor joists"),
                _ => pitched ? ("16.1.1.1", "rafters and associated roof timbers") : ("16.1.1.4", "roof and floor joists")
            };
            var length = member.Role == FrameRole.Strutting ? member.Length + framing.SectionSize.Thickness : member.Length;
            take.Add(rule, $"Primary or structural timbers; {Size(member.Section.Thickness)} x {Size(member.Section.Depth)}mm nominal; {what}{(member.Length > 6000 ? "; length > 6m in one continuous length" : string.Empty)}",
                "m", length, framing.Id);
        }
    }

    /// <summary>Insulation laid between a frame's timbers: the area it covers, theirs taken off, their centres stated (31.1.1.3).</summary>
    private static void Between(Takeoff take, string name, double thickness, SlabFraming framing, string members, string way, double area, Guid id)
    {
        var quilt = name.Contains("Wool", StringComparison.OrdinalIgnoreCase) || name.Contains("Batt", StringComparison.OrdinalIgnoreCase) || name.Contains("Quilt", StringComparison.OrdinalIgnoreCase);
        take.Add($"31.{(quilt ? 3 : 1)}.1.3.{(way == "sloping" ? 3 : 1)}", $"{(quilt ? "Quilts" : "Boards")}, {Size(thickness)}mm thick; {name}; laid between {members} at {Size(framing.Spacing)}mm centres; {way}", "m2", Math.Max(0, area), id);
    }

    private static double Pitch(Roof roof) =>
        roof.Form == RoofForm.Flat ? 0 : roof.Edges.Where(edge => edge.DefinesSlope).Select(edge => edge.SlopeDegrees).DefaultIfEmpty(0).Max();

    private static void Roofs(BimDocument document, Takeoff take)
    {
        foreach (var roof in Work<Roof>(document))
        {
            if (document.FindType<SlabType>(roof.TypeId) is not { } type) continue;
            var gross = roof.SlopingArea(document);
            var windows = document.All<RoofWindow>().Where(window => window.RoofId == roof.Id).Select(window =>
            {
                var windowType = document.FindType<RoofWindowType>(window.TypeId);
                return (window.Width ?? windowType?.Width ?? 0) * (window.Height ?? windowType?.Height ?? 0);
            }).ToList();
            var pitch = Pitch(roof);
            var sloping = pitch > 15;

            // Framed in timber: its timbers are measured with the floors' (round 251), and here what is laid between them.
            var framing = SlabFramings.Of(document, roof);
            var framed = framing is null ? null : SlabFramings.LayerOf(document, type)?.Layer;
            foreach (var layer in type.Structure.Layers)
            {
                var name = document.FindMaterial(layer.MaterialId)?.Name ?? "Material";
                var t = layer.Thickness;
                if (framing is not null && ReferenceEquals(layer, framed))
                {
                    if (SlabFramings.IsFilled(document, layer))
                        Between(take, name, t, framing, pitch > 0 ? "rafters" : "joists", sloping ? "sloping" : "horizontal", Net(gross, windows, 1e6) - SlabFramings.FaceOf(document, framing), roof.Id);
                    continue;
                }

                switch (StuffOf(name))
                {
                    case Stuff.Tiles or Stuff.Thatch:
                        take.Add("18.1.1.1", $"Roof coverings; {name}; pitch {pitch:0}°; with underlays and battens", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Sheet:
                        take.Add("17.1.2.1", $"Coverings over 500mm wide; {name}; sloping, pitch {pitch:0}°; with underlays", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Concrete:
                        take.Add($"11.{(sloping ? 4 : 2)}.{(t <= 300 ? 1 : 2)}.2", $"{Concrete(document, roof)} in-situ concrete; {(sloping ? "sloping work > 15°" : "horizontal work")}, {(t <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (roof slabs)", "m3", gross * t, roof.Id);
                        break;
                    case Stuff.Plaster or Stuff.Screed when layer.Function == Materials.LayerFunction.Finish1:
                        take.Add("28.6.2.1", $"Finish to roofs; {name}, {Size(t)}mm overall thickness; over 600mm wide; level and to falls only ≤ 15° from horizontal", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Insulation:
                        take.Add($"31.1.1.1.{(sloping ? 3 : 1)}", $"Boards, {Size(t)}mm thick; {name}; plain areas; {(sloping ? "sloping" : "horizontal")}", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Sheathing:
                        take.Add("16.4.2.2", $"Sarking; {name}, {Size(t)}mm finished thickness; over 600mm wide; sloping", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Board:
                        take.Add("20.13.1.6", $"Proprietary linings to ceilings; {name}, {Size(t)}mm; over 300mm wide on face; sloping", "m2", Net(gross, windows, 1e6), roof.Id);
                        break;
                    case Stuff.Timber or Stuff.Rafters:
                        take.NotMeasured.Add($"{type.Name}: its rafters are drawn as a layer, not laid out - select the roof and Frame Roof to measure them as rafters (16.1.1.1){(StuffOf(name) == Stuff.Rafters ? " and the insulation between them (31.1.1.3.3)" : string.Empty)}");
                        break;
                    case Stuff.Glass:
                        take.NotMeasured.Add($"{type.Name}: sloped glazing - measure it as patent glazing in cladding and covering (WS21)");
                        break;
                }
            }
        }
    }

    private static void Ceilings(BimDocument document, Takeoff take)
    {
        foreach (var ceiling in Work<Ceiling>(document))
        {
            if (document.FindType<SlabType>(ceiling.TypeId) is not { } type) continue;
            var area = Math.Max(0, ceiling.Area);
            var level = document.FindLevel(ceiling.LevelId);
            var above = level is null ? null : document.Levels.Where(each => each.Elevation > level.Elevation + 1).OrderBy(each => each.Elevation).FirstOrDefault();
            foreach (var layer in type.Structure.Layers)
            {
                var name = document.FindMaterial(layer.MaterialId)?.Name ?? "Material";
                switch (StuffOf(name))
                {
                    case Stuff.CeilingTile:
                    {
                        // Its depth of suspension: from the ceiling up to the next storey's level, the floor over it taken out where the type is known.
                        var depth = above is null || level is null ? 0 : above.Elevation - level.Elevation - ceiling.HeightOffset
                            - (document.All<Floor>().Where(floor => floor.LevelId == above.Id).Select(floor => document.FindType<SlabType>(floor.TypeId)?.Thickness ?? 0).DefaultIfEmpty(0).Max());
                        var band = depth <= 150 ? "≤ 150mm" : depth <= 500 ? "150-500mm" : $"{500 * Math.Floor((depth - 1) / 500)}-{500 * Math.Ceiling(depth / 500)}mm";
                        take.Add($"30.1.{(depth <= 150 ? 1 : depth <= 500 ? 2 : 3)}.1", $"Ceilings; depth of suspension {band}; {name}, {Size(layer.Thickness)}mm lining", "m2", area, ceiling.Id);
                        break;
                    }
                    case Stuff.Board:
                        take.Add("20.13.1", $"Proprietary linings to ceilings; {name}, {Size(layer.Thickness)}mm; over 300mm wide on face", "m2", area, ceiling.Id);
                        break;
                    case Stuff.Insulation:
                        take.Add("31.3.1.3.1", $"Quilts, {Size(layer.Thickness)}mm thick; {name}; laid between joists; horizontal", "m2", area, ceiling.Id);
                        break;
                    default:
                        take.NotMeasured.Add($"{type.Name}: {name} - not a lining NRM2 measures as a ceiling; measure it as described");
                        break;
                }
            }
        }
    }

    // ---- windows, doors, stairs ------------------------------------------------------------------------

    private static void Openings(BimDocument document, Takeoff take)
    {
        foreach (var opening in Work<Opening>(document).Where(each => each.Category is BuiltInCategory.Doors or BuiltInCategory.Windows))
        {
            if (document.FindType<OpeningType>(opening.TypeId) is not { } type) continue;
            var size = $"{Size(opening.WidthOf(type))} x {Size(opening.HeightOf(type))}mm";
            var wall = document.Find<Wall>(opening.HostWallId);
            if (opening.Category == BuiltInCategory.Doors)
            {
                var fire = FireRatings.IsNotRated(type.FireRating) || string.IsNullOrWhiteSpace(type.FireRating) ? string.Empty : $"; fire stops, {type.FireRating}";
                take.Add("24.1.1.1", $"Door sets; {type.Name}; structural opening {size}; background: {Background(document, wall)}{fire}", "nr", 1, opening.Id);
            }
            else
                take.Add("23.1.1", $"Windows and window frames; {type.Name}; {size}; factory glazed", "nr", 1, opening.Id);
        }

        foreach (var window in Work<RoofWindow>(document))
        {
            var type = document.FindType<RoofWindowType>(window.TypeId);
            take.Add("23.1.1", $"Windows and window frames; roof window, {type?.Name ?? "roof window"}; {Size(window.Width ?? type?.Width ?? 0)} x {Size(window.Height ?? type?.Height ?? 0)}mm; factory glazed", "nr", 1, window.Id);
        }
    }

    private static void Stairs(BimDocument document, Takeoff take)
    {
        foreach (var stair in Work<Stair>(document))
        {
            var type = document.FindType<StairType>(stair.TypeId);
            var layout = Architecture.Stairs.Layout(document, stair);
            if (type?.Construction == StairConstruction.Concrete)
            {
                var volume = BaseQuantities.Volume(StairModel.Meshes(document, stair));
                take.Add("11.4.1.3", "Reinforced in-situ concrete; sloping work > 15°, ≤ 300mm thick; in staircases", "m3", volume, stair.Id);
                take.Add("11.18.1.1", "Formwork; soffits of sloping work; plain formwork; for concrete ≤ 300mm thick; propping ≤ 3m high", "m2",
                    layout.Width * Math.Sqrt(Math.Pow(layout.Going * Math.Max(0, layout.Risers - 1), 2) + Math.Pow(layout.Top - layout.Bottom, 2)), stair.Id);
            }
            else
                take.Add("25.1.1", $"Staircase, {type?.Name ?? "staircase"}; {Size(layout.Width)}mm wide, {layout.Risers} risers of {layout.Rise:0}mm, rising {Mm(layout.Top - layout.Bottom)}mm; with its balustrades", "nr", 1, stair.Id);
        }

        // Balustrades - not fences, which are fencing (WS36, round 261).
        foreach (var railing in Work<Railing>(document))
        {
            var type = document.FindType<RailingType>(railing.TypeId);
            if (type?.Use == RailingUse.Fence) continue;
            take.Add("25.7.1", $"Balustrades; {type?.Name ?? "balustrade"}, {Size(type?.Height ?? 1100)}mm high", "m", Railings.Length(railing), railing.Id);
        }
    }

    // ---- frames and foundations -------------------------------------------------------------------------

    /// <summary>Structural steelwork's bands (WS15 item 1): its length, 1 m and 9 m; its weight a metre, 25, 50, 100, then each 50 kg/m.</summary>
    private static (string Rule, string Said) SteelBands(double length, double kilogramsPerMetre, int use, string useSaid)
    {
        var (lengthLevel, lengthSaid) = length <= 1000 ? (1, "lengths not exceeding 1m") : length <= 9000 ? (2, "lengths over 1m but not exceeding 9m") : (3, "lengths exceeding 9m");
        int weightLevel;
        string weightSaid;
        if (kilogramsPerMetre <= 25) (weightLevel, weightSaid) = (1, "weight ≤ 25kg/m");
        else if (kilogramsPerMetre <= 50) (weightLevel, weightSaid) = (2, "weight 25-50kg/m");
        else if (kilogramsPerMetre <= 100) (weightLevel, weightSaid) = (3, "weight 50-100kg/m");
        else
        {
            var top = 100 + 50 * Math.Ceiling((kilogramsPerMetre - 100) / 50);
            (weightLevel, weightSaid) = (4, $"weight {top - 50:0}-{top:0}kg/m");
        }

        return ($"{lengthLevel}.{weightLevel}.{use}", $"{lengthSaid}; {weightSaid}; {useSaid}");
    }

    private static void Members(BimDocument document, Takeoff take)
    {
        foreach (var column in Work<Column>(document))
        {
            if (document.FindType<ColumnType>(column.TypeId) is not { Structural: true } type) continue;
            var length = Math.Max(0, column.GetHeight(document));
            switch (type.StructuralMaterial)
            {
                case BeamMaterial.Steel:
                {
                    var mass = type.SectionArea / 1e6 * BeamType.Density(BeamMaterial.Steel);
                    var (rule, said) = SteelBands(length, mass, 1, "columns");
                    take.Add($"15.1.{rule}", $"Framed members, framing and fabrication; {said}", "t", mass * length / 1000, column.Id);
                    take.Add("15.2", "Framed members, permanent erection on site", "t", mass * length / 1000, column.Id);
                    break;
                }
                case BeamMaterial.Concrete:
                {
                    var t = Math.Min(type.Width, type.Depth);
                    take.Add($"11.5.{(t <= 300 ? 1 : 2)}.1", $"{Concrete(document, column)} in-situ concrete; vertical work, {(t <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (columns)", "m3", type.SectionArea * length, column.Id);
                    var girth = type.Profile is { } profile ? Polygon2D.Perimeter(profile.Outer) : 2 * (type.Width + type.Depth);
                    take.Add("11.22.1", $"Formwork; sides of isolated columns; plain formwork; regular, {type.Shape.ToString().ToLowerInvariant()}", "m2", girth * length, column.Id);
                    break;
                }
                case BeamMaterial.Glulam:
                    take.Add("16.2.1.7", $"Engineered or prefabricated members; posts or columns, {Size(type.Width)} x {Size(type.Depth)}mm, {Mm(length)}mm long; glulam", "nr", 1, column.Id);
                    break;
                default:
                    take.Add("16.1.1.6", $"Primary or structural timbers; {Size(type.Width)} x {Size(type.Depth)}mm nominal; posts or columns", "m", length, column.Id);
                    break;
            }
        }

        foreach (var beam in Work<Beam>(document))
        {
            var type = Beams.TypeOf(document, beam);
            var rise = Beams.Top(document, beam, 1) - Beams.Top(document, beam, 0);
            var length = Math.Sqrt(beam.Length * beam.Length + rise * rise);
            switch (type.Material)
            {
                case BeamMaterial.Steel:
                {
                    // NRM2 Table 15.1's third level: 2 for beams, 4 for bracings (3 is rafters).
                    var (rule, said) = beam.Usage == BeamUsage.Brace ? SteelBands(length, type.MassPerMetre, 4, "bracings") : SteelBands(length, type.MassPerMetre, 2, "beams");
                    take.Add($"15.1.{rule}", $"Framed members, framing and fabrication; {said}", "t", type.MassPerMetre * length / 1000, beam.Id);
                    take.Add("15.2", "Framed members, permanent erection on site", "t", type.MassPerMetre * length / 1000, beam.Id);
                    break;
                }
                case BeamMaterial.Concrete:
                    take.Add($"11.2.{(type.Depth <= 300 ? 1 : 2)}.2", $"{Concrete(document, beam)} in-situ concrete; horizontal work, {(type.Depth <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures (beams)", "m3", type.SectionArea * length, beam.Id);
                    take.Add("11.19.1", "Formwork; sides and soffits of isolated beams; plain formwork; regular, rectangular", "m2", (2 * type.Depth + type.Width) * length, beam.Id);
                    break;
                case BeamMaterial.Glulam:
                    take.Add("16.2.1.5", $"Engineered or prefabricated members; beams, {Size(type.Width)} x {Size(type.Depth)}mm, {Mm(length)}mm long; glulam", "nr", 1, beam.Id);
                    break;
                default:
                    take.Add("16.1.1.5", $"Primary or structural timbers; {Size(type.Width)} x {Size(type.Depth)}mm nominal; beams", "m", length, beam.Id);
                    break;
            }
        }

        // A steel truss is billed member by member as framed members, trusses (15.1's third level 7), each at its length as built
        // and its own weight a metre, the erection with them; a timber one is an engineered or prefabricated member, by number
        // (16.2: 1 roof trusses, a pitched one; 3 trusses), its webs, gussets and plates deemed included (WS16 coverage rule 7).
        foreach (var truss in Work<Truss>(document))
        {
            var type = Trusses.TypeOf(document, truss);
            if (Trusses.MemberType(document, type, TrussRole.BottomChord).Material == BeamMaterial.Steel)
            {
                foreach (var member in Trusses.Built(document, truss))
                {
                    var length = AnalyticalModel.Distance(member.From, member.To);
                    var (rule, said) = SteelBands(length, member.Type.MassPerMetre, 7, "trusses");
                    take.Add($"15.1.{rule}", $"Framed members, framing and fabrication; {said}", "t", member.Type.MassPerMetre * length / 1000, truss.Id);
                    take.Add("15.2", "Framed members, permanent erection on site", "t", member.Type.MassPerMetre * length / 1000, truss.Id);
                }
            }
            else
            {
                var (rule, what) = type.IsPitched ? ("16.2.1.1", "roof trusses") : ("16.2.1.3", "trusses");
                take.Add(rule, $"Engineered or prefabricated members; {what}, {type.Name}, {Mm(truss.Length)}mm span x {Mm(Trusses.OverallHeight(document, truss))}mm high", "nr", 1, truss.Id);
            }
        }
    }

    private static void Foundations(BimDocument document, Takeoff take)
    {
        void Pour(Element footing, double thickness, double volume, string what) =>
            take.Add($"11.2.{(thickness <= 300 ? 1 : 2)}.2.1", $"{Concrete(document, footing)} in-situ concrete; horizontal work, {(thickness <= 300 ? "≤ 300mm" : "> 300mm")} thick; in structures ({what}); poured on or against earth or unblinded hardcore", "m3", volume, footing.Id);

        foreach (var footing in Work<PadFooting>(document).Cast<Element>().Concat(Work<WallFooting>(document)))
        {
            var set = BaseQuantities.Footing(document, footing);
            Pour(footing, Value(set, "Height"), Value(set, "NetVolume"), footing is PadFooting ? "pad foundations" : "strip foundations");
        }

        foreach (var beam in Work<GroundBeam>(document))
        {
            var set = BaseQuantities.Footing(document, beam);
            Pour(beam, beam.Depth, Value(set, "NetVolume"), "ground beams");
            take.Add(beam.Depth <= 500 ? "11.14.1" : "11.14.2", beam.Depth <= 500
                ? $"Formwork; sides of foundations and bases; plain formwork; ≤ 500mm high, {Size(beam.Depth)}mm wide"
                : "Formwork; sides of foundations and bases; plain formwork; > 500mm high", beam.Depth <= 500 ? "m" : "m2",
                beam.Depth <= 500 ? 2 * Value(set, "Length") : 2 * Value(set, "Length") * beam.Depth, beam.Id);
        }

        foreach (var raft in Work<RaftFoundation>(document))
        {
            var set = BaseQuantities.Raft(document, raft);
            Pour(raft, raft.Thickness, Value(set, "NetVolume"), "raft");
            take.Add("11.15.1", $"Formwork; edges of horizontal work; plain formwork; ≤ 500mm high, {Size(raft.Thickness)}mm wide", "m", Polygon2D.Perimeter(raft.Outline), raft.Id);
        }

        // Bored piles (WS7 item 2): their total concreted length, each group by diameter with its number and longest.
        foreach (var group in Work<Pile>(document).GroupBy(pile => Nearest10(pile.Diameter)))
            foreach (var pile in group)
                take.Add("7.2.2", $"Bored piles; {group.Key:0}mm diameter; total number {group.Count()}; maximum length {Mm(group.Max(each => each.Length))}mm", "m", pile.Length, pile.Id);
    }

    /// <summary>
    /// What a floor on the ground is laid on, as work section 5 has it (round 252): its hardcore, base course or blinding as imported filling under
    /// it (5.12) - a blinding bed to 50 thick, beds over that to 500, beds thicker - level; its damp-proof membrane (5.16), radon (5.14) or methane
    /// barrier (5.15) or geotextile (5.13), over 500 wide, horizontal. A membrane layer of no other name is taken to be its damp-proof membrane.
    /// </summary>
    private static bool Laid(Takeoff take, Materials.MaterialLayer layer, string name, double area, Guid floor)
    {
        var stuff = StuffOf(name);
        if (stuff == Stuff.Fill)
        {
            var t = layer.Thickness;
            var (rule, bed) = t <= 50 ? ("5.12.1.1.1", "blinding bed not exceeding 50mm thick") : t <= 500 ? ("5.12.2.1.1", "beds and voids over 50mm but not exceeding 500mm thick") : ("5.12.3.1.1", "beds and voids exceeding 500mm thick");
            take.Add(rule, $"Imported filling; {bed}, {Size(t)}mm finished thickness; level; {name}, under ground floor slabs", "m3", area * t, floor);
            return true;
        }

        if (stuff != Stuff.Membrane && !(stuff == Stuff.Other && layer.Function == Materials.LayerFunction.Membrane)) return false;
        bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        var (item, what) = Has("Radon") ? ("5.14.2.1", "Radon barrier") : Has("Methane") ? ("5.15.2.1", "Methane barrier") : Has("Geotextile") ? ("5.13.2.1", "Geotextile fabric") : ("5.16.2.1", "Damp-proof membrane");
        take.Add(item, $"{what}; over 500mm wide, {name}{(layer.Thickness > 0 ? $", {Size(layer.Thickness)}mm" : string.Empty)}; horizontal", "m2", area, floor);
        return true;
    }

    /// <summary>NRM2 5.6's third level: the obstructions in the ground a dig meets, stated - "; obstructions in the ground: existing manhole".</summary>
    private static string Obstructed(IReadOnlyList<string> obstructions) =>
        obstructions.Count == 0 ? string.Empty : $"; obstructions in the ground: {string.Join(", ", obstructions)}";

    /// <summary>
    /// NRM2 5.2's girths for a tree taken down, 500 and over: to 1,500, to 3,000, and on in stages of 1,500 - its rule and its words; and 5.3's, the
    /// same, for a stump grubbed up (round 262).
    /// </summary>
    public static (string Rule, string Said) TreeGirth(double girth, bool stump = false)
    {
        var item = stump ? 3 : 2;
        if (girth <= 1500) return ($"5.{item}.1.1", "500mm to 1,500mm");
        if (girth <= 3000) return ($"5.{item}.2.1", "1,500mm to 3,000mm");
        var stage = (int)Math.Ceiling((girth - 3000) / 1500 - 1e-9);
        return ($"5.{item}.3.1", $"{(3000 + 1500 * (stage - 1)).ToString("#,0", CultureInfo.InvariantCulture)}mm to {(3000 + 1500 * stage).ToString("#,0", CultureInfo.InvariantCulture)}mm");
    }

    /// <summary>How deep a service's top is stated, mm: up to the next tenth of a metre, so that services as deep are one item.</summary>
    private static double ServiceDepth(double depth) => Math.Ceiling(depth / 100 - 1e-9) * 100;

    /// <summary>
    /// Excavating and filling (WS5, round 252), from the earthworks worked out for the building: its topsoil stripped (5.5.2) and kept in spoil
    /// heaps on site (5.10.1); bulk excavation under its floors, for its basements and about it (5.6.1), and its foundations' (5.6.2), each by its
    /// greatest depth, saying where it starts where that is not the ground as it was; extra over for what is dug below the groundwater (5.7.1.3), and
    /// the groundwater disposed of (5.9.1); support to the faces of every excavation over 250 deep (5.8), by its depth and how far apart its faces
    /// stand; what is dug and not put back taken off site (5.9.2); what goes back - the foundations backfilled, the ground about the building made
    /// up, the topsoil spread back where nothing is built - as filling obtained from excavated material (5.11), to 500 thick by area, thicker by
    /// volume; and what is brought in (5.12): all that makes up the ground under the floors, and what the dig falls short of. Piles' tops cut off (5.20).
    /// What was there before and is kept in the ground a dig meets - foundations, piles, manholes - stated as its obstructions (5.6, round 259);
    /// a new foundation under a floor kept dug from the floor's underside, and the opening cut in the floor for it (4.3).
    /// Round 260: trees taken down (5.2), by their girth, and the site cleared of growth where its topsoil is stripped (5.4); what is dug in rock
    /// broken up (5.7.2); excavating alongside and across the services kept in the ground (5.7.3, 5.7.4), and finding them first (5.1.1); and
    /// what bored piles bring up taken off site (7.10).
    /// </summary>
    private static void Earth(BimDocument document, Takeoff take)
    {
        foreach (var pile in Work<Pile>(document))
        {
            take.Add("5.20.1", $"Cutting off tops of piles; {Mm(pile.Diameter)}mm diameter", "nr", 1, pile.Id);
            take.Add("7.10.1", "Disposal of excavated materials; off site; from bored piles", "m3", Math.PI * pile.Diameter * pile.Diameter / 4 * pile.Length, pile.Id);
        }

        // Trees taken down: each by its girth, worked out from its stem's diameter; those under 500 girth, and shrubs, with the site's clearance.
        // Stumps grubbed up the same, by their girth at the top (5.3, round 262) - those under 500 with the clearance too, as its note 1 has it.
        var small = 0;
        var shrubs = 0;
        var stumps = 0;

        // Hedges grubbed out with the clearance too, as its note 1 has it (round 263).
        var hedges = document.All<GroundRegion>().Where(region => region.Surface == GroundSurface.Hedge && Phasing.TakenDown(region)).Sum(Plantings.Length);
        foreach (var plant in document.All<Component>().Where(Phasing.TakenDown))
        {
            if (document.FindType<ComponentType>(plant.TypeId) is not { Form: ComponentForm.Tree or ComponentForm.Conifer or ComponentForm.Shrub or ComponentForm.Stump } type) continue;
            if (type.Form == ComponentForm.Shrub)
            {
                shrubs++;
                continue;
            }

            var stump = type.Form == ComponentForm.Stump;
            if (type.StemDiameter <= 0)
            {
                take.NotMeasured.Add(stump
                    ? $"{type.Name}: its diameter at the top is not given, so its girth is not known - give it to measure grubbing it up (5.3)"
                    : $"{type.Name}: its stem's diameter is not given, so its girth is not known - give it to measure removing it (5.2)");
                continue;
            }

            var girth = Math.PI * type.StemDiameter;
            if (girth < 500)
            {
                if (stump) stumps++;
                else small++;
                continue;
            }

            var (rule, band) = TreeGirth(girth, stump);
            take.Add(rule, stump
                ? $"Removing tree stumps; girth {band}, at the top, from its diameter; grubbing up the roots, filling voids with excavated material"
                : $"Removing trees; girth {band}, from its stem's diameter; filling voids with excavated material", "nr", 1, plant.Id);
        }

        var works = Excavations.Of(document);
        if (!works.Any)
        {
            if (small + shrubs + stumps > 0 || hedges >= 1)
                take.NotMeasured.Add("Site clearance: trees and stumps under 500mm girth, shrubs and hedges are taken down, but no ground is stripped of topsoil to measure what is cleared (5.4) - give the project's topsoil depth");
            return;
        }

        if (!works.GroundModelled)
            take.NotMeasured.Add("Excavation: no ground is modelled, so it is measured from each storey's level as the ground - put in the ground as surveyed (Toposurface, with its existing ground) to measure from it");

        // Topsoil: stripped, and kept on site.
        var topsoil = works.TopsoilDepth;
        var sources = works.Beds.Select(bed => (Area: bed.Area, Id: bed.Floor.Id)).Concat(works.Foundations.Select(dig => (Area: dig.Stripped, Id: dig.Foundation.Id)))
            .Concat(works.Open.Select(dig => (Area: dig.Stripped, Id: dig.Surface.Id))).Concat(works.Pavings.Select(dig => (Area: dig.Stripped, Id: dig.Region.Id))).ToList();
        foreach (var (area, id) in sources)
        {
            take.Add("5.5.2.1", $"Site preparation; remove topsoil, average depth {Size(topsoil)}mm; to temporary spoil heaps on site", "m2", area, id);
            take.Add("5.10.1.1", "Retaining excavated material on site; topsoil; to temporary spoil heaps", "m3", area * topsoil, id);
        }

        // The site cleared of what grows on it, where its topsoil is stripped: the small trees and the shrubs taken down with it.
        if (works.TopsoilArea > 0)
        {
            var growth = new List<string>();
            if (small > 0) growth.Add($"{small} {(small == 1 ? "tree" : "trees")} under 500mm girth");
            if (stumps > 0) growth.Add($"{stumps} tree {(stumps == 1 ? "stump" : "stumps")} under 500mm girth");
            if (shrubs > 0) growth.Add($"{shrubs} {(shrubs == 1 ? "shrub" : "shrubs")}");
            if (hedges >= 1) growth.Add($"{Size(hedges / 1000)}m of hedge");
            var including = growth.Count switch
            {
                0 => string.Empty,
                1 => $", including {growth[0]}",
                _ => $", including {string.Join(", ", growth.Take(growth.Count - 1))} and {growth[^1]}"
            };
            foreach (var (area, id) in sources)
                take.Add("5.4.1.1", $"Site clearance; clear site of all vegetation and other growth and dispose off site; where the topsoil is stripped for the work{including}", "m2", area, id);
        }
        else if (small + shrubs + stumps > 0 || hedges >= 1)
            take.NotMeasured.Add("Site clearance: trees and stumps under 500mm girth, shrubs and hedges are taken down, but no ground is stripped of topsoil to measure what is cleared (5.4) - give the project's topsoil depth");

        // Excavation, where it starts if not the ground as it was.
        var stripped = topsoil > 0 ? $", starting at stripped level, {Size(topsoil)}mm below original ground level" : string.Empty;
        foreach (var bed in works.Beds.Where(bed => bed.Volume > 0))
        {
            var (band, said) = Excavations.DepthBand(bed.Deepest);
            take.Add($"5.6.1.{band}", $"Excavation{stripped}; bulk excavation {(bed.Basement ? "to form basements" : "to reduce levels under the building")}, {said}{Obstructed(bed.Obstructions)}", "m3", bed.Volume, bed.Floor.Id);
        }

        foreach (var dig in works.Open.Where(dig => dig.Cut > 0))
        {
            var (band, said) = Excavations.DepthBand(dig.Deepest);
            take.Add($"5.6.1.{band}", $"Excavation{stripped}; bulk excavation to reduce levels about the building, {said}", "m3", dig.Cut, dig.Surface.Id);
        }

        foreach (var dig in works.Pavings.Where(dig => dig.Cut > 0))
        {
            var (band, said) = Excavations.DepthBand(dig.Deepest);
            take.Add($"5.6.1.{band}", $"Excavation{stripped}; bulk excavation to reduce levels for pavings, {said}", "m3", dig.Cut, dig.Region.Id);
        }

        foreach (var dig in works.Foundations.Where(dig => dig.Volume > 0))
        {
            var (band, said) = Excavations.DepthBand(dig.Deepest);
            var start = dig.Through is not null && dig.ThroughArea > dig.Stripped ? ", starting at the underside of the existing floor" : dig.FromReduced ? ", starting at reduced level" : stripped;
            take.Add($"5.6.2.{band}", $"Excavation{start}; foundation excavation ({dig.Kind}), {said}{Obstructed(dig.Obstructions)}", "m3", dig.Volume, dig.Foundation.Id);
        }

        // A new foundation under a floor kept: the opening cut in the floor for it (4.3) - a pad's by its size, the rest by the area of floor cut away.
        foreach (var dig in works.Foundations.Where(dig => dig.Through is not null && dig.ThroughArea > 0))
        {
            var floor = dig.Through!;
            var where = $"in existing floor, {TypeName(document, floor)}, {Size(document.FindType<SlabType>(floor.TypeId)?.Thickness ?? 0)}mm thick";
            if (dig.Foundation is PadFooting pad && document.FindType<FootingType>(pad.TypeId) is { } padType)
                take.Add("4.3", $"Cutting or forming openings; {Size(padType.Width)} x {Size(padType.Length)}mm; {where}; for a new pad foundation", "nr", 1, pad.Id);
            else
                take.Add("4.3", $"Cutting or forming openings; {where}; for new {dig.Kind}", "m2", dig.ThroughArea, dig.Foundation.Id);
        }

        // Below the groundwater: extra over, and the water pumped away.
        var wet = works.Beds.Select(bed => (bed.BelowWater, bed.Floor.Id)).Concat(works.Open.Select(dig => (dig.BelowWater, dig.Surface.Id)))
            .Concat(works.Foundations.Select(dig => (dig.BelowWater, dig.Foundation.Id))).Concat(works.Pavings.Select(dig => (dig.BelowWater, dig.Region.Id)))
            .Where(each => each.BelowWater > 0).ToList();
        foreach (var (below, id) in wet) take.Add("5.7.1.3", "Extra over all types of excavation irrespective of depth; excavating below groundwater level", "m3", below, id);
        if (wet.Count > 0) take.Add("5.9.1.1", $"Disposal; groundwater; {Mm(works.GroundwaterDepth)}mm below original ground level", "item", 1, wet[0].Id);

        // In rock: extra over, broken up.
        var rocky = works.Beds.Select(bed => (bed.InRock, bed.Floor.Id)).Concat(works.Open.Select(dig => (dig.InRock, dig.Surface.Id)))
            .Concat(works.Foundations.Select(dig => (dig.InRock, dig.Foundation.Id))).Concat(works.Pavings.Select(dig => (dig.InRock, dig.Region.Id))).Where(each => each.InRock > 0);
        foreach (var (rock, id) in rocky)
            take.Add("5.7.2.1", $"Extra over all types of excavation irrespective of depth; breaking up; rock, found {Mm(works.RockDepth)}mm below original ground level", "m3", rock, id);

        // The services kept in the ground the digs come near: run alongside, crossed - and found first, each kind of them.
        var risks = works.Foundations.SelectMany(dig => dig.Services.Select(risk => (Risk: risk, Id: dig.Foundation.Id)))
            .Concat(works.Beds.SelectMany(bed => bed.Services.Select(risk => (Risk: risk, Id: bed.Floor.Id)))).ToList();
        foreach (var (risk, id) in risks)
        {
            var said = $"existing {risk.Type}, {risk.Size}, its top not more than {Mm(ServiceDepth(risk.Depth))}mm below ground; live, kept in use and protected";
            take.Add("5.7.3.1.1", $"Extra over all types of excavation irrespective of depth; excavating alongside existing underground services; {said}", "m", risk.Alongside, id);
            take.Add("5.7.4.1.1", $"Extra over all types of excavation irrespective of depth; excavating across existing underground services; {said}", "nr", risk.Across, id);
        }

        foreach (var kind in risks.GroupBy(each => each.Risk.Type))
            take.Item("5.1.1.1.1", $"Preliminary sitework; locating underground services; {kind.Key}, maximum depth {Mm(ServiceDepth(kind.Max(each => each.Risk.Depth)))}mm; where the new excavations come near it",
                kind.Select(each => each.Id).Distinct().ToList());

        // Support to the faces of excavations over 250 deep.
        foreach (var dig in works.Foundations.Where(dig => dig.Faces > 0))
        {
            var (rule, apart) = Excavations.Apart(dig.Opposing);
            take.Add($"5.8.1.1.{rule}", $"Support to faces of excavation; {Excavations.SupportBand(dig.Deepest)}; to foundation excavations ({dig.Kind}); {apart}", "m2", dig.Faces, dig.Foundation.Id);
        }

        foreach (var bed in works.Beds.Where(bed => bed.Faces > 0))
        {
            var (rule, apart) = Excavations.Apart(bed.Opposing);
            take.Add($"5.8.1.1.{rule}", $"Support to faces of excavation; {Excavations.SupportBand(bed.Deepest)}; to bulk excavation {(bed.Basement ? "to form basements" : "under the building")}; {apart}", "m2", bed.Faces, bed.Floor.Id);
        }

        // What is not put back, off site - each dig's share.
        var share = works.OffSiteShare;
        var dug = works.Beds.Select(bed => (bed.Volume, bed.Floor.Id)).Concat(works.Open.Select(dig => (Volume: dig.Cut, dig.Surface.Id)))
            .Concat(works.Foundations.Select(dig => (dig.Volume, dig.Foundation.Id))).Concat(works.Pavings.Select(dig => (Volume: dig.Cut, Id: dig.Region.Id)));
        if (share > 0)
            foreach (var (volume, id) in dug) take.Add("5.9.2", "Disposal; excavated material off site", "m3", volume * share, id);

        // The foundations backfilled from what was dug - the shallow by area at their average thickness, the deep by volume - and any shortfall brought in.
        var fromDug = works.Backfill > 0 ? works.BackfillFromDug / works.Backfill : 0;
        var shallow = works.Foundations.Where(dig => dig.Backfill > 0 && dig.BackfillDepth <= 500).ToList();
        var shallowDepth = shallow.Sum(dig => dig.Backfill) / Math.Max(1, shallow.Sum(dig => dig.BackfillArea));
        foreach (var dig in works.Foundations.Where(dig => dig.Backfill > 0))
        {
            if (fromDug > 0)
            {
                if (dig.BackfillDepth <= 500)
                    take.Add("5.11.1.1", $"Filling obtained from excavated material; final thickness of filling not exceeding 500mm deep, average {Mm(shallowDepth)}mm finished thickness; from the excavations; backfilling foundation excavations",
                        "m2", dig.BackfillArea * fromDug, dig.Foundation.Id);
                else
                    take.Add("5.11.2.1", "Filling obtained from excavated material; final thickness of filling exceeding 500mm deep; from the excavations; backfilling foundation excavations", "m3", dig.Backfill * fromDug, dig.Foundation.Id);
            }

            if (fromDug < 1)
                Imported(take, dig.BackfillDepth, "backfilling foundation excavations", dig.Backfill * (1 - fromDug), dig.Foundation.Id);
        }

        // A basement's ground filled back against its walls, where it is dug out past them to their footings.
        foreach (var bed in works.Beds.Where(bed => bed.Backfill > 0))
        {
            if (fromDug > 0)
            {
                if (bed.BackfillDepth <= 500)
                    take.Add("5.11.1.1", $"Filling obtained from excavated material; final thickness of filling not exceeding 500mm deep, average {Mm(bed.BackfillDepth)}mm finished thickness; from the excavations; backfilling against basement walls",
                        "m2", bed.BackfillArea * fromDug, bed.Floor.Id);
                else
                    take.Add("5.11.2.1", "Filling obtained from excavated material; final thickness of filling exceeding 500mm deep; from the excavations; backfilling against basement walls", "m3", bed.Backfill * fromDug, bed.Floor.Id);
            }

            if (fromDug < 1) Imported(take, bed.BackfillDepth, "backfilling against basement walls", bed.Backfill * (1 - fromDug), bed.Floor.Id);
        }

        // The ground about the building made up, from what is left of the dig, the rest brought in.
        var aboutFromDug = works.FillAbout > 0 ? works.AboutFromDug / works.FillAbout : 0;
        foreach (var dig in works.Open.Where(dig => dig.Fill > 0))
        {
            var average = dig.Fill / Math.Max(1, dig.FillArea);
            if (aboutFromDug > 0)
            {
                if (dig.FillThickest <= 500)
                    take.Add("5.11.1.1", $"Filling obtained from excavated material; final thickness of filling not exceeding 500mm deep, average {Mm(average)}mm finished thickness; from the excavations; to make up levels about the building",
                        "m2", dig.FillArea * aboutFromDug, dig.Surface.Id);
                else
                    take.Add("5.11.2.1", "Filling obtained from excavated material; final thickness of filling exceeding 500mm deep; from the excavations; to make up levels about the building", "m3", dig.Fill * aboutFromDug, dig.Surface.Id);
            }

            if (aboutFromDug < 1) Imported(take, dig.FillThickest, "to make up levels about the building", dig.Fill * (1 - aboutFromDug), dig.Surface.Id);
        }

        // Under a paving raised over the ground by more than its make-up goes down: made up to its formation, as the ground about the building is.
        foreach (var dig in works.Pavings.Where(dig => dig.Fill > 0))
        {
            if (aboutFromDug > 0)
            {
                if (dig.FillThickest <= 500)
                    take.Add("5.11.1.1", $"Filling obtained from excavated material; final thickness of filling not exceeding 500mm deep, average {Mm(dig.Fill / Math.Max(1, dig.FillArea))}mm finished thickness; from the excavations; to make up levels under pavings",
                        "m2", dig.FillArea * aboutFromDug, dig.Region.Id);
                else
                    take.Add("5.11.2.1", "Filling obtained from excavated material; final thickness of filling exceeding 500mm deep; from the excavations; to make up levels under pavings", "m3", dig.Fill * aboutFromDug, dig.Region.Id);
            }

            if (aboutFromDug < 1) Imported(take, dig.FillThickest, "to make up levels under pavings", dig.Fill * (1 - aboutFromDug), dig.Region.Id);
        }

        // Topsoil spread back where the ground stripped is not built over or paved - over a basement's backfill too.
        if (topsoil > 0)
            foreach (var (area, id) in works.Foundations.Select(dig => (dig.Spread, dig.Foundation.Id)).Concat(works.Open.Select(dig => (dig.Spread, dig.Surface.Id)))
                         .Concat(works.Beds.Select(bed => (bed.BackfillArea, bed.Floor.Id))))
                take.Add("5.11.1.1", $"Filling obtained from excavated material; final thickness of filling not exceeding 500mm deep, {Size(topsoil)}mm finished thickness; topsoil from temporary spoil heaps; spread where the ground stripped is not built over or paved",
                    "m2", area, id);

        // Under the floors: made up with filling brought in.
        foreach (var bed in works.Beds.Where(bed => bed.Fill > 0))
            Imported(take, bed.FillThickest, "to make up levels under ground floors", bed.Fill, bed.Floor.Id);
    }

    /// <summary>Imported filling (5.12) so thick at most, to a place: a blinding bed to 50, beds over 50 to 500, beds thicker; level.</summary>
    private static void Imported(Takeoff take, double thickest, string where, double volume, Guid from)
    {
        var (rule, bed) = thickest <= 50 ? ("5.12.1.1.1", "blinding bed not exceeding 50mm thick") : thickest <= 500 ? ("5.12.2.1.1", "beds and voids over 50mm but not exceeding 500mm thick") : ("5.12.3.1.1", "beds and voids exceeding 500mm thick");
        take.Add(rule, $"Imported filling; {bed}; level; {where}", "m3", volume, from);
    }

    /// <summary>Whether a member is reinforced: bars scheduled for it, or mesh in it - "reinforced" or "plain" in-situ concrete as WS11's headings have it.</summary>
    private static bool Reinforced(BimDocument document, Element element) =>
        Reinforcement.LinesOf(document, element, () => string.Empty).Count > 0 || Reinforcement.FabricMass(document, element) > 0
        || element is RaftFoundation raft && (!string.IsNullOrWhiteSpace(raft.TopReinforcement) || !string.IsNullOrWhiteSpace(raft.BottomReinforcement));

    private static string Concrete(BimDocument document, Element element) => Reinforced(document, element) ? "Reinforced" : "Plain";

    /// <summary>A pipe's size by its nominal size: "22 x 1.0" is a 22mm, "DN 15" and 1/2" are as they are.</summary>
    private static string Nominal(string size)
    {
        var name = size.IndexOf(" x ", StringComparison.Ordinal) is var at and > 0 ? size[..at] : size;
        return double.TryParse(name, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? $"{name}mm" : name;
    }

    private static double Value(QuantitySet set, string name) => set.Quantities.FirstOrDefault(quantity => quantity.Name == name)?.Value ?? 0;

    // ---- bars and mesh; steel joints ------------------------------------------------------------------

    private static void Bars(BimDocument document, Takeoff take)
    {
        // Each member's bar lines: straight (shape code 00), links (51 and 99, a column's ties), and bent; high yield, B500 or Grade 60.
        var mark = 0;
        foreach (var element in document.Elements.Where(Phasing.Built).ToList())
            foreach (var line in Reinforcement.LinesOf(document, element, () => (++mark).ToString("00", CultureInfo.InvariantCulture)))
            {
                var (level, said) = line.Shape switch
                {
                    "00" or "01" => (1, "straight"),
                    "51" or "99" => (4, "links"),
                    _ => (2, "bent")
                };
                take.Add($"11.34.1.{level}", $"High yield steel bars; {line.Size} nominal size; {said}", "t", Reinforcement.Mass(new[] { line }), element.Id);
            }

        foreach (var (member, fabric, area, _) in Reinforcement.FabricOf(document))
            take.Add("11.37.2", $"Mesh; fabric reference {fabric}; minimum laps as specified", "m2", area,
                document.All<RaftFoundation>().FirstOrDefault(raft => member.StartsWith(Footings.MemberName(document, raft), StringComparison.Ordinal))?.Id ?? Guid.Empty);
    }

    private static void Joints(BimDocument document, Takeoff take)
    {
        foreach (var laid in SteelJoints.All(document))
        {
            var joint = laid.Joint;
            var plate = Value(BaseQuantities.Plate(joint), "NetWeight");
            take.Add("15.5.1.1", "Allowance for fittings; calculated weight; to framed members", "t", plate, laid.Member.Id);
            if (laid.Field == SteelJoints.BaseField)
                take.Add("15.10.1", $"Holding down bolts or assemblies; {joint.BoltName}", "nr", joint.Bolts, laid.Member.Id);
            else if (joint.BoltGrade != "4.6")
                take.Add("15.11.1", $"Special bolts; {joint.BoltName}; structural steel background", "nr", joint.Bolts, laid.Member.Id);
        }
    }

    // ---- fixtures, equipment ---------------------------------------------------------------------------

    private static void Components(BimDocument document, Takeoff take)
    {
        var systems = document.All<MepSystem>().ToList();
        var sources = systems.Select(system => system.SourceId).OfType<Guid>().ToHashSet();

        // Its system, as WS38 and WS39 state at level one: what the systems it feeds or is on carry.
        string System(Component component)
        {
            var kinds = systems.Where(system => system.SourceId == component.Id || system.Members.Contains(component.Id)).Select(system => system.Kind.Title().ToLowerInvariant()).Distinct().ToList();
            return kinds.Count == 0 ? "system not stated" : string.Join(" and ", kinds);
        }

        foreach (var component in Work<Component>(document))
        {
            // A gate is fencing's (36.5).
            if (document.FindType<ComponentType>(component.TypeId) is not { } type || !ComponentMaterials.IsProduct(type.Form) || type.Form == ComponentForm.Gate) continue;
            var primary = sources.Contains(component.Id);
            switch (type.Kind)
            {
                case BuiltInCategory.Drainage:
                    var (rule, what) = type.Form switch
                    {
                        ComponentForm.DrainAccess => type.Access switch
                        {
                            DrainAccessKind.Manhole => ("34.6", "Manholes"),
                            DrainAccessKind.InspectionChamber => ("34.7", "Inspection chambers"),
                            _ => ("34.4", "Accessories")
                        },
                        ComponentForm.Soakaway => ("34.8", "Soakaways"),
                        ComponentForm.PumpingStation => ("34.5", "Pumps"),
                        ComponentForm.GreaseSeparator => ("34.11", "Other tanks and pits"),
                        _ => ("34.4", "Accessories")
                    };
                    take.Add(rule, $"{what}; {type.Name}", "nr", 1, component.Id);
                    break;
                case BuiltInCategory.MechanicalEquipment or BuiltInCategory.AirTerminals or BuiltInCategory.Sprinklers:
                    take.Add(primary ? "38.1.1" : "38.2.1", $"{(primary ? "Primary equipment" : "Terminal equipment and fittings")}; {System(component)}; {type.Name}", "nr", 1, component.Id);
                    break;
                case BuiltInCategory.ElectricalEquipment or BuiltInCategory.LightingFixtures or BuiltInCategory.LightingDevices or BuiltInCategory.ElectricalFixtures or BuiltInCategory.FireAlarmDevices:
                    take.Add(primary || type.Kind == BuiltInCategory.ElectricalEquipment ? "39.1.1" : "39.2.1",
                        $"{(primary || type.Kind == BuiltInCategory.ElectricalEquipment ? "Primary equipment" : "Terminal equipment and fittings")}; {System(component)}; {type.Name}", "nr", 1, component.Id);
                    break;
                case BuiltInCategory.Entourage or BuiltInCategory.Planting or BuiltInCategory.Parking:
                    break;
                default:
                    var services = MepSystems.IsFitting(document, component);
                    take.Add(services ? "32.2.3" : "32.1.3", $"Fixtures, fittings or equipment {(services ? "with" : "without")} services; {type.Name}", "nr", 1, component.Id);
                    break;
            }
        }
    }

    // ---- pipes and their fittings ----------------------------------------------------------------------

    private static void Pipework(BimDocument document, Takeoff take)
    {
        var fittings = ServiceFittings.Of(document);
        var ground = Escape.Ground(document) - 150;
        foreach (var pipe in Work<Pipe>(document))
        {
            var type = document.FindType<PipeType>(pipe.TypeId);
            var material = type?.Name ?? "Pipe";
            var size = Nominal(pipe.SizeName(type));
            if (Drainage.IsDrainage(pipe.Kind) && Drainage.BelowGround(document, pipe))
            {
                // A drain run's trench, cover level to invert, averaged over its length, in 500 mm increments (WS34 item 1).
                var (start, end) = pipe.Ends(document);
                var depth = ground - ((start.Z + end.Z) / 2 - pipe.Diameter / 2);
                var top = 500 * Math.Max(1, Math.Ceiling(depth / 500 - 1e-9));
                take.Add("34.1.1", $"Drain runs; average trench depth {top - 500:0}-{top:0}mm; {material}, {size} nominal diameter", "m", pipe.Length, pipe.Id);
            }
            else if (Drainage.IsDrainage(pipe.Kind))
                take.Add("33.1.1", $"Pipework; {material}, {size} nominal diameter; measured over all fittings", "m", pipe.Length, pipe.Id);
            else
            {
                take.Add("38.3.1", $"Pipework; {pipe.Kind.Title().ToLowerInvariant()}; {material}, {size} nominal diameter; fittings measured separately", "m", pipe.Length, pipe.Id);
                if (pipe.Insulation > 0)
                    take.Add("38.9.2", $"Insulation and fire protection to pipework; {Size(pipe.Insulation)}mm thick; to {size} pipe", "m", pipe.Length, pipe.Id);
            }
        }

        foreach (var fitting in fittings.Where(fitting => !fitting.Ducted))
        {
            var largest = fitting.Legs.OrderByDescending(leg => leg.Width).First();
            var pipe = (Pipe)largest.Run;
            var ends = fitting.Legs.Count switch { 2 => "two ends", 3 => "three ends", _ => $"other: {fitting.Legs.Count} ends" };
            var endsLevel = fitting.Legs.Count switch { 2 => 2, 3 => 3, _ => 4 };
            if (Drainage.IsDrainage(pipe.Kind) && Drainage.BelowGround(document, pipe))
                take.Add("34.3.1", $"Pipe fittings; {fitting.Name.ToLowerInvariant()}, {fitting.SizeName}", "nr", 1, FromOf(fitting));
            else if (Drainage.IsDrainage(pipe.Kind))
            {
                // Above the ground, extra over the pipe they occur in - a reducing one over the largest (WS33 item 3).
                var big = largest.Width > 65;
                take.Add($"33.3.{(big ? 2 : 1)}.{endsLevel}", $"Items extra over the pipe in which they occur; fittings, nominal pipe size {(big ? "> 65mm" : "≤ 65mm")}; {ends} ({fitting.Name.ToLowerInvariant()} {fitting.SizeName})", "nr", 1, FromOf(fitting));
            }
            else
                take.Add("38.4.1", $"Alternative - pipe fittings; {fitting.Name.ToLowerInvariant()}, {document.FindType<PipeType>(pipe.TypeId)?.Name ?? "pipe"}, {fitting.SizeName}", "nr", 1, FromOf(fitting));
        }

        foreach (var valve in Work<PipeValve>(document))
            if (document.Find<Pipe>(valve.PipeId) is { } pipe)
                take.Add("38.5.1", $"Pipe ancillaries; {valve.Kind.Title().ToLowerInvariant()}, {Nominal(pipe.SizeName(document.FindType<PipeType>(pipe.TypeId)))}", "nr", 1, valve.Id);
    }

    /// <summary>The run a fitting is measured from: one the work builds, where it joins new to what was there - else its own.</summary>
    private static Guid FromOf(ServiceFitting fitting) => fitting.Legs.Select(leg => leg.Run).FirstOrDefault(Phasing.Built)?.Id ?? fitting.Owner.Id;

    private static void Ductwork(BimDocument document, Takeoff take)
    {
        foreach (var duct in Work<Duct>(document))
        {
            var type = document.FindType<DuctType>(duct.TypeId);
            var size = duct.Size(document);
            take.Add("38.6.1", $"Ventilation ducts; {type?.Name ?? "duct"}, {size.Shape.ToString().ToLowerInvariant()} {size.Name}; fittings measured separately", "m", duct.Length, duct.Id);
            if (duct.Insulation > 0)
                take.Add("38.9.2", $"Insulation and fire protection to ductwork; {Size(duct.Insulation)}mm thick; to {size.Name} duct", "m", duct.Length, duct.Id);
            if (duct.FireProtection is FireProtection.FireDamper or FireProtection.FireAndSmokeDamper)
            {
                var dampers = DuctNetworks.Crossings(document, duct).Count(crossing => document.GetWallType(crossing.Wall)?.Separating == true) + DuctNetworks.FloorCrossings(document, duct).Count();
                take.Add("38.8.1", $"Duct ancillaries; {Duct.Describe(duct.FireProtection).ToLowerInvariant()}, {size.Name}, {duct.DamperRating} minutes", "nr", dampers, duct.Id);
            }
        }

        foreach (var fitting in ServiceFittings.Of(document).Where(fitting => fitting.Ducted))
        {
            var type = document.FindType<DuctType>(fitting.Owner.TypeId);
            take.Add("38.7.1", $"Alternative - duct fittings; {fitting.Name.ToLowerInvariant()}, {type?.Name ?? "duct"}, {fitting.SizeName}", "nr", 1, FromOf(fitting));
        }
    }

    // ---- electrical ---------------------------------------------------------------------------------------

    private static void Electrical(BimDocument document, Takeoff take)
    {
        foreach (var tray in Work<CableTray>(document))
        {
            var type = document.FindType<CableTrayType>(tray.TypeId);
            take.Add("39.3.1", $"Cable containment; {type?.Name ?? "cable tray"}, {tray.Size(document).Name}; inclusive of all fittings", "m", tray.Length, tray.Id);
        }

        foreach (var conduit in Work<Conduit>(document))
        {
            var type = document.FindType<ConduitType>(conduit.TypeId);
            take.Add("39.3.1", $"Cable containment; {type?.Name ?? "conduit"}, {conduit.Size(document).Name}{(type?.Inches == true ? string.Empty : "mm")}; inclusive of all fittings", "m", conduit.Length, conduit.Id);
        }

        foreach (var busway in Work<Busway>(document))
            take.Add("39.9.1", $"Busbar trunking; {document.FindType<BuswayType>(busway.TypeId)?.Name ?? "busway"}, {busway.Size(document).Name}", "m", busway.Length, busway.Id);
        foreach (var fitting in CarrierFittings.Of(document))
            if (fitting.Kind == CarrierFittingKind.Box)
                take.Add("39.4.1", $"Cable containment; {fitting.Name.ToLowerInvariant()}, {document.FindType<ConduitType>(fitting.Owner.TypeId)?.Name ?? "conduit"}, {fitting.SizeName}", "nr", 1, fitting.Owner.Id);
            else if (fitting.Owner is Busway)
                take.Add("39.10.1", $"Extra over busbar trunking; {fitting.Name.ToLowerInvariant()}, {fitting.SizeName}", "nr", 1, fitting.Owner.Id);

        foreach (var circuit in Work<MepSystem>(document).Where(system => system.Kind == SystemKind.Power))
        {
            if (Circuits.Design(document, circuit) is not { } design) continue;
            var points = circuit.Members.Count;
            take.Add("39.7.1", $"Final circuits; {design.Cable.Name}, {design.Breaker:0}A; {circuit.Use.Title().ToLowerInvariant()}, {points} point{(points == 1 ? string.Empty : "s")}", "nr", 1, circuit.Id);
        }
    }

    private static void RainwaterGoods(BimDocument document, Takeoff take)
    {
        foreach (var gutter in Work<Gutter>(document))
            take.Add("33.5.1", $"Gutters; {document.FindType<ElementType>(gutter.TypeId)?.Name ?? "gutter"}; measured over all fittings", "m", gutter.Length(document), gutter.Id);
        foreach (var downpipe in Work<Downpipe>(document))
            if (Downpipes.Path(document, downpipe) is { } path)
                take.Add("33.1.1", $"Pipework; rainwater, {document.FindType<ElementType>(downpipe.TypeId)?.Name ?? "downpipe"}; measured over all fittings", "m", path.Length, downpipe.Id);
    }

    // ---- demolitions and alterations (round 259) ---------------------------------------------------------

    /// <summary>
    /// What the work takes down of what was there before it, and what it cuts into what it keeps (round 259). Where none of the building's
    /// structure is kept, all of it demolished (3.1.1); where some is, the parts of it demolished (3.1.3) - an item, the structure described
    /// part by part with how much of each, and the lowest level it comes down to: the underside of the lowest of it, a slab's where one is
    /// taken out (WS3, note 2). And from what is kept, as works of alteration (WS4): fittings and fixtures, plumbing and electrical items and
    /// installations removed, ceilings stripped as finishes (4.2); openings cut in walls and roofs kept for new doors and windows, or
    /// enlarged where one is taken out for a bigger (4.3); and those a door or window is taken out of filled in, or made smaller (4.6).
    /// </summary>
    private static void Alterations(BimDocument document, Takeoff take)
    {
        var gone = document.Elements.Where(element => !Phasing.IsAnnotation(element.Category) && Phasing.TakenDown(element)).ToList();
        var structure = gone.Where(element => Structural(document, element)).ToList();
        var all = structure.Count > 0 && !document.Elements.Any(element => Structural(document, element) && Phasing.Kept(element));
        if (structure.Count > 0)
        {
            var parts = structure.Select(element => PartOf(document, element)).GroupBy(part => (part.Order, part.Kind)).OrderBy(group => group.Key.Order)
                .Select(group => $"{group.Key.Kind} - " + string.Join(", ", group.GroupBy(part => (part.Type, part.Unit)).OrderBy(each => each.Key.Type, StringComparer.Ordinal)
                    .Select(each => $"{(each.Key.Type.Length > 0 ? each.Key.Type + " " : string.Empty)}{Rounded(each.Sum(part => part.Amount), each.Key.Unit):0} {each.Key.Unit}")));
            var lowest = Lowest(document, structure) is var (z, at) ? $"; lowest level {Metres(z)}, the underside of the {Singular(PartOf(document, at).Kind)}" : string.Empty;
            take.Item(all ? "3.1.1" : "3.1.3", $"Demolitions; {(all ? "all structures" : "parts of structures")}: {string.Join("; ", parts)}{lowest}", structure.Select(element => element.Id).ToList());
            if (!all)
                take.NotMeasured.Add("Demolitions: temporary support of the parts of the building kept (3.2.1) is not measured - state what is held up while parts are taken down, and how");
        }

        // Openings: those taken out of walls kept, and those made new in them - where one is in the place of another, it is the other made bigger or smaller.
        var removed = gone.OfType<Opening>().Where(Door).Where(opening => document.Find<Wall>(opening.HostWallId) is { } wall && Phasing.Kept(wall)).ToList();
        var made = Work<Opening>(document).Where(Door).Where(opening => document.Find<Wall>(opening.HostWallId) is { } wall && Phasing.Kept(wall)).ToList();
        foreach (var opening in made)
        {
            var wall = document.Find<Wall>(opening.HostWallId)!;
            if (Extent(document, opening) is not { } extent) continue;
            var what = opening.Category == BuiltInCategory.Doors ? "door" : "window";
            var was = removed.Where(old => old.HostWallId == opening.HostWallId && Extent(document, old) is { } before && Overlapping(before, extent)).ToList();
            if (was.Count == 0)
            {
                take.Add("4.3", $"Cutting or forming openings; {Size(extent.Width)} x {Size(extent.Height)}mm; {InExisting(document, wall)}; for a new {what}", "nr", 1, opening.Id);
                continue;
            }

            var before = was.Select(old => Extent(document, old)!.Value).Aggregate((a, b) =>
            {
                var (from, to, sill, head) = (Math.Min(a.From, b.From), Math.Max(a.To, b.To), Math.Min(a.Sill, b.Sill), Math.Max(a.Head, b.Head));
                return (from, to, sill, head, to - from, head - sill);
            });
            var bigger = extent.From < before.From - 1 || extent.To > before.To + 1 || extent.Sill < before.Sill - 1 || extent.Head > before.Head + 1;
            var smaller = extent.From > before.From + 1 || extent.To < before.To - 1 || extent.Sill > before.Sill + 1 || extent.Head < before.Head - 1;
            var old = $"{Size(before.Width)} x {Size(before.Height)}mm";
            if (bigger)
                take.Add("4.3", $"Cutting or forming openings; enlarging an opening of {old} to {Size(extent.Width)} x {Size(extent.Height)}mm; {InExisting(document, wall)}; for a new {what}", "nr", 1, opening.Id);
            if (smaller)
                take.Add("4.6", $"Filling in openings; reducing an opening of {old} to {Size(extent.Width)} x {Size(extent.Height)}mm; {InExisting(document, wall)}; new work to match the existing", "nr", 1, opening.Id);
        }

        foreach (var opening in removed)
        {
            if (Extent(document, opening) is not { } extent) continue;
            var what = opening.Category == BuiltInCategory.Doors ? "door" : "window";
            var size = $"{Size(extent.Width)} x {Size(extent.Height)}mm";
            if (made.Any(other => other.HostWallId == opening.HostWallId && Extent(document, other) is { } after && Overlapping(extent, after)))
                take.Add("4.2.1", $"Removing; fittings and fixtures; {what} and frame, {size}, for a new {what} in its opening", "nr", 1, opening.Id);
            else
                take.Add("4.6", $"Filling in openings; {size}, where a {what} is taken out; {InExisting(document, document.Find<Wall>(opening.HostWallId)!)}; new work to match the existing", "nr", 1, opening.Id);
        }

        // Roof windows: put in a roof kept, or taken out of one.
        foreach (var window in Work<RoofWindow>(document))
            if (document.Find<Roof>(window.RoofId) is { } roof && Phasing.Kept(roof))
                take.Add("4.3", $"Cutting or forming openings; {RoofWindowSize(document, window)}; in existing roof, {TypeName(document, roof)}; for a new roof window", "nr", 1, window.Id);

        if (all) return;
        var ducts = false;
        foreach (var element in gone)
            switch (element)
            {
                case RoofWindow window when document.Find<Roof>(window.RoofId) is { } roof && Phasing.Kept(roof):
                    take.Add("4.6", $"Filling in openings; {RoofWindowSize(document, window)}, where a roof window is taken out; in existing roof, {TypeName(document, roof)}; new work to match the existing", "nr", 1, window.Id);
                    break;
                case Ceiling ceiling:
                    take.Add("4.2.4", $"Removing; finishes; ceilings, {TypeName(document, ceiling)}", "m2", Polygon2D.Area(ceiling.Boundary), ceiling.Id);
                    break;
                case Component component when document.FindType<ComponentType>(component.TypeId) is { } type && ComponentMaterials.IsProduct(type.Form) && type.Form != ComponentForm.Gate:
                    switch (type.Kind)
                    {
                        case BuiltInCategory.Entourage or BuiltInCategory.Planting or BuiltInCategory.Parking:
                            break;
                        case BuiltInCategory.PlumbingFixtures or BuiltInCategory.Drainage or BuiltInCategory.MechanicalEquipment or BuiltInCategory.Sprinklers:
                            take.Add("4.2.2", $"Removing; plumbing items or installations; {type.Name}", "nr", 1, component.Id);
                            break;
                        case BuiltInCategory.ElectricalEquipment or BuiltInCategory.LightingFixtures or BuiltInCategory.LightingDevices or BuiltInCategory.ElectricalFixtures or BuiltInCategory.FireAlarmDevices:
                            take.Add("4.2.3", $"Removing; electrical items or installations; {type.Name}", "nr", 1, component.Id);
                            break;
                        default:
                            take.Add("4.2.1", $"Removing; fittings and fixtures; {type.Name}", "nr", 1, component.Id);
                            break;
                    }
                    break;
                case Pipe pipe:
                    var pipeType = document.FindType<PipeType>(pipe.TypeId);
                    take.Add("4.2.2", $"Removing; plumbing items or installations; {pipe.Kind.Title().ToLowerInvariant()} pipework, {pipeType?.Name ?? "pipe"}, {Nominal(pipe.SizeName(pipeType))}", "m", pipe.Length, pipe.Id);
                    break;
                case Gutter gutter:
                    take.Add("4.2.2", $"Removing; plumbing items or installations; gutters, {TypeName(document, gutter)}", "m", gutter.Length(document), gutter.Id);
                    break;
                case Downpipe downpipe when Downpipes.Path(document, downpipe) is { } path:
                    take.Add("4.2.2", $"Removing; plumbing items or installations; rainwater pipes, {TypeName(document, downpipe)}", "m", path.Length, downpipe.Id);
                    break;
                case CableTray tray:
                    take.Add("4.2.3", $"Removing; electrical items or installations; cable containment, {TypeName(document, tray)}, {tray.Size(document).Name}", "m", tray.Length, tray.Id);
                    break;
                case Conduit conduit:
                    take.Add("4.2.3", $"Removing; electrical items or installations; cable containment, {TypeName(document, conduit)}, {conduit.Size(document).Name}", "m", conduit.Length, conduit.Id);
                    break;
                case Busway busway:
                    take.Add("4.2.3", $"Removing; electrical items or installations; busbar trunking, {TypeName(document, busway)}, {busway.Size(document).Name}", "m", busway.Length, busway.Id);
                    break;
                case Duct:
                    ducts = true;
                    break;
            }

        if (ducts) take.NotMeasured.Add("Removing ductwork: NRM2 4.2 has no item for ventilation installations - measure it as described");
    }

    /// <summary>
    /// The building's structure, as a demolition takes it: its walls, floors and roofs, its frame, stairs and balustrades, chimneys and foundations -
    /// not a fence, a site item taken up on its own (5.5.4, round 261).
    /// </summary>
    private static bool Structural(BimDocument document, Element element) =>
        element is Wall or Floor or Roof or Column or Beam or Truss or Stair or Chimney || element is Railing railing && Railings.TypeOf(document, railing).Use != RailingUse.Fence
        || Footings.IsFoundation(element);

    private static bool Door(Opening opening) => opening.Category is BuiltInCategory.Doors or BuiltInCategory.Windows;

    /// <summary>A part of the structure as a demolition describes it: what it is, its type, and how much of it - by area, length or number, in the unit.</summary>
    private static (int Order, string Kind, string Type, string Unit, double Amount) PartOf(BimDocument document, Element element)
    {
        var type = document.FindType<ElementType>(element.TypeId)?.Name ?? string.Empty;
        return element switch
        {
            Wall wall => (0, "walls", type, "m2", wall.GetArea(document) / 1e6),
            Floor floor => (1, "floors", type, "m2", Polygon2D.Area(floor.Boundary) / 1e6),
            Roof roof => (2, "roofs", type, "m2", (BaseQuantities.Roof(document, roof)["GrossArea"] ?? 0) / 1e6),
            Column => (3, "columns", type, "nr", 1),
            Beam beam => (4, "beams", type, "m", beam.Length / 1000),
            Truss => (5, "trusses", type, "nr", 1),
            Stair => (6, "stairs", type, "nr", 1),
            Railing railing => (7, "balustrades", type, "m", Railings.Length(railing) / 1000),
            Chimney => (8, "chimneys", type, "nr", 1),
            WallFooting strip => (9, "strip foundations", type, "m", (document.Find<Wall>(strip.WallId)?.Length ?? 0) / 1000),
            PadFooting => (10, "pad foundations", type, "nr", 1),
            GroundBeam beam => (11, "ground beams", type, "m", (document.Find<Wall>(beam.WallId)?.Length ?? 0) / 1000),
            RaftFoundation raft => (12, "raft foundations", type, "m2", Polygon2D.Area(raft.Outline) / 1e6),
            Pile => (13, "piles", type, "nr", 1),
            _ => (14, "other parts", type, "nr", 1)
        };
    }

    /// <summary>One of a kind of part: "the floor", "the truss".</summary>
    private static string Singular(string kind) => kind.EndsWith("sses", StringComparison.Ordinal) ? kind[..^2] : kind.TrimEnd('s');

    /// <summary>The lowest point of what is demolished, mm, and what it is the underside of; none where none of it is drawn.</summary>
    private static (double Z, Element Of)? Lowest(BimDocument document, IReadOnlyList<Element> parts)
    {
        var ids = parts.ToDictionary(part => part.Id);
        (double Z, Element Of)? lowest = null;
        foreach (var mesh in ModelMeshBuilder.Build(document, element => ids.ContainsKey(element.Id)))
        {
            if (mesh.IsEmpty || !ids.TryGetValue(mesh.ElementId, out var part)) continue;
            var z = mesh.Positions.Min(point => point.Z);
            if (lowest is null || z < lowest.Value.Z - 0.5) lowest = (z, part);
        }

        return lowest;
    }

    /// <summary>A level, as a demolition's lowest is stated: "-0.25m", to the nearest 10 mm.</summary>
    private static string Metres(double millimetres) => (Nearest10(millimetres) / 1000).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "m";

    private static string TypeName(BimDocument document, Element element) => document.FindType<ElementType>(element.TypeId)?.Name ?? element.Category.ToString();

    /// <summary>The wall an opening is cut in or filled in, as WS4 asks for it: its type and thickness - "in existing Brick 215, 215mm thick".</summary>
    private static string InExisting(BimDocument document, Wall wall) =>
        document.GetWallType(wall) is { } type ? $"in existing {type.Name}, {Size(type.Width)}mm thick" : $"in existing {TypeName(document, wall)}";

    /// <summary>A door's or window's opening in its wall: along it, and from its sill to its head, mm.</summary>
    private static (double From, double To, double Sill, double Head, double Width, double Height)? Extent(BimDocument document, Opening opening)
    {
        if (document.FindType<OpeningType>(opening.TypeId) is not { } type) return null;
        var (from, to) = opening.GetSpan(type);
        var height = opening.HeightOf(type);
        return (Math.Min(from, to), Math.Max(from, to), opening.SillHeight, opening.SillHeight + height, Math.Abs(to - from), height);
    }

    private static bool Overlapping((double From, double To, double Sill, double Head, double Width, double Height) a, (double From, double To, double Sill, double Head, double Width, double Height) b) =>
        a.From < b.To - 1 && b.From < a.To - 1 && a.Sill < b.Head - 1 && b.Sill < a.Head - 1;

    private static string RoofWindowSize(BimDocument document, RoofWindow window)
    {
        var type = document.FindType<RoofWindowType>(window.TypeId);
        return $"{Size(window.Width ?? type?.Width ?? 0)} x {Size(window.Height ?? type?.Height ?? 0)}mm";
    }

    // ---- site works, fencing and soft landscaping ------------------------------------------------------

    /// <summary>The tangent of 15°: where NRM2's site works and filling part slopes from steeper ones.</summary>
    private static readonly double Steep = Math.Tan(15 * Math.PI / 180);

    /// <summary>
    /// How a surface lies, as NRM2's site works sort it, by its rise over its run at its steepest: level and to falls only (1) - up to 1 in 40,
    /// what a paving falls to drain - to falls, crossfalls and slopes not over 15° (2), and steeper (3).
    /// </summary>
    private static int Lie(double? rise) => rise is not { } slope || slope <= 1.0 / 40 + 1e-9 ? 1 : slope <= Steep ? 2 : 3;

    private static string LieSaid(int lie) => lie switch
    {
        1 => "level and to falls only",
        2 => "to falls, crossfalls and slopes not exceeding 15° from horizontal",
        _ => "to slopes exceeding 15° from horizontal"
    };

    /// <summary>
    /// Site works, fencing and soft landscaping (round 261). What the work lays hard - regions and pads of paving, paths, drives and gravel - by what
    /// it is laid as (WS35): coated macadam and asphalt (35.12), gravel (35.13), blocks, flags and setts (35.14), by the area in contact with the base,
    /// a drive as roads and the rest as pavings, by how it lies; in-situ concrete (35.6) by volume; a path 300 wide or less by its length. Not
    /// under the building's floors, nor a pad's where a region is laid over it. Its sub-base as imported filling (5.12), the ground dug for it with
    /// the ground about the building (WS5). Fences by their type and height, and their posts' spacing, height and depth, over all their posts - set
    /// to a curve, on ground sloping over 15°, or no longer than 3 m, said (36.1). Lawns cultivated and turfed (37.1, 37.4); planting beds cultivated
    /// (37.1); trees and shrubs planted by their botanical names and the size they are planted at (37.5 to 37.7). And what is taken up: hard paving
    /// by its thickness and what it is, off site (5.5.3) - its sub-base, which that excludes, dug out as reduced level excavation, as its note 2 has
    /// it - and each fence, a specific item removed (5.5.4).
    /// Round 262: the kerbs and edgings along hard surfaces' free edges (35.1, 35.2); gates (36.5) - in a fence, its opening taken out of its
    /// length - and fences' special supports: their end and corner posts, and the posts gates hang on (36.2), or posts of their own (36.3); a gate
    /// taken down (5.5.4); and where paving is taken up and a lawn or a bed laid over it, the ground made up again with topsoil (5.12).
    /// </summary>
    private static void SiteWorks(BimDocument document, Takeoff take)
    {
        var regions = document.All<GroundRegion>().Where(region => region.Boundary.Count >= 3).ToList();
        var pads = document.All<SitePad>().Where(pad => pad.Boundary.Count >= 3).ToList();
        var floors = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3).ToList();
        var walls = document.All<Wall>().Where(wall => !Phasing.TakenDown(wall)).ToList();
        var plants = Work<Component>(document).Where(plant => document.FindType<ComponentType>(plant.TypeId) is { } type && Plants.IsPlant(type)).ToList();
        IReadOnlyList<Point2D> OutlineOf(Element element) => element is GroundRegion region ? region.Boundary : ((SitePad)element).Boundary;

        // Hard surfaces laid, and taken up: what each is, and where.
        var surfaces = regions.Cast<Element>().Concat(pads).Select(element => (Element: element, Outline: OutlineOf(element), Box: BoundingBox2D.Around(OutlineOf(element)),
            Build: Pavings.Build((ILaidSurface)element))).Where(each => each.Build is not null).ToList();
        var hard = surfaces.Where(each => Phasing.Built(each.Element)).ToList();
        var takenUp = surfaces.Where(each => Phasing.TakenDown(each.Element)).ToList();

        // A hard surface's free edges, mm: those not against the building - its floors, its walls - nor another hard surface, felt for 100 out
        // from the edge every 100 along it.
        bool Held(Element element, Point2D at) =>
            floors.Any(floor => floor.LevelId == element.LevelId && Polygon2D.Contains(floor.Boundary, at))
            || walls.Any(wall => wall.LevelId == element.LevelId && Against(at, wall.Start, wall.End, document.FindType<WallType>(wall.TypeId)?.Width ?? 300))
            || hard.Any(other => other.Element != element && other.Element.LevelId == element.LevelId && at.X >= other.Box.MinX && at.X <= other.Box.MaxX
                                 && at.Y >= other.Box.MinY && at.Y <= other.Box.MaxY && Polygon2D.Contains(other.Outline, at));
        double FreeEdge(Element element, IReadOnlyList<Point2D> outline)
        {
            var free = 0.0;
            for (var i = 0; i < outline.Count; i++)
            {
                var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
                var length = a.DistanceTo(b);
                if (length < 1) continue;
                var outward = new Vector2D((b - a).Y, -(b - a).X) / length;
                var count = Math.Max(1, (int)Math.Ceiling(length / 100 - 1e-9));
                for (var k = 0; k < count; k++)
                    if (!Held(element, a + (b - a) * ((k + 0.5) / count) + outward * 100)) free += length / count;
            }

            return free;
        }

        // What it covers, mm²: not under the building's floors on its level, nor - for a pad - under a region laid over it.
        double Covered(Element element, IReadOnlyList<Point2D> outline)
        {
            double Over(IReadOnlyList<Point2D> other) => PolygonBoolean.Combine(outline, other, BooleanOperation.Intersection).Sum(piece => piece.Area);
            var area = Polygon2D.Area(outline) - floors.Where(floor => floor.LevelId == element.LevelId).Sum(floor => Over(floor.Boundary));
            if (element is SitePad) area -= regions.Where(region => region.LevelId == element.LevelId && Phasing.Built(region) == Phasing.Built(element)).Sum(region => Over(region.Boundary));
            return Math.Max(0, area);
        }

        var paved = false;
        var bare = 0;
        foreach (var element in regions.Cast<Element>().Concat(pads))
        {
            var laid = (ILaidSurface)element;
            var outline = OutlineOf(element);
            var build = Pavings.Build(laid);
            if (Phasing.TakenDown(element))
            {
                if (build is not null) TakenUp(take, element.Id, build, Covered(element, outline));
                continue;
            }

            if (!Phasing.Built(element)) continue;
            var area = Covered(element, outline);
            if (area < 1) continue;
            if (build is not null)
            {
                paved = true;
                var lie = Lie(element is SitePad pad ? pad.Fall > 0 ? 1 / pad.Fall : 0 : GroundRegions.Steepest(document, (GroundRegion)element));
                Paving(take, element, laid.Surface, build, area, lie);

                // Its kerb or edging, along its free edges - straight, as its outline is drawn; excavating for them, and their ends and angles, with
                // them - and a channel laid along a kerb (35.3, round 263).
                if (Pavings.Edge(laid) is { } edge && FreeEdge(element, outline) is var free and >= 1)
                {
                    take.Add(edge.Kerb ? "35.1.1" : "35.2.1", $"{(edge.Kerb ? "Kerbs" : "Edgings")}; {edge.Name}, straight; {edge.Fixing}", "m", free, element.Id);
                    if (edge.Channel is { } channel) take.Add("35.3.1", $"Channels; {channel}, straight; {edge.ChannelFixing}", "m", free, element.Id);
                }

                continue;
            }

            // A lawn, a bed or a hedge laid where paving is taken up: the ground made up again, as deep as the paving went, with topsoil brought in.
            if (laid.Surface is GroundSurface.Lawn or GroundSurface.Planting or GroundSurface.Hedge)
                foreach (var old in takenUp.Where(old => old.Element.LevelId == element.LevelId))
                {
                    var over = PolygonBoolean.Combine(outline, old.Outline, BooleanOperation.Intersection).Sum(piece => piece.Area);
                    if (over < 1) continue;
                    var depth = old.Build!.Depth;
                    var (bed, bedSaid) = Bed(depth);
                    take.Add($"5.12.{bed}.1.1", $"Imported filling; {bedSaid}, {Size(depth)}mm finished thickness; level or to falls; topsoil, to make up the ground where paving is taken up, under {laid.Surface switch { GroundSurface.Lawn => "turfing", GroundSurface.Hedge => "hedges", _ => "planting beds" }}",
                        "m3", over * depth, element.Id);
                }

            switch (laid.Surface)
            {
                case GroundSurface.Lawn:
                    take.Add("37.1.1.1", "Cultivating; 150mm deep; to a fine tilth; for turfing", "m2", area, element.Id);
                    take.Add("37.4.1", "Turfing; cultivated turf, 25mm thick", "m2", area, element.Id);
                    break;
                case GroundSurface.Planting:
                {
                    take.Add("37.1.1.1", "Cultivating; 300mm deep; to a fine tilth; planting beds", "m2", area, element.Id);
                    var bed = (GroundRegion)element;

                    // What it is planted with, by area, so many to the square metre (37.9, round 263) - besides what is drawn in it.
                    if (bed.PlantedWith.Length > 0)
                    {
                        take.Add("37.9.1.7", $"Plants; {bed.PlantedWith}; {(bed.PlantSize.Length > 0 ? bed.PlantSize : "size at planting not given")}, {Plantings.Density(bed).ToString("0.#", CultureInfo.InvariantCulture)} per m2", "m2", area, element.Id);
                        if (bed.PlantSize.Length == 0)
                            take.NotMeasured.Add($"Planting bed of {bed.PlantedWith}: the size its plants go in at is not given - give its Size at Planting to describe them (37.9)");
                    }
                    else if (!plants.Any(plant => plant.LevelId == element.LevelId && Polygon2D.Contains(outline, plant.Location))) bare++;
                    break;
                }

                case GroundSurface.Hedge:
                {
                    // A hedge: its strip cultivated, and its plants by its length - their size, how far apart and in how many rows (37.8, round 263).
                    var hedge = (GroundRegion)element;
                    take.Add("37.1.1.1", "Cultivating; 300mm deep; to a fine tilth; for hedges", "m2", area, element.Id);
                    take.Add("37.8.1.5", $"Hedge plants; {(hedge.PlantedWith.Length > 0 ? hedge.PlantedWith : "botanical name not given")}; {(hedge.PlantSize.Length > 0 ? hedge.PlantSize : "size at planting not given")}, {Plantings.SetOut(hedge)}",
                        "m", Plantings.Length(hedge), element.Id);
                    if (hedge.PlantedWith.Length == 0 || hedge.PlantSize.Length == 0)
                        take.NotMeasured.Add($"A hedge {Size(Plantings.Length(hedge) / 1000)}m long: its plants' {(hedge.PlantedWith.Length == 0 && hedge.PlantSize.Length == 0 ? "botanical name and size at planting are" : hedge.PlantedWith.Length == 0 ? "botanical name is" : "size at planting is")} not given - give {(hedge.PlantedWith.Length == 0 && hedge.PlantSize.Length == 0 ? "them" : "it")} in Properties to describe them (37.8)");
                    break;
                }
            }
        }

        if (paved) take.NotMeasured.Add("Paving accessories (35.4): none are drawn, so none are measured");
        if (bare > 0)
            take.NotMeasured.Add($"Planting beds: {bare} with nothing said or drawn planted in {(bare == 1 ? "it" : "them")} - give what {(bare == 1 ? "it is" : "each is")} Planted With in Properties, its size and how many to the m², or place the shrubs (37.9)");

        // Trees and shrubs planted: by their botanical names and the size they go in at.
        foreach (var plant in plants)
        {
            var type = document.FindType<ComponentType>(plant.TypeId)!;
            var named = !string.IsNullOrWhiteSpace(type.BotanicalName);
            var sized = !string.IsNullOrWhiteSpace(type.NurserySize);
            var (rule, what) = type.Form == ComponentForm.Shrub ? ("37.7.1.3", "Shrubs") : sized && Plants.Young(type.NurserySize) ? ("37.6.1.3", "Young nursery stock trees") : ("37.5.1.1", "Trees");
            take.Add(rule, $"{what}; {(named ? type.BotanicalName : type.Name)}; {(sized ? type.NurserySize : "size at planting not given")}", "nr", 1, plant.Id);
            if (!named || !sized)
                take.NotMeasured.Add($"{type.Name}: planted, but its {(!named && !sized ? "botanical name and size at planting are" : !named ? "botanical name is" : "size at planting is")} not given - give {(!named && !sized ? "them" : "it")} on its type to describe what is planted (37.5 to 37.7)");
        }

        Fencing(document, take);
    }

    /// <summary>Whether a point is against a wall's line: square to it within its length - not round its end - and no further off it than it is thick.</summary>
    private static bool Against(Point2D at, Point2D start, Point2D end, double thick)
    {
        var along = end - start;
        var squared = along.Dot(along);
        if (squared < 1) return false;
        var t = (at - start).Dot(along) / squared;
        return t > 0 && t < 1 && Math.Abs((at - start).Cross(along)) / Math.Sqrt(squared) <= thick;
    }

    /// <summary>The bed NRM 2 5.12's first level puts a filling of this thickness in: blinding to 50, beds to 500, and over.</summary>
    private static (int Bed, string Said) Bed(double thickness) => thickness <= 50 ? (1, "blinding bed not exceeding 50mm thick")
        : thickness <= 500 ? (2, "beds and voids over 50mm but not exceeding 500mm thick") : (3, "beds and voids exceeding 500mm thick");

    /// <summary>How far a gate's side, or a fence's end, may be from the fence it hangs on or meets, mm.</summary>
    private const double GateReach = 300, Meets = 100;

    /// <summary>
    /// Fences put up - by their type, height and posts, over all their posts (36.1) - and taken down (5.5.4); their gates (36.5), each in a fence
    /// taking its opening out of the fence's length - out of both, standing where two meet - each side hung on a gate post of the fence there, or
    /// at the end of one beside it, or else on an independent post (36.3); and each fence's special supports, extra over it: a post at each free
    /// end, at each corner - where it turns more than 10°, or meets another but for running straight on from its end - and each side of a gate
    /// (36.2) (round 262).
    /// </summary>
    private static void Fencing(BimDocument document, Takeoff take)
    {
        var fences = new List<(Railing Railing, RailingType Type, IReadOnlyList<(Point2D From, Point2D To, bool Curved)> Pieces)>();
        foreach (var railing in document.All<Railing>())
        {
            var type = Railings.TypeOf(document, railing);
            if (type.Use != RailingUse.Fence) continue;
            var length = Railings.Length(railing);
            if (length < 1) continue;
            if (Phasing.TakenDown(railing))
                take.Add("5.5.4.1", $"Site preparation; remove specific items; fence, {type.Name}, {Size(type.Height)}mm high, {(Nearest10(length) / 1000).ToString("0.00", CultureInfo.InvariantCulture)}m long; off site", "nr", 1, railing.Id);
            else if (Phasing.Built(railing))
                fences.Add((railing, type, Railings.Pieces(railing)));
        }

        double Distance(IReadOnlyList<(Point2D From, Point2D To, bool Curved)> pieces, Point2D at) =>
            pieces.Count == 0 ? double.MaxValue : pieces.Min(piece => Line2D.DistanceFromSegment(at, piece.From, piece.To));

        // Gates: taken down, as specific items; standing, each taking its opening out of whatever fence it stands in; put up, hung on that fence's
        // gate posts, or between the fences ending at its sides, or on its own.
        var gaps = new Dictionary<(Guid Fence, int Piece), double>();
        var gatePosts = new List<Point2D>();
        foreach (var gate in document.All<Component>())
        {
            if (document.FindType<ComponentType>(gate.TypeId) is not { Form: ComponentForm.Gate } type) continue;
            if (Phasing.TakenDown(gate))
            {
                take.Add("5.5.4.1", $"Site preparation; remove specific items; gate, {type.Name}, {Size(type.Height)}mm high, {Size(type.Width)}mm wide; off site", "nr", 1, gate.Id);
                continue;
            }

            var level = fences.Where(fence => fence.Railing.LevelId == gate.LevelId).ToList();
            foreach (var (railing, _, pieces) in level)
                for (var i = 0; i < pieces.Count; i++)
                    if (Railings.GateTakes(gate, type.Width / 2, pieces[i].From, pieces[i].To) is var taken and > 0)
                        gaps[(railing.Id, i)] = gaps.GetValueOrDefault((railing.Id, i)) + taken;

            if (!Phasing.Built(gate)) continue;
            take.Add("36.5.1.1", $"Gates; {type.Name}; {Size(type.Height)}mm high, {Size(type.Width)}mm wide", "nr", 1, gate.Id);
            foreach (var side in new[] { gate.Location - gate.Across * (type.Width / 2), gate.Location + gate.Across * (type.Width / 2) })
            {
                var hung = level.Where(fence => Distance(fence.Pieces, side) <= Railings.GateOff).OrderBy(fence => Distance(fence.Pieces, side)).FirstOrDefault();
                if (hung.Railing is null)
                    hung = level.Where(fence => fence.Railing.Path.Count >= 2 && !fence.Railing.Closed)
                        .Where(fence => Math.Min(fence.Railing.Path[0].DistanceTo(side), fence.Railing.Path[^1].DistanceTo(side)) <= GateReach)
                        .OrderBy(fence => Math.Min(fence.Railing.Path[0].DistanceTo(side), fence.Railing.Path[^1].DistanceTo(side))).FirstOrDefault();
                if (hung.Railing is not null)
                {
                    take.Add("36.2.1.3", $"{Special(hung.Type)}; integral gate posts", "nr", 1, gate.Id);
                    gatePosts.Add(side);
                }
                else
                {
                    var (size, depth) = type.Width > 1800 ? (150, 750) : (100, 600);
                    take.Add("36.3.1", $"Independent gate posts; {size}mm, {Size(type.Height)}mm high, {depth}mm deep", "nr", 1, gate.Id);
                }
            }
        }

        // Each fence over all its posts, its gates' openings out of it; then its end and corner posts, each once where fences meet.
        var corners = new List<Point2D>();
        // Each open fence's two ends, and the way it runs from each.
        var ends = new List<(Railing Railing, Point2D At, Vector2D Way)>();
        foreach (var fence in fences.Select(fence => fence.Railing).Where(fence => !fence.Closed))
        {
            var curves = Railings.Curves(fence);
            if (curves.Count == 0) continue;
            ends.Add((fence, curves[0].Start, curves[0].TangentAt(0).NormalisedOrDefault(Vector2D.UnitX)));
            ends.Add((fence, curves[^1].End, -curves[^1].TangentAt(curves[^1].Length).NormalisedOrDefault(Vector2D.UnitX)));
        }
        foreach (var (railing, type, pieces) in fences)
        {
            var length = pieces.Sum(piece => piece.From.DistanceTo(piece.To));
            var described = $"Fencing; {type.Name}; {Size(type.Height)}mm high; posts {Size(type.PostSize)}mm at not more than {Size(type.PostSpacing)}mm centres, {Size(type.Height)}mm high, {Size(type.PostDepth)}mm deep";
            var runs = Enumerable.Range(0, pieces.Count).GroupBy(i => (pieces[i].Curved,
                Sloping: Math.Abs(Railings.Base(document, railing, pieces[i].To) - Railings.Base(document, railing, pieces[i].From)) > Steep * pieces[i].From.DistanceTo(pieces[i].To)));
            foreach (var run in runs)
            {
                var (level, said) = run.Key.Curved ? (".1", "; set to curve but straight between posts") : run.Key.Sloping ? (".3", "; ground sloping over 15° from horizontal") : length <= 3000 ? (".4", "; lengths not exceeding 3m") : (string.Empty, string.Empty);
                var net = run.Sum(i => Math.Max(0, pieces[i].From.DistanceTo(pieces[i].To) - gaps.GetValueOrDefault((railing.Id, i))));
                take.Add($"36.1.1.1{level}", described + said, "m", net, railing.Id);
            }

            // Where it turns: between each of its lengths and the next, and round from its last to its first where it closes.
            var curves = Railings.Curves(railing);
            var joints = Enumerable.Range(0, Math.Max(0, curves.Count - (railing.Closed ? 0 : 1)));
            foreach (var i in joints)
            {
                var (a, b) = (curves[i], curves[(i + 1) % curves.Count]);
                var turn = Math.Acos(Math.Clamp(a.TangentAt(a.Length).NormalisedOrDefault(Vector2D.UnitX).Dot(b.TangentAt(0).NormalisedOrDefault(Vector2D.UnitX)), -1, 1));
                if (turn > Math.PI / 18 && Corner(b.Start)) take.Add("36.2.1.2", $"{Special(type)}; angle or corner posts", "nr", 1, railing.Id);
            }

            if (railing.Closed || curves.Count == 0) continue;
            foreach (var (_, end, inward) in ends.Where(each => each.Railing == railing))
            {
                if (gatePosts.Any(post => post.DistanceTo(end) <= GateReach)) continue;
                var meets = fences.Any(other => other.Railing != railing && other.Railing.LevelId == railing.LevelId && Distance(other.Pieces, end) <= Meets);
                if (!meets) take.Add("36.2.1.1", $"{Special(type)}; end posts", "nr", 1, railing.Id);

                // Running straight on from another's end, one fence drawn in two: a post of its run, not a special support.
                else if (ends.Any(other => other.Railing != railing && other.Railing.LevelId == railing.LevelId && other.At.DistanceTo(end) <= Meets
                                           && other.Way.Dot(-inward) >= Math.Cos(Math.PI / 18))) continue;
                else if (Corner(end)) take.Add("36.2.1.2", $"{Special(type)}; angle or corner posts", "nr", 1, railing.Id);
            }
        }

        // A corner counted once, however many fences meet at it.
        bool Corner(Point2D at)
        {
            if (corners.Any(corner => corner.DistanceTo(at) <= Meets)) return false;
            corners.Add(at);
            return true;
        }
    }

    /// <summary>NRM 2 36.2's special supports of a fence, extra over it: of its type, as big, high and deep as its posts.</summary>
    private static string Special(RailingType type) =>
        $"Extra over fencing for special supports; {type.Name}; {Size(type.PostSize)}mm, {Size(type.Height)}mm high, {Size(type.PostDepth)}mm deep";

    /// <summary>A hard surface laid: what it is laid as, by the area in contact with its base - a path 300 wide or less by its length - and its sub-base.</summary>
    private static void Paving(Takeoff take, Element element, GroundSurface surface, PavingBuild build, double area, int lie)
    {
        var narrow = element is GroundRegion { PathLine.Count: >= 2 } path && path.PathWidth <= 300 + 1e-6 ? path : null;
        var (width, widthSaid, unit, amount) = narrow is null
            ? (1, "over 300mm wide", "m2", area)
            : (2, $"not exceeding 300mm wide, {Mm(narrow.PathWidth)}mm wide", "m", Approaches.Length(narrow.PathLine));
        var (use, useSaid) = surface == GroundSurface.Driveway ? (1, "roads") : (2, "pavings");
        var thick = Size(build.Thickness);
        switch (build.Kind)
        {
            case PavingKind.Units:
                var bedding = build.Bedding > 0 ? $"bedding {Size(build.Bedding)}mm thick, {build.BeddingName}" : "no bedding";
                take.Add($"35.14.{width}.{use}.{lie + 1}", $"Interlocking brick and blocks, slabs, bricks, blocks, setts and cobbles; {build.Name}, {thick}mm thick; {widthSaid}; {useSaid}; {bedding}; {LieSaid(lie)}; excavation and disposal measured separately (work section 5)",
                    unit, amount, element.Id);
                break;
            case PavingKind.Macadam:
                take.Add($"35.12.{width}.{use}.{lie}", $"Coated macadam and asphalt; {widthSaid}, {thick}mm thick; {useSaid}; {build.Name}; {LieSaid(lie)}", unit, amount, element.Id);
                break;
            case PavingKind.Gravel:
                take.Add($"35.13.{width}.{use}.{lie}", $"Gravel, hoggin and woodchip; {widthSaid}, {thick}mm thick; {useSaid}; {build.Name}; {LieSaid(lie)}", unit, amount, element.Id);
                break;
            default:
                take.Add("35.6", $"In-situ concrete, as work section 11 measures it; {build.Name}; horizontal work {(build.Thickness <= 300 ? "not exceeding" : "exceeding")} 300mm thick, {thick}mm thick; in {useSaid}",
                    "m3", area * build.Thickness, element.Id);
                break;
        }

        if (build.SubBase <= 0) return;
        var (bed, bedSaid) = Bed(build.SubBase);
        var lies = lie switch { 1 => "level or to falls", 2 => "sloping not exceeding 15° from horizontal", _ => "sloping over 15° from horizontal" };
        take.Add($"5.12.{bed}.{lie}.1", $"Imported filling; {bedSaid}, {Size(build.SubBase)}mm finished thickness; {lies}; {Pavings.SubBaseName}, under {useSaid}", "m3", area * build.SubBase, element.Id);
    }

    /// <summary>Hard paving taken up, off site - so thick, its bedding with it (5.5.3) - and its sub-base, which that excludes, dug out to reduce levels and taken away.</summary>
    private static void TakenUp(Takeoff take, Guid from, PavingBuild build, double area)
    {
        if (area < 1) return;
        take.Add("5.5.3.2", $"Site preparation; remove hard surface paving, {Size(build.Thickness + build.Bedding)}mm thick; {build.Name}; off site", "m2", area, from);
        if (build.SubBase <= 0) return;
        take.Add("5.6.1.1", $"Excavation; bulk excavation to reduce levels, the sub-base of paving taken up, {Size(build.SubBase)}mm thick, not exceeding 2m deep", "m3", area * build.SubBase, from, takenDown: true);
        take.Add("5.9.2", "Disposal; excavated material off site", "m3", area * build.SubBase, from, takenDown: true);
    }
}
