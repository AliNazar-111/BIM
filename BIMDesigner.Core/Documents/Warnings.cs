using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Documents;

/// <summary>What a warning is about: the model itself, the building regulations, or the services.</summary>
public enum WarningKind
{
    /// <summary>The model drawn wrong: walls one over another, the same thing twice in one place, a room nothing encloses.</summary>
    Model,

    /// <summary>What the project's standard asks that the building falls short of.</summary>
    Regulations,

    /// <summary>What a system of pipes, ducts or wiring falls short of.</summary>
    Services
}

/// <summary>One thing wrong: what kind, its heading among the others like it, what is said of it, and what it is about.</summary>
public sealed record Warning(WarningKind Kind, string Heading, string Said, IReadOnlyList<Element> Elements);

/// <summary>
/// Everything wrong with the model in one list, as the warnings a drawing program keeps: walls
/// drawn over one another, the same thing twice in one place - counted twice in schedules - a room
/// that nothing encloses or that shares its space with another, marks used twice, a door with no
/// wall, an element whose type is gone; then every rule of the project's standard the building
/// falls short of, storey by storey - each fitting's clear space, each door, window, wall, floor,
/// roof edge, chimney, footing and column, each stair, ramp, railing and beam, each room as a
/// bedroom, a kitchen, a bathroom, for its windows, its extract and its alarms, the site - and
/// what each system of services falls short of. Each is what that element's own Properties say.
/// </summary>
public static class Warnings
{
    /// <summary>Walls whose centre lines lie within this of each other, along this much of both, are drawn over one another.</summary>
    private const double Overlapping = 10;

    /// <summary>Every warning in the model: its own, then the regulations', then the services'.</summary>
    public static IReadOnlyList<Warning> Of(BimDocument document)
    {
        using var kept = ModelCache.Begin(document);
        var found = new List<Warning>();
        found.AddRange(ModelProblems(document));
        found.AddRange(Analytical(document));
        found.AddRange(Maintenance(document));
        // A conversion into homes: what regulation 6 does not ask left out - Part M, Part O, Part K of what is retained (round 145).
        found.AddRange(Regulations(document).Where(warning => !Conversion.LeftOut(document, warning)));
        found.AddRange(MepSystems.Problems(document)
            .Select(problem => new Warning(WarningKind.Services, Heading(problem.Element), problem.Text, new[] { problem.Element })));
        return found;
    }

    /// <summary>What a warning about an element goes under: its kind of element.</summary>
    private static string Heading(Element element) => EnumText.Humanise(element.Category);

    private static string NameOf(BimDocument document, Element element) => Coordination.Comparisons.NameOf(document, element);

    /// <summary>Where the analytical model is not joined up or held, and where the loads find nothing to bear on.</summary>
    private static IEnumerable<Warning> Analytical(BimDocument document)
    {
        var model = AnalyticalModel.Of(document);
        if (model.Members.Count == 0 && model.Panels.Count == 0) yield break;
        var loading = StructuralLoading.Of(document, model);
        foreach (var problem in model.Problems.Concat(loading.Problems))
            yield return new Warning(WarningKind.Model, "Analytical model",
                problem.Elements.Count == 0 ? problem.Said : $"{NameOf(document, problem.Elements[0])}: {problem.Said}", problem.Elements);
    }

    /// <summary>Once the home is handed over, the maintenance that has fallen due and not been recorded as done.</summary>
    private static IEnumerable<Warning> Maintenance(BimDocument document)
    {
        if (document.Handover.HandedOver is null) yield break;
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var due in Handover.MaintenancePlan.Overdue(document, today))
            yield return new Warning(WarningKind.Model, "Maintenance overdue",
                $"{due.Asset.Tag} {due.Asset.Name}: {(due.Task.Name.Length > 1 && char.IsUpper(due.Task.Name[1]) ? due.Task.Name : char.ToLowerInvariant(due.Task.Name[0]) + due.Task.Name[1..])} was due on {Handover.MaintenancePlan.Said(due.Next!.Value)} ({due.Task.Often}, by {due.Task.By}).",
                new[] { due.Asset.Element });
    }

    // ---- the model --------------------------------------------------------------------

    /// <summary>The model drawn wrong.</summary>
    public static IEnumerable<Warning> ModelProblems(BimDocument document)
    {
        foreach (var warning in Duplicates(document)) yield return warning;
        foreach (var warning in OverlappingWalls(document)) yield return warning;

        // An inside wall drawn its storey's height up through a sloping roof (round 149).
        foreach (var wall in document.Walls)
            if (WallRules.ThroughRoof(document, wall) is { } through)
                yield return new Warning(WarningKind.Model, "Walls through roofs",
                    $"{NameOf(document, wall)} on {LevelName(document, wall)} stands {Units.FormatLength(through)} up through the roof over it: attach its top to the roof (Attach Top), or lower it.",
                    new Element[] { wall });
        foreach (var warning in RoomProblems(document)) yield return warning;
        foreach (var warning in AreaProblems(document)) yield return warning;

        // Levels and gridlines following a linked model's whose originals have changed.
        foreach (var finding in Coordination.CopyMonitor.Review(document))
            yield return new Warning(WarningKind.Model, Coordination.CopyMonitor.FollowsElements(finding.Datum) ? "Linked elements changed" : "Linked levels and grids changed",
                finding.Said + " Coordination Review moves it to match, accepts it, or stops following it.",
                finding.Datum is Element element ? new[] { element } : Array.Empty<Element>());
        foreach (var warning in DuplicateMarks(document)) yield return warning;

        foreach (var opening in document.All<Opening>().Where(opening => document.Find<Wall>(opening.HostWallId) is null))
            yield return new Warning(WarningKind.Model, "Doors and windows with no wall", $"{NameOf(document, opening)} is in no wall: the wall it was in has gone. Delete it, or Pick New Host.", new Element[] { opening });

        foreach (var element in document.Elements.Where(element => element.TypeId != Guid.Empty && document.FindType<ElementType>(element.TypeId) is null && element is not Group))
            yield return new Warning(WarningKind.Model, "Elements with no type", $"{NameOf(document, element)} on {LevelName(document, element)} is of a type the project no longer has: give it one in Properties.", new[] { element });
    }

    private static string LevelName(BimDocument document, Element element) => document.FindLevel(element.LevelId)?.Name ?? "no storey";

    /// <summary>
    /// The same thing twice in one place: of one kind and one type, on one storey, in one design
    /// option, set out by the same points - a door at the same place along a wall where that wall,
    /// or one over it, runs - at the same height. Schedules and quantities count it twice.
    /// </summary>
    private static IEnumerable<Warning> Duplicates(BimDocument document)
    {
        static long Round(double value) => (long)Math.Round(value);

        string? Place(Element element)
        {
            if (Phasing.IsAnnotation(element.Category) || element is Group or MepSystem or Coordination.ModelLink) return null;
            if (element is Opening opening)
            {
                var along = $"at {Round(opening.DistanceAlongWall)}, {Round(opening.SillHeight)} up";
                return document.Find<Wall>(opening.HostWallId) is { } host
                    ? $"in {Round(host.Start.X)},{Round(host.Start.Y)}-{Round(host.End.X)},{Round(host.End.Y)} {along}"
                    : $"in {opening.HostWallId} {along}";
            }

            var points = ElementTransforms.PlanPoints(element);
            if (points.Count == 0) return null;
            var height = element switch
            {
                Wall wall => $"{Round(wall.GetBaseElevation(document))}-{Round(wall.GetHeight(document))}",
                _ => string.Empty
            };
            return string.Join(";", points.Select(point => $"{Round(point.X)},{Round(point.Y)}").Order(StringComparer.Ordinal)) + "|" + height;
        }

        var alike = document.Elements
            .Select(element => (Element: element, Place: Place(element)))
            .Where(entry => entry.Place is not null)
            .GroupBy(entry => (entry.Element.GetType(), entry.Element.TypeId, entry.Element.LevelId, entry.Element.DesignOptionId, entry.Place));
        foreach (var group in alike.Where(group => group.Count() > 1))
        {
            var elements = group.Select(entry => entry.Element).ToList();
            var what = document.FindType<ElementType>(elements[0].TypeId)?.Name ?? EnumText.Humanise(elements[0].Category);
            yield return new Warning(WarningKind.Model, "Identical instances in the same place",
                $"{elements.Count} {what} in the same place on {LevelName(document, elements[0])}: schedules and quantities count each one. Delete all but one.", elements);
        }
    }

    /// <summary>
    /// Straight walls drawn over one another on a storey: their centre lines within
    /// <see cref="Overlapping"/> of each other along more than that of both, at heights that
    /// meet. A room is bounded by one of them only, and both are counted. Not a curtain wall
    /// set in a wall, which is meant to be.
    /// </summary>
    private static IEnumerable<Warning> OverlappingWalls(BimDocument document)
    {
        foreach (var storey in document.All<Wall>()
                     .Where(wall => wall.Bulge == 0 && wall.Ellipse is null && wall.Length > Overlapping && !document.IsCurtainWall(wall))
                     .GroupBy(wall => (wall.LevelId, wall.DesignOptionId)))
        {
            var walls = storey.Select(wall => (Wall: wall, Bottom: wall.GetBaseElevation(document), Top: wall.GetBaseElevation(document) + wall.GetHeight(document))).ToList();
            for (var i = 0; i < walls.Count; i++)
            for (var j = i + 1; j < walls.Count; j++)
            {
                var (a, b) = (walls[i], walls[j]);
                if (a.Top <= b.Bottom + 1 || b.Top <= a.Bottom + 1) continue;

                var along = a.Wall.End - a.Wall.Start;
                var length = along.Length;
                var unit = along * (1 / length);
                var other = b.Wall.End - b.Wall.Start;
                if (Math.Abs(unit.X * other.Y - unit.Y * other.X) / other.Length > 0.002) continue;

                // How far off a's line b lies, and how much of a's length it runs along.
                double Off(Point2D point) => Math.Abs(unit.X * (point.Y - a.Wall.Start.Y) - unit.Y * (point.X - a.Wall.Start.X));
                if (Off(b.Wall.Start) > Overlapping || Off(b.Wall.End) > Overlapping) continue;
                double At(Point2D point) => unit.X * (point.X - a.Wall.Start.X) + unit.Y * (point.Y - a.Wall.Start.Y);
                var (from, to) = (Math.Min(At(b.Wall.Start), At(b.Wall.End)), Math.Max(At(b.Wall.Start), At(b.Wall.End)));
                var shared = Math.Min(length, to) - Math.Max(0, from);
                if (shared <= Overlapping) continue;

                yield return new Warning(WarningKind.Model, "Walls overlap",
                    $"{NameOf(document, a.Wall)} and {NameOf(document, b.Wall)} on {LevelName(document, a.Wall)} are drawn over one another for {Units.FormatLength(shared)}: rooms are bounded by one of them only, and both are counted. Delete or shorten one.",
                    new Element[] { a.Wall, b.Wall });
            }
        }
    }

    /// <summary>A room that nothing encloses, and two rooms in one enclosed space.</summary>
    private static IEnumerable<Warning> RoomProblems(BimDocument document)
    {
        var rooms = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document))).ToList();
        foreach (var (room, _) in rooms.Where(entry => !entry.Boundary.IsEnclosed))
            yield return new Warning(WarningKind.Model, "Rooms not enclosed",
                $"{RoomsOf.Label(room)} on {LevelName(document, room)} is not in a properly enclosed space: it has no area. Close the walls round it, or add a room separator, or move it.",
                new Element[] { room });

        foreach (var storey in rooms.Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).GroupBy(entry => (entry.Room.LevelId, entry.Room.DesignOptionId)))
        {
            var placed = storey.ToList();
            var said = new HashSet<Guid>();
            foreach (var (room, boundary) in placed)
            {
                if (said.Contains(room.Id)) continue;
                var sharing = placed.Where(other => !ReferenceEquals(other.Room, room) && !said.Contains(other.Room.Id)
                                                    && Polygon2D.Contains(boundary.Polygon, other.Room.Location)
                                                    && Polygon2D.Contains(other.Boundary.Polygon, room.Location)).Select(other => other.Room).ToList();
                if (sharing.Count == 0) continue;

                var all = sharing.Prepend(room).ToList();
                foreach (var each in all) said.Add(each.Id);
                yield return new Warning(WarningKind.Model, "Rooms in the same space",
                    $"{string.Join(", ", all.Select(RoomsOf.Label))} on {LevelName(document, room)} are in the same enclosed space: its area is counted {all.Count} times. Delete all but one, or divide the space with a wall or a room separator.",
                    all);
            }
        }
    }

    /// <summary>An area drawn by hand that nothing closes round, or that shares its space with another.</summary>
    private static IEnumerable<Warning> AreaProblems(BimDocument document)
    {
        foreach (var area in document.All<Views.Area>())
        {
            var shape = Views.Areas.Shape(document, area);
            var plan = $"the {Views.AreaPlans.Short(document, area.Scheme)} area plan of {LevelName(document, area)}";
            if (shape.Polygon is null)
                yield return new Warning(WarningKind.Model, "Areas not enclosed", $"{Views.Areas.Said(area)} on {plan}: {shape.Why}", new Element[] { area });
            else if (shape.Shared is { } shared)
                yield return new Warning(WarningKind.Model, "Areas in the same space", $"{Views.Areas.Said(area)} on {plan}: {shared}", new Element[] { area });
        }
    }

    /// <summary>Marks used twice among elements of one kind, and room numbers used twice on the project.</summary>
    private static IEnumerable<Warning> DuplicateMarks(BimDocument document)
    {
        foreach (var group in document.Elements
                     .Where(element => !string.IsNullOrWhiteSpace(element.Mark) && !Phasing.IsAnnotation(element.Category) && element is not Group)
                     .GroupBy(element => (element.Category, Mark: element.Mark.Trim().ToUpperInvariant()))
                     .Where(group => group.Count() > 1))
            yield return new Warning(WarningKind.Model, "Marks used twice",
                $"{group.Count()} {EnumText.Humanise(group.Key.Category).ToLowerInvariant()} are marked {group.First().Mark.Trim()}: a schedule cannot tell them apart. Give each its own mark.",
                group.ToList());

        foreach (var group in document.All<Room>()
                     .Where(room => !string.IsNullOrWhiteSpace(room.Number))
                     .GroupBy(room => (room.DesignOptionId, Number: room.Number.Trim().ToUpperInvariant()))
                     .Where(group => group.Count() > 1))
            yield return new Warning(WarningKind.Model, "Room numbers used twice",
                $"{group.Count()} rooms are numbered {group.First().Number.Trim()}: {string.Join(", ", group.Select(room => $"{room.Name} on {LevelName(document, room)}"))}. Give each its own number.",
                group.ToList<Element>());
    }

    // ---- the regulations ---------------------------------------------------------------

    /// <summary>Every rule of the project's standard the building falls short of, as each element's Properties say it.</summary>
    public static IEnumerable<Warning> Regulations(BimDocument document)
    {
        var standard = document.ProjectInformation.ClearanceStandard;
        Warning For(Element element, string said) => new(WarningKind.Regulations, Heading(element), said, new[] { element });
        string Named(Element element, string said) => $"{NameOf(document, element)}: {said}";

        // Storey by storey: each fitting's clear space and placing, and each door, window, wall, floor, roof edge, chimney, footing and column.
        foreach (var level in document.Levels)
        foreach (var blocked in Clearances.Blocked(document, level.Id, standard))
            yield return For(blocked.Zone.Element, blocked.Message);

        foreach (var stair in document.All<Stair>())
        foreach (var problem in Stairs.Problems(document, stair).Concat(ExternalStairs.Wanting(document, stair)))
            yield return For(stair, Named(stair, problem));

        // Protected stairways at an angle in the outside wall: 1800 between unprotected areas facing each other (Approved Document B 3.30, 3.67, round 133).
        foreach (var problem in ExternalStairs.Faces(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));

        foreach (var ramp in document.All<Ramp>())
        foreach (var problem in Ramps.Problems(document, ramp))
            yield return For(ramp, Named(ramp, problem));

        foreach (var railing in document.All<Railing>())
        foreach (var problem in Railings.Problems(document, railing))
            yield return For(railing, Named(railing, problem));

        foreach (var beam in document.All<Beam>())
        foreach (var problem in Beams.Problems(document, beam))
            yield return For(beam, Named(beam, problem));

        // The timber frames of floors and roofs: how far they span, what holds their ends and ties them, round their openings (round 251).
        foreach (var framing in document.All<SlabFraming>())
        foreach (var problem in SlabFramings.Problems(document, framing))
            yield return For(framing, Named(framing, problem));

        // Cavity barriers tested to E 30 and I 15 (Approved Document B 5.20, 9.13, round 127).
        foreach (var barrier in document.All<CavityBarrier>())
        foreach (var problem in Cavities.Problems(document, barrier))
            yield return For(barrier, Named(barrier, problem));

        // Openings over a drop, their guarding; a curtain wall's the same.
        foreach (var opening in document.All<Opening>())
        foreach (var problem in OpeningGuarding.Problems(document, opening))
            yield return For(opening, Named(opening, problem));

        foreach (var wall in document.All<Wall>().Where(document.IsCurtainWall))
        foreach (var problem in OpeningGuarding.CurtainProblems(document, wall))
            yield return For(wall, Named(wall, problem));

        // Means of escape: inner rooms, a flat's walk from its entrance door, the common parts' to a stair (Approved Document B Volume 1).
        foreach (var problem in Escape.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A house's WC on the storey visitors use (Approved Document M, M4(1) 1.17a, M4(2) 2.27a, round 148).
        foreach (var problem in Visitable.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));
        // A food business's kitchens: a grease separator on their drains (Approved Document H 2.21), a basin for hands (852/2004 Annex II), round 172.
        foreach (var problem in FoodPremises.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));
        // The welfare of the people at work in a building other than a home: toilets, washbasins, drinking water, space (the Workplace Regulations, L24, round 170).
        foreach (var problem in Workplace.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A school's premises: its pupils' toilets, changing rooms and showers, medical room and classrooms (School Premises Regulations 2012, BB 103, round 194).
        foreach (var problem in Schools.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A school's acoustics: reverberation, the walls between rooms and onto corridors, their doors (Building Bulletin 93, E4, round 195).
        foreach (var problem in SchoolAcoustics.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));
        // A school's ventilation: summertime openings, mechanical outdoor air, practical spaces' extract (Building Bulletin 101, round 196).
        foreach (var problem in SchoolVentilation.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Healthcare premises' acoustics: sound between rooms, through floors, doors, absorption (Health Technical Memorandum 08-01, round 202).
        foreach (var problem in HospitalAcoustics.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));
        // Healthcare premises' ventilation: air changes, pressure, fresh air, a theatre's terminals (Health Technical Memorandum 03-01, round 203).
        foreach (var problem in HospitalVentilation.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A hospital's adult in-patient rooms: size, bed space, daylight, basins, en-suites, isolation, the ward's rooms (Health Building Note 04-01, round 204).
        foreach (var problem in InPatientRooms.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A hospital's critical care unit: bed spaces, isolation rooms and lobbies, the unit's rooms (Health Building Note 04-02, round 205).
        foreach (var problem in CriticalCare.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Healthcare premises' generic clinical and support spaces: consulting, examination, waiting, recovery, meeting rooms (Health Building Note 00-03, round 206).
        foreach (var problem in ClinicalSpaces.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A nursery's premises: floor space by age, a baby room, sleeping children seen, adults' toilets, nappy changing (the EYFS framework, round 207).
        foreach (var problem in EarlyYears.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Healthcare's sanitary spaces: wheelchair and assisted WCs, assisted baths, nappy changing, level showers, staff changing (HBN 00-02, round 208).
        foreach (var problem in SanitarySpaces.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Healthcare's medical gases: terminal units by Table 1, their heights, critical care's both sides, AVSUs and alarms, cylinder stores and
        // manifold rooms (HTM 02-01 Part A, round 209).
        foreach (var problem in MedicalGases.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Healthcare's infection control: clinical basins, no carpets or hot-air dryers in clinical areas, utilities' and cleaners' fittings,
        // isolation in the emergency department, waste holds and equipment stores (HBN 00-09, round 210).
        foreach (var problem in InfectionControl.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's floor, wall and ceiling finishes room by room, coved skirtings, manholes and entrance matting (HBN 00-10, round 212).
        foreach (var problem in HealthFinishes.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's wash-hand basins' rims, ambulant or wheelchair, and an assisted space's (HBN 00-10 Part C, round 213).
        foreach (var problem in SanitaryAssemblies.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's windows: sealed in theatres and isolation rooms, restricted against falls, PAS 24 where drugs or cash are kept
        // (HBN 00-10 Part D, round 213).
        foreach (var problem in HealthWindows.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's medical locations' final circuits: RCDs, two socket circuits, Medical IT, its sockets (HTM 06-01, round 214).
        foreach (var problem in MedicalLocations.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's bedhead services: sockets by the matrix, low sockets for electric beds, one phase a room, clear of gas outlets,
        // no light over a patient's head, pull cords in patients' sanitary spaces (HTM 08-03, round 215).
        foreach (var problem in BedheadServices.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's call systems: the matrix's calls, lamps over doors, the staff base's indicator, reset units by sanitary
        // spaces' doors (HTM 08-03, round 216).
        foreach (var problem in CallSystems.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A healthcare building's lighting circuits: two sources in clinical rooms, all on the secondary supply in grades A and B, 10 A radials,
        // none on Medical IT, operating lights on their own battery inverter, emergency lights on the secondary supply (HTM 06-01, round 217).
        foreach (var problem in MedicalLighting.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A block's flats entered on storeys no lift stops at (Approved Document M 2.6, 3.7, round 163).
        foreach (var problem in Entrances.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));
        // A conversion's openings, a quarter of its floor at most (Approved Document L 11.7c, round 145).
        foreach (var problem in Conversion.Problems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A US apartment building, IBC Group R-2: sprinklers, its fire alarm, each story's exits, its corridors' widths (round 144).
        foreach (var problem in Apartments.BuildingProblems(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // Reverberation in the common parts of a block of flats (Approved Document E, E3, Section 7).
        foreach (var problem in SoundInsulation.Reverberation(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A storey of a building other than a dwelling: its storey exits' number and width (Approved Document B Volume 2, round 109).
        foreach (var problem in HorizontalEscape.Problems(document).Concat(VerticalEscape.Problems(document)).Concat(FireCompartments.Problems(document)).Concat(EscapeRoutes.Problems(document)).Concat(FirefightingShafts.Problems(document)).Concat(CareHomes.Problems(document)).Concat(Hospitals.Problems(document)).Concat(StoreyPlanning.Problems(document)))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        // A building other than a dwelling on two storeys or more with no lift (Approved Document M Volume 2 3.24a, round 107).
        foreach (var problem in Lifts.Missing(document))
            yield return For(problem.Room, Named(problem.Room, problem.Said));
        foreach (var problem in FireAccess.Problems(document))
            yield return For(problem.Element, Named(problem.Element, problem.Said));

        // The site.
        foreach (var region in document.All<GroundRegion>())
        foreach (var problem in GroundRegions.Problems(document, region))
            yield return For(region, Named(region, problem));

        foreach (var pad in document.All<SitePad>())
        foreach (var problem in SitePads.Problems(document, pad))
            yield return For(pad, Named(pad, problem));

        foreach (var line in document.All<PropertyLine>())
        foreach (var problem in PropertyLines.Problems(document, line))
            yield return For(line, Named(line, problem));

        foreach (var surface in document.All<Toposurface>())
        foreach (var problem in Terrains.Problems(document, surface))
            yield return For(surface, Named(surface, problem));

        // Each room: as a bedroom, a kitchen, a bathroom, for its windows, its extract and its alarms.
        foreach (var room in document.All<Room>())
        foreach (var problem in RoomShortfalls(document, room))
            yield return For(room, $"{RoomsOf.Label(room)}: {problem}");
    }

    /// <summary>
    /// What a room falls short of as each of its Properties says it - the clauses of each verdict
    /// that cite what a rule asks; not those that say it is met.
    /// </summary>
    public static IEnumerable<string> RoomShortfalls(BimDocument document, Room room)
    {
        if (Bedrooms.Verdict(document, room) is { } bedroom && !bedroom.EndsWith("big enough", StringComparison.Ordinal))
            yield return bedroom;

        foreach (var verdict in new[] { Kitchens.Verdict(document, room), Bathrooms.Verdict(document, room), Toilets.Verdict(document, room), Lodging.Verdict(document, room), Circulation.Verdict(document, room), Facilities.Verdict(document, room), HorizontalEscape.Verdict(document, room), Architecture.Services.Verdict(document, room), Architecture.Alarms.Verdict(document, room), WindowRules.Verdict(document, room), Combustibility.LiningVerdict(document, room) })
        {
            if (verdict is null) continue;

            // "Kitchen: a; b": what it is taken as, then what is said of it, clause by clause.
            var colon = verdict.IndexOf(": ", StringComparison.Ordinal);
            var (what, said) = colon is > 0 and < 24 ? (verdict[..colon], verdict[(colon + 2)..]) : (string.Empty, verdict);
            foreach (var clause in said.Split("; ").Where(Asks))
                yield return what.Length > 0 ? $"{what} - {clause}" : clause;
        }
    }

    /// <summary>Whether a clause cites what a rule asks - or a guide recommends, as Health Building Note 00-04 does (round 201): how every shortfall is said, and nothing that is met.</summary>
    private static bool Asks(string clause) => clause.Contains(" asks", StringComparison.Ordinal) || clause.Contains(" recommends", StringComparison.Ordinal);
}
