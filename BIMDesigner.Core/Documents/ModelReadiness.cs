using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Documents;

/// <summary>
/// One thing a model is checked for (round 185): its domain - where it is, the structure, the enclosure, the services, its data - what is checked, so many
/// ready of so many, and what is not, by name and as elements to go to.
/// </summary>
public sealed record ReadinessCheck(string Domain, string Name, int Ready, int Of, IReadOnlyList<string> Missing, IReadOnlyList<Element> Elements, string Why)
{
    /// <summary>The share ready: all of it where there is nothing to check.</summary>
    public double Share => Of == 0 ? 1 : (double)Ready / Of;
}

/// <summary>The checks, and the share ready in each domain and overall: each check's share counted alike, a domain with nothing to check left out.</summary>
public sealed record ReadinessReport(IReadOnlyList<ReadinessCheck> Checks)
{
    public static readonly IReadOnlyList<string> Domains = new[] { ModelReadiness.Where, ModelReadiness.Structure, ModelReadiness.Enclosure, ModelReadiness.Services, ModelReadiness.Data };

    /// <summary>A domain's share ready; null where it has nothing to check.</summary>
    public double? ShareOf(string domain)
    {
        var counted = Checks.Where(check => check.Domain == domain && check.Of > 0).ToList();
        return counted.Count == 0 ? null : counted.Average(check => check.Share);
    }

    public double Overall
    {
        get
        {
            var shares = Domains.Select(ShareOf).OfType<double>().ToList();
            return shares.Count == 0 ? 1 : shares.Average();
        }
    }
}

/// <summary>
/// How ready a model's data is to be handed on - to be priced, to go to IFC and COBie, to be built from - in the five domains the LOD 300 audit looked at (round 185):
/// <list type="bullet">
/// <item>where it is: placed on the earth by its map coordinates and site, and the project named, numbered, its client and its address said;</item>
/// <item>the structure: each steel beam's end framing into a column or beam and each steel column on a pad with its joint; each concrete beam, structural column
/// and slab with its bars;</item>
/// <item>the enclosure: each type of wall, door, window, floor, roof, ceiling, curtain wall, stair and ramp in use saying its fire rating - a period, or Not rated;</item>
/// <item>the services: each pipe and duct in a named system, each fitting with connections in a system or circuit;</item>
/// <item>the data: each type in use classified, each fitting, piece of furniture and equipment saying what it is made of, each room named and numbered, each door and window marked.</item>
/// </list>
/// Only what the model holds is counted: a model with no steel is not marked down for its steel's joints.
/// </summary>
public static class ModelReadiness
{
    public const string Where = "A Where it is", Structure = "B Structure", Enclosure = "C Enclosure", Services = "D Services", Data = "E Data";

    /// <summary>The model's readiness as it now stands.</summary>
    public static ReadinessReport Of(BimDocument document)
    {
        var checks = new List<ReadinessCheck>();
        var project = document.ProjectInformation;

        // Where it is.
        var placed = Georeference.Complete(project);
        checks.Add(new ReadinessCheck(Where, "Placed on the earth", placed ? 1 : 0, 1, placed ? Array.Empty<string>() : new[] { Georeference.Status(project) }, Array.Empty<Element>(),
            "Its map coordinate system, the survey point's easting and northing, the site's latitude and longitude, set in the project's Properties"));
        var identity = new (string Name, string Value)[] { ("name", project.Name == "Untitled Project" ? string.Empty : project.Name), ("number", project.Number), ("client", project.Client), ("address", project.Address) };
        checks.Add(new ReadinessCheck(Where, "Project named, numbered, its client and address", identity.Count(each => each.Value.Trim().Length > 0), identity.Length,
            identity.Where(each => each.Value.Trim().Length == 0).Select(each => $"its {each.Name}").ToList(), Array.Empty<Element>(), "Set in the project's Properties"));

        // The structure.
        var ends = new List<(Element Member, string What, bool Given)>();
        foreach (var beam in document.All<Beam>().Where(beam => beam.Usage != BeamUsage.Brace && Beams.TypeOf(document, beam) is { Section: BeamSection.IBeam, Material: BeamMaterial.Steel }))
        {
            if (Beams.HeldBy(document, beam, true) is not null) ends.Add((beam, $"{Reinforcement.MemberLabel(document, beam)}'s start", beam.StartJoint.Length > 0));
            if (Beams.HeldBy(document, beam, false) is not null) ends.Add((beam, $"{Reinforcement.MemberLabel(document, beam)}'s end", beam.EndJoint.Length > 0));
        }

        foreach (var column in document.All<Column>().Where(column => SteelJoints.IsSteel(document, column) && Footings.Under(document, column) is not null))
            ends.Add((column, $"{Reinforcement.MemberLabel(document, column)}'s base", column.BasePlate.Length > 0));
        checks.Add(Counted(Structure, "Steel beams' ends and columns' feet with their joints", ends.Select(each => (each.Member, each.What, each.Given)).ToList(),
            "Give Steel Joints in the Structural Analysis window, or write each in the member's Properties"));

        var concrete = new List<(Element Member, string What, bool Given)>();
        foreach (var beam in document.All<Beam>().Where(beam => Reinforcement.IsConcrete(document, beam)))
            concrete.Add((beam, Reinforcement.MemberLabel(document, beam), beam.TopBars.Length > 0 && beam.BottomBars.Length > 0 && beam.Links.Length > 0));
        foreach (var column in document.All<Column>().Where(column => column.Structural && Reinforcement.IsConcrete(document, column)))
            concrete.Add((column, Reinforcement.MemberLabel(document, column), column.Bars.Length > 0 && column.Links.Length > 0));
        foreach (var floor in document.All<Floor>().Where(floor => Reinforcement.IsConcrete(document, floor)))
            concrete.Add((floor, Reinforcement.MemberLabel(document, floor), floor.BottomBars.Length > 0));
        checks.Add(Counted(Structure, "Concrete beams, columns and slabs with their bars", concrete,
            "Give Concrete Bars in the Structural Analysis window, or write them in the member's Properties"));

        // The enclosure: each type in use, as many times as it is used.
        var solid = document.Elements.Where(element => ClashDetective.Solidly(element.Category)).ToList();
        var typesInUse = solid.GroupBy(element => element.TypeId).Select(group => (Type: document.ElementTypes.FirstOrDefault(type => type.Id == group.Key), Elements: group.ToList()))
            .Where(each => each.Type is not null).Select(each => (Type: each.Type!, each.Elements)).ToList();
        var rated = typesInUse.Where(each => FireRatingOf(each.Type) is not null).ToList();
        checks.Add(Typed(Enclosure, "Types of the enclosure saying their fire rating", rated.Select(each => (each.Type, each.Elements, FireRatings.Said(FireRatingOf(each.Type)))).ToList(),
            "A period, or Not rated, in the type's Fire Rating"));

        // The services.
        var runs = document.All<Pipe>().Select(pipe => ((Element)pipe, $"{EnumText.Humanise(pipe.Kind)} pipe", pipe.SystemId is not null))
            .Concat(document.All<Duct>().Select(duct => ((Element)duct, $"{EnumText.Humanise(duct.Kind)} duct", duct.SystemId is not null))).ToList();
        checks.Add(Counted(Services, "Pipes and ducts in a named system", runs, "Pick them and make or join a system"));
        var fittings = document.All<Component>().Where(component => MepSystems.IsFitting(document, component)).Select(component =>
            ((Element)component, document.FindType<ComponentType>(component.TypeId)?.Name ?? "Fitting",
                MepSystems.SystemsOf(document, component).Count > 0 || document.All<MepSystem>().Any(system => system.SourceId == component.Id))).ToList();
        checks.Add(Counted(Services, "Fittings with connections in a system or circuit", fittings, "Pick them and make or join a system, or put them on a circuit"));

        // The data.
        checks.Add(Typed(Data, "Types in use classified", typesInUse.Select(each => (each.Type, each.Elements, each.Type.ClassificationCode.Trim().Length > 0)).ToList(),
            $"A code in the type's Classification - {document.Classification.System} to start with"));
        var products = typesInUse.Where(each => each.Type is ComponentType component && ComponentMaterials.IsProduct(component.Form)).ToList();
        checks.Add(Typed(Data, "Fittings, furniture and equipment saying what they are made of",
            products.Select(each => (each.Type, each.Elements, ((ComponentType)each.Type).MadeOf.Trim().Length > 0 || ((ComponentType)each.Type).MaterialId != Guid.Empty)).ToList(),
            "Made Of, or a Material, in the type's Edit Type"));
        var rooms = document.All<Room>().Select(room => ((Element)room, room.Number.Length > 0 ? $"Room {room.Number}" : room.Name,
            room.Number.Trim().Length > 0 && room.Name.Trim().Length > 0 && room.Name != "Room")).ToList();
        checks.Add(Counted(Data, "Rooms named and numbered", rooms, "A name and a number in the room's Properties"));
        var openings = document.Elements.Where(element => element is Door or Window).Select(element =>
            (element, document.ElementTypes.FirstOrDefault(type => type.Id == element.TypeId)?.Name ?? (element is Door ? "Door" : "Window"), element.Mark.Trim().Length > 0)).ToList();
        checks.Add(Counted(Data, "Doors and windows marked", openings, "A mark in each one's Properties"));

        return new ReadinessReport(checks);
    }

    /// <summary>A type's fire rating where it is a type of the enclosure; null for any other.</summary>
    public static string? FireRatingOf(ElementType type) => type switch
    {
        WallType wall => wall.FireRating,
        OpeningType opening => opening.FireRating,
        SlabType slab => slab.FireRating,
        CurtainWallType curtain => curtain.FireRating,
        StairType stair => stair.FireRating,
        RampType ramp => ramp.FireRating,
        _ => null
    };

    private static ReadinessCheck Counted(string domain, string name, IReadOnlyList<(Element Element, string What, bool Ready)> items, string why) =>
        new(domain, name, items.Count(item => item.Ready), items.Count, items.Where(item => !item.Ready).Select(item => item.What).ToList(),
            items.Where(item => !item.Ready).Select(item => item.Element).Distinct().ToList(), why);

    private static ReadinessCheck Typed(string domain, string name, IReadOnlyList<(ElementType Type, List<Element> Elements, bool Ready)> items, string why) =>
        new(domain, name, items.Count(item => item.Ready), items.Count, items.Where(item => !item.Ready).Select(item => $"{item.Type.Name} ({item.Elements.Count} used)").ToList(),
            items.Where(item => !item.Ready).SelectMany(item => item.Elements).ToList(), why);
}
