using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A food business's kitchens - a restaurant's, a cafe's, a takeaway's, a pub's, a hotel's, a canteen's (round 172).
///
/// A food business: a building other than a home whose type says it serves food - a restaurant, cafe, takeaway, pub, bar, canteen, diner,
/// bistro or hotel - or one with a commercial kitchen's cooking in it: a fryer, a combination oven, an extract canopy, a commercial range. Its
/// kitchens: a room used as one or named a kitchen, servery, scullery, wash-up or preparation room, or with a commercial kitchen's cooking in
/// it.
///
/// Approved Document H 2.21: drainage serving kitchens in commercial hot food premises fitted with a grease separator to BS EN 1825-1, or
/// other effective means of grease removal. Each sink and dishwasher in such a kitchen: a grease separator under it - a Grease Separator
/// component within 1.5 m of it on its storey - or on its drain, within 600 of a pipe on its way to the outfall past the separator's own size;
/// where its drain is not drawn, one somewhere in the model. Regulation (EC) No 852/2004 as retained, Annex II Chapter I 4: washbasins for
/// cleaning hands, the facilities for washing food apart from them - a kitchen with a sink in it wants a basin in it too. Lavatories not opening
/// into rooms where food is handled (Chapter I 3) are the Workplace Regulations' check already (L24 205).
///
/// Not done: the separator's size by BS EN 1825-2, not to hand; Chapter II's surfaces, ventilation and temperature-controlled storage;
/// Approved Document B's and DW172's kitchen extract ductwork; a takeaway's planning use class.
/// </summary>
public static class FoodPremises
{
    private static readonly string[] FoodWords = { "restaurant", "cafe", "café", "takeaway", "take-away", "pub", "bar", "canteen", "diner", "bistro", "hotel", "brasserie", "eatery", "food" };

    private static readonly string[] KitchenWords = { "kitchen", "servery", "scullery", "wash-up", "wash up", "preparation", "prep room" };

    /// <summary>A commercial kitchen's cooking: a fryer, a combination oven, an extract canopy, or a range named commercial.</summary>
    public static bool Commercial(ComponentType type) =>
        type.Form is ComponentForm.Fryer or ComponentForm.CombiOven or ComponentForm.ExtractCanopy
        || type.Form == ComponentForm.Cooker && type.Name.Contains("commercial", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the project is a food business: a building other than a home serving food by its type, or with a commercial kitchen's cooking in it.</summary>
    public static bool Business(BimDocument document)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs() || FireDesign.UseOf(document) is BuildingUse.House or BuildingUse.Flats) return false;
        var words = document.ProjectInformation.BuildingType.ToLowerInvariant().Split(new[] { ' ', ',', '-', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
        return words.Any(word => FoodWords.Contains(word))
               || document.All<Component>().Any(piece => document.FindType<ComponentType>(piece.TypeId) is { } type && Commercial(type));
    }

    /// <summary>A food business's kitchen: a room used as one, or named a kitchen, servery, scullery or preparation room, or with commercial cooking in it.</summary>
    private static bool Kitchen(BimDocument document, Room room, IReadOnlyList<Point2D> outline, IReadOnlyList<ComponentType> fittings) =>
        Lighting.KindOf(document, room, outline) == LitRoom.Kitchen
        || KitchenWords.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase))
        || fittings.Any(Commercial);

    /// <summary>What a food business's kitchens fall short of: a grease separator on each sink's and dishwasher's drain (AD H 2.21), a basin for hands beside the sinks (852/2004 Annex II I 4).</summary>
    public static IReadOnlyList<(Element Element, string Said)> Problems(BimDocument document)
    {
        if (!Business(document)) return Array.Empty<(Element, string)>();
        var separators = document.All<Component>().Where(piece => document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.GreaseSeparator).ToList();
        var networks = document.All<MepSystem>().Where(system => system.Kind == SystemKind.Foul).Select(system => PipeNetworks.Trace(document, system)).ToList();
        var found = new List<(Element, string)>();

        foreach (var room in document.All<Room>())
        {
            if (room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3) continue;
            var pieces = document.All<Component>()
                .Where(piece => piece.LevelId == room.LevelId && Polygon2D.Contains(boundary.Polygon, piece.Location))
                .Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
                .Where(entry => entry.Type is not null)
                .Select(entry => (entry.Piece, Type: entry.Type!))
                .ToList();
            if (!Kitchen(document, room, boundary.Polygon, pieces.Select(entry => entry.Type).ToList())) continue;

            // A basin for washing hands, apart from the sinks food and pots are washed in (852/2004 Annex II Chapter I 4).
            if (pieces.Any(entry => entry.Type.Form == ComponentForm.Sink) && !pieces.Any(entry => entry.Type.Form == ComponentForm.Basin))
                found.Add((room, $"the {room.Name.ToLowerInvariant()} has sinks but no basin for washing hands: Regulation (EC) No 852/2004 (Annex II, Chapter I 4) asks washbasins designated for cleaning hands, the facilities for washing food apart from them - a Basin - Hand Rinse 400 or a wall hung basin by the door."));

            // A grease separator on each sink's and dishwasher's drain (AD H 2.21).
            foreach (var (piece, type) in pieces.Where(entry => entry.Type.Form is ComponentForm.Sink or ComponentForm.Dishwasher))
            {
                if (separators.Any(separator => separator.LevelId == piece.LevelId && separator.Location.DistanceTo(piece.Location) <= 1500)) continue;
                var network = networks.FirstOrDefault(each => each.FirstPipe.ContainsKey(piece));
                if (network is null ? separators.Count > 0 : Drainage.PathOf(network, piece).Any(pipe => separators.Any(separator => Near(document, separator, pipe)))) continue;
                found.Add((piece, network is null
                    ? $"the {type.Name.ToLowerInvariant()} in the {room.Name.ToLowerInvariant()} has no grease separator under it, and there is none in the model: Approved Document H (2.21) asks the drainage serving a commercial hot food kitchen fitted with a grease separator to BS EN 1825-1, or other effective means of grease removal - the Grease Trap - Under Sink 40 l, or the Grease Separator - Below Ground NS 2 on its drain."
                    : $"the {type.Name.ToLowerInvariant()} in the {room.Name.ToLowerInvariant()} drains to the outfall past no grease separator: Approved Document H (2.21) asks the drainage serving a commercial hot food kitchen fitted with a grease separator to BS EN 1825-1, or other effective means of grease removal - one under it, or on its drain."));
            }
        }

        return found;
    }

    /// <summary>Whether a grease separator stands on a pipe: within 600 of it in plan, past its own size.</summary>
    private static bool Near(BimDocument document, Component separator, Pipe pipe) =>
        document.FindType<ComponentType>(separator.TypeId) is { } type
        && Line2D.DistanceFromSegment(separator.Location, pipe.Start, pipe.End) <= Math.Max(type.Width, type.Depth) / 2 + 600;
}
