using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// Where a home's smoke and carbon monoxide alarms go.
///
/// In the UK, Approved Document B (Volume 1, 1.1) asks at least Grade D2 Category LD3 of BS 5839-6: a
/// smoke alarm in the circulation spaces - the hall and each landing - on every storey. In the US, the
/// IRC (R314.3, 2021; R310 in 2024): a smoke alarm in each sleeping room, outside each sleeping area -
/// within 21 ft of each bedroom's door along the way there, by NFPA 72 (29.8.1.1) - and on each storey;
/// and a carbon monoxide alarm outside each sleeping area where the home has a fuel-burning appliance or
/// an attached garage (R315.3). An apartment building's units each as a home; its common parts, and a US
/// building other than a home, have a fire alarm system (Architecture.FireAlarmSystem, round 250).
/// </summary>
public static class AlarmSiting
{
    private static readonly string[] Circulation = { "hall", "landing", "corridor", "lobby", "foyer", "entry", "stair" };

    private static bool Is(BimDocument document, Component component, params ComponentForm[] forms) =>
        document.FindType<ComponentType>(component.TypeId) is { } type && forms.Contains(type.Form);

    /// <summary>Whether the alarms are being designed: an alarm, a board or a circuit is in the model.</summary>
    private static bool Designed(BimDocument document) =>
        document.All<Component>().Any(component => Is(document, component, ComponentForm.SmokeAlarm, ComponentForm.HeatAlarm, ComponentForm.CarbonMonoxideAlarm, ComponentForm.ConsumerUnit));

    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        if (!Designed(document)) yield break;
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var smoke = document.All<Component>().Where(component => Is(document, component, ComponentForm.SmokeAlarm)).ToList();
        var carbon = document.All<Component>().Where(component => Is(document, component, ComponentForm.CarbonMonoxideAlarm)).ToList();
        // A home's rooms only: a building other than a dwelling has a fire detection and alarm system to BS 5839-1 (Architecture.Alarms, round 118).
        var rooms = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && (us ? Domestic.Home(document, entry.Room) && !FireAlarmSystem.Reaches(document, entry.Room) : Domestic.Rules(document, entry.Room))).ToList();
        bool Has(Room room, IReadOnlyList<Component> alarms) => alarms.Any(alarm => RoomsOf.Holds(document, room, rooms.First(entry => entry.Room == room).Boundary.Polygon, alarm));
        bool Circulating(Room room) => Circulation.Any(room.Name.ToLowerInvariant().Contains) && !Ventilation.WetByName(room.Name);
        bool Bedroom(Room room, IReadOnlyList<Geometry.Point2D> outline) => room.Name.Contains("bed", StringComparison.OrdinalIgnoreCase) || Bedrooms.Of(document, room, outline) is not null;

        foreach (var storey in rooms.GroupBy(entry => (entry.Room.LevelId, Home: us ? Dwellings.Of(entry.Room).ToUpperInvariant() : string.Empty)))
        {
            var halls = storey.Where(entry => Circulating(entry.Room)).ToList();
            var level = document.FindLevel(storey.Key.LevelId)?.Name ?? "a storey";
            if (!us)
            {
                foreach (var (room, _) in halls.Where(entry => !Has(entry.Room, smoke)))
                    yield return new MepProblem(room, "no smoke alarm - Approved Document B (1.1) asks at least Grade D2 Category LD3: a smoke alarm in the circulation spaces on every storey");
                if (halls.Count == 0 && !storey.Any(entry => Has(entry.Room, smoke)))
                    yield return new MepProblem(storey.First().Room, $"no smoke alarm on {level} - Approved Document B (1.1) asks a smoke alarm on every storey");
                continue;
            }

            var bedrooms = storey.Where(entry => Bedroom(entry.Room, entry.Boundary.Polygon)).ToList();
            foreach (var (room, _) in bedrooms.Where(entry => !Has(entry.Room, smoke)))
                yield return new MepProblem(room, $"no smoke alarm - {(Apartments.Applies(document) ? "IBC 907.2.11.2" : "IRC R314.3")} puts a smoke alarm in each sleeping room");

            // Outside each: by its door's way where it has one (round 250), else anywhere on the storey out of the bedrooms and bathrooms.
            var code = Apartments.Applies(document) ? "IBC 907.2.11.2" : "IRC R314.3";
            var outside = storey.Any(entry => !Bedroom(entry.Room, entry.Boundary.Polygon) && !HouseholdAlarms.Bath(document, entry.Room, entry.Boundary.Polygon) && Has(entry.Room, smoke));
            foreach (var (room, _) in bedrooms)
                if (HouseholdAlarms.Outside(document, room, code) is { } said)
                    yield return new MepProblem(room, said);
                else if (!outside && RoomWays.On(document, room.LevelId).DoorsOf(room).All(door => door.Other is null) && !smoke.Any(alarm => alarm.LevelId == room.LevelId && RoomsOf.Containing(document, room.LevelId, alarm.Location) is null))
                    yield return new MepProblem(room, $"no smoke alarm outside it - {code} puts one outside each sleeping area, in the vicinity of the bedrooms");
            // A split level with no door between it and the level half a storey up: that level's alarm does for it (R314.3 item 3, round 143).
            var coveredFromAbove = SplitLevels.CoveredFrom(document, storey.Key.LevelId) is { } over
                                   && smoke.Any(alarm => alarm.LevelId == over.Id);
            if (!storey.Any(entry => Has(entry.Room, smoke)) && !coveredFromAbove)
                yield return new MepProblem(storey.First().Room, $"no smoke alarm on {level} - IRC R314.3 puts one on each storey, a split level's upper level's alarm doing for the level half a storey below it with no door between");

            // Carbon monoxide: with a fuel-burning appliance or an attached garage.
            var fuel = document.All<Component>().Any(component => MepSystems.ConnectorsOf(document, component).Any(connector => connector.Kind == SystemKind.Gas && !connector.Feeds))
                       || rooms.Any(entry => entry.Room.Name.Contains("garage", StringComparison.OrdinalIgnoreCase));
            if (fuel && bedrooms.Count > 0 && !storey.Any(entry => !Bedroom(entry.Room, entry.Boundary.Polygon) && Has(entry.Room, carbon)))
                yield return new MepProblem(halls.FirstOrDefault().Room ?? bedrooms[0].Room,
                    "no carbon monoxide alarm outside the bedrooms - IRC R315.3 asks one outside each sleeping area of a home with a fuel-burning appliance or an attached garage");
        }
    }
}
