using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using Xbim.Common;
using Xbim.Ifc;
using Xbim.Ifc4.Interfaces;

using CoreMaterial = BIMDesigner.Core.Materials.Material;
using CoreWall = BIMDesigner.Core.Architecture.Wall;
using CoreWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>What an IFC file came in as, and what of it did not come in as itself.</summary>
public sealed class IfcImportResult
{
    public required BimDocument Document { get; init; }

    /// <summary>"IFC4", "IFC2X3".</summary>
    public required string Schema { get; init; }

    /// <summary>How many of each thing it made, by what it is: "Walls" 12, "Doors" 4.</summary>
    public Dictionary<string, int> Counts { get; } = new();

    /// <summary>What was moved, left out, or brought in only as its shape, and why.</summary>
    public List<string> Notes { get; } = new();

    public int this[string kind] => Counts.GetValueOrDefault(kind);

    internal void Count(string kind) => Counts[kind] = Counts.GetValueOrDefault(kind) + 1;

    /// <summary>"12 walls, 4 doors, 3 storeys ..." - for the status bar.</summary>
    public string Summary() => string.Join(", ", Counts.Where(entry => entry.Value > 0).Select(entry => $"{entry.Value} {entry.Key.ToLowerInvariant()}"));
}

/// <summary>
/// Reads an IFC file - IFC2x3 or IFC4 - into a new project (specification section 8).
///
/// Its storeys become levels. Walls standing upright on a line become walls - their axis, height
/// and the layers of their material layer set, a type made of those layers; doors and windows in
/// them become doors and windows at their place in the wall, at their size. Floors, flat roofs and
/// ceilings laid flat as one extruded outline become floors, roofs and ceilings with their
/// outline and thickness; spaces become rooms and grids gridlines. Anything else with a shape -
/// stairs, railings, furniture, a pitched roof, a proxy - comes in as a component carrying that
/// shape, one type to each kind of thing alike, so it is seen, placed and scheduled, if not
/// edited as what it was. What could not be read at all is listed, so nothing goes missing quietly.
/// </summary>
public static class IfcImport
{
    public static IfcImportResult Open(string path)
    {
        using var model = IfcStore.Open(path);
        return Read(model, Path.GetFileNameWithoutExtension(path));
    }

    public static IfcImportResult Read(IModel model, string name = "Imported") => new Importer(model, name).Run();

    /// <summary>A model further than this from the origin is brought to it: ten kilometres.</summary>
    private const double FarAway = 10_000_000;

    private sealed class Importer
    {
        private readonly IModel _model;
        private readonly IfcGeometry _geometry;

        // Millimetres in the file's unit of length.
        private readonly double _millimetres;
        private readonly BimDocument _document = BimDocument.CreateDefault();
        private readonly IfcImportResult _result;
        private readonly Dictionary<int, Level> _levels = new();
        private readonly Dictionary<int, CoreWall> _walls = new();
        private readonly Dictionary<int, Element> _made = new();
        private readonly HashSet<int> _handled = new();
        private readonly Dictionary<string, ElementType> _types = new();
        private readonly Dictionary<string, Guid> _materials = new(StringComparer.OrdinalIgnoreCase);

        // Each room's outline as the file gives it, for the lines to bound it by where no wall does.
        private readonly Dictionary<Room, List<Point2D>> _spaces = new();
        private Vector2D _shift;

        private static readonly Point2D Origin = new(0, 0);

        public Importer(IModel model, string name)
        {
            _model = model;
            var (length, angle) = Units(model);
            _geometry = new IfcGeometry(length, angle);
            _millimetres = length;
            _result = new IfcImportResult { Document = _document, Schema = model.SchemaVersion.ToString().ToUpperInvariant() };

            var project = model.Instances.OfType<IIfcProject>().FirstOrDefault();
            _document.ProjectInformation.Name = !string.IsNullOrWhiteSpace(project?.Name) ? project!.Name! : name;
            if (!string.IsNullOrWhiteSpace(project?.LongName)) _document.ProjectInformation.Number = project!.LongName!;
            foreach (var material in _document.Materials) _materials[material.Name] = material.Id;
        }

        /// <summary>
        /// Millimetres to the file's unit of length, and radians to its unit of angle - read from
        /// the project's units: a metre with its prefix, or a foot or an inch by its conversion.
        /// </summary>
        private static (double Length, double Angle) Units(IModel model)
        {
            var units = model.Instances.OfType<IIfcProject>().FirstOrDefault()?.UnitsInContext?.Units ?? Enumerable.Empty<IIfcUnit>();
            double? Factor(IfcUnitEnum kind)
            {
                foreach (var unit in units)
                    switch (unit)
                    {
                        case IIfcSIUnit si when si.UnitType == kind:
                            return si.Prefix switch
                            {
                                IfcSIPrefix.MILLI => 1e-3,
                                IfcSIPrefix.CENTI => 1e-2,
                                IfcSIPrefix.DECI => 1e-1,
                                IfcSIPrefix.KILO => 1e3,
                                _ => 1
                            };
                        case IIfcConversionBasedUnit converted when converted.UnitType == kind:
                        {
                            var value = Convert.ToDouble(converted.ConversionFactor.ValueComponent.Value);
                            var of = converted.ConversionFactor.UnitComponent is IIfcSIUnit inner
                                ? inner.Prefix switch { IfcSIPrefix.MILLI => 1e-3, IfcSIPrefix.CENTI => 1e-2, _ => 1 }
                                : 1;
                            return value * of;
                        }
                    }

                return null;
            }

            var metres = Factor(IfcUnitEnum.LENGTHUNIT) ?? model.ModelFactors.LengthToMetresConversionFactor;
            var radians = Factor(IfcUnitEnum.PLANEANGLEUNIT) ?? model.ModelFactors.AngleToRadiansConversionFactor;
            return (metres * 1000, radians);
        }

        public IfcImportResult Run()
        {
            ReadStoreys();
            FindShift();
            ReadGeoreference();

            foreach (var wall in _model.Instances.OfType<IIfcWall>()) Try(wall, ImportWall);
            foreach (var curtain in _model.Instances.OfType<IIfcCurtainWall>()) Try(curtain, ImportCurtainWall);
            foreach (var stair in _model.Instances.OfType<IIfcStair>()) Try(stair, ImportStair);
            foreach (var opening in _model.Instances.OfType<IIfcDoor>()) Try(opening, ImportOpening);
            foreach (var opening in _model.Instances.OfType<IIfcWindow>()) Try(opening, ImportOpening);
            foreach (var slab in _model.Instances.OfType<IIfcSlab>()) Try(slab, ImportSlab);
            foreach (var roof in _model.Instances.OfType<IIfcRoof>()) Try(roof, ImportRoof);
            foreach (var covering in _model.Instances.OfType<IIfcCovering>()) Try(covering, ImportCovering);
            foreach (var space in _model.Instances.OfType<IIfcSpace>()) Try(space, ImportSpace);
            ReadDwellings();
            foreach (var grid in _model.Instances.OfType<IIfcGrid>()) Try(grid, ImportGrid);
            foreach (var note in _model.Instances.OfType<IIfcAnnotation>().Where(note => note.ObjectType == "GRID")) Try(note, ImportGridLine);

            // Pipes and ducts as pipes and ducts, on the systems they are assigned to.
            foreach (var segment in _model.Instances.OfType<IIfcFlowSegment>()) Try(segment, ImportSegment);
            ReadSystems();

            // Walls drawn up to the face of the walls they meet, as some programs draw them, carried on to their middle.
            JoinEnds();

            // And rooms open to each other - a kitchen to the living room, a corridor to an open office - parted where the file parts them.
            SeparateRooms();

            // Everything else with a shape, as a component carrying it.
            foreach (var product in _model.Instances.OfType<IIfcProduct>())
            {
                if (_handled.Contains(product.EntityLabel) || product is IIfcSpatialElement or IIfcFeatureElementSubtraction or IIfcGrid or IIfcAnnotation or IIfcVirtualElement or IIfcPort)
                    continue;
                ImportShape(product);
            }

            ReadClassifications();
            return _result;
        }

        /// <summary>
        /// Each classification reference, onto what it classifies: a room's own code; for anything
        /// else, its type's - the first given - and the code into the project's table where it is not.
        /// </summary>
        private void ReadClassifications()
        {
            // A type takes the first code the file gives it - over the code the library gave it, which the file's is the say of.
            var coded = new HashSet<Guid>();
            foreach (var relation in _model.Instances.OfType<IIfcRelAssociatesClassification>())
            {
                if (relation.RelatingClassification is not IIfcClassificationReference reference) continue;
                var code = reference.Identification?.ToString();
                if (string.IsNullOrWhiteSpace(code)) continue;
                var title = reference.Name?.ToString() ?? string.Empty;
                if (_document.Classification.Find(code) is null && title.Length > 0)
                    _document.Classification.Entries.Add(new ClassificationEntry(code.Trim(), title));

                var related = relation.RelatedObjects.OfType<IIfcObjectDefinition>().SelectMany(item => item is IIfcTypeObject type
                    ? type.Types.SelectMany(typed => typed.RelatedObjects).Cast<IIfcObjectDefinition>()
                    : new[] { item });
                foreach (var item in related)
                {
                    if (!_made.TryGetValue(item.EntityLabel, out var element)) continue;
                    if (element is Room room)
                    {
                        if (room.ClassificationCode.Length == 0) room.ClassificationCode = code.Trim();
                    }
                    else if (_document.ElementTypes.FirstOrDefault(type => type.Id == element.TypeId) is { } type && coded.Add(type.Id))
                        type.ClassificationCode = code.Trim();
                }
            }
        }

        /// <summary>One element read as itself, or - where that fails - left for the shapes.</summary>
        private void Try<T>(T product, Func<T, bool> import) where T : IIfcProduct
        {
            // Taken in already as part of another - a stair's landing, a curtain wall's panel - not taken in again as itself.
            if (_handled.Contains(product.EntityLabel)) return;
            bool done;
            try { done = import(product); }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _result.Notes.Add($"{Describe(product)}: {exception.Message}");
                done = false;
            }

            if (done) _handled.Add(product.EntityLabel);
        }

        private static string Describe(IIfcRoot root) => $"{root.ExpressType.Name} {(string.IsNullOrWhiteSpace(root.Name) ? "#" + root.EntityLabel : root.Name)}";

        // ---- storeys and placement -----------------------------------------------------

        private void ReadStoreys()
        {
            var storeys = _model.Instances.OfType<IIfcBuildingStorey>()
                .Select(storey => (Storey: storey, Elevation: storey.ObjectPlacement is not null
                    ? _geometry.Placement(storey.ObjectPlacement).Origin.Z
                    : _geometry.Length(storey.Elevation ?? 0)))
                .OrderBy(entry => entry.Elevation)
                .ToList();

            // The project's own levels give way to the file's storeys.
            foreach (var level in _document.Levels.ToList()) _document.RemoveLevel(level);

            foreach (var (storey, elevation) in storeys)
            {
                var level = new Level { Name = string.IsNullOrWhiteSpace(storey.Name) ? $"Level {_document.Levels.Count + 1}" : storey.Name!, Elevation = Math.Round(elevation, 3) };
                _document.AddLevel(level);
                _levels[storey.EntityLabel] = level;
                _result.Count("Storeys");
            }

            if (_document.Levels.Count == 0)
            {
                _document.AddLevel(new Level { Name = "Level 0", Elevation = 0 });
                _result.Notes.Add("The file has no storeys: everything is on one level at 0.");
            }
        }

        /// <summary>A model set out kilometres from its origin - on a national grid - brought to it, so it can be drawn.</summary>
        private void FindShift()
        {
            var origins = _model.Instances.OfType<IIfcProduct>()
                .Where(product => product is not IIfcSpatialStructureElement && product.ObjectPlacement is not null)
                .Select(product => _geometry.Placement(product.ObjectPlacement).Origin)
                .ToList();
            if (origins.Count == 0) return;

            // Where most of it is: the middle of its elements, an odd one at the origin or the
            // far side of the site not counting.
            var (x, y) = (Median(origins.Select(p => p.X)), Median(origins.Select(p => p.Y)));
            if (Math.Max(Math.Abs(x), Math.Abs(y)) < FarAway) return;

            _shift = new Vector2D(-Math.Round(x / 1e6) * 1e6, -Math.Round(y / 1e6) * 1e6);
            _document.ProjectInformation.SurveyOffset = new Vector2D(-_shift.X, -_shift.Y);
            _result.Notes.Add($"It is set out {Math.Abs(x) / 1e6:0.#} km and {Math.Abs(y) / 1e6:0.#} km from its origin: brought to the origin, moved by {-_shift.X / 1000:0} m and {-_shift.Y / 1000:0} m.");
        }

        /// <summary>
        /// Where the file says it is on the earth: true north on its plan, its site's latitude, longitude and height above the
        /// sea, its address, and its place on a map grid - IFC4's IfcMapConversion, or IFC2x3's ePSet_MapConversion and
        /// ePSet_ProjectedCRS - the model's origin's eastings and northings worked from the file's own and the shift it was brought by.
        /// </summary>
        private void ReadGeoreference()
        {
            var information = _document.ProjectInformation;
            var context = _model.Instances.OfType<IIfcGeometricRepresentationContext>()
                .FirstOrDefault(each => each is not IIfcGeometricRepresentationSubContext && each.TrueNorth is not null);
            if (context?.TrueNorth?.DirectionRatios is { Count: >= 2 } ratios)
            {
                var (x, y) = (Convert.ToDouble(ratios[0].Value), Convert.ToDouble(ratios[1].Value));
                if (x * x + y * y > 1e-12) information.TrueNorth = Math.Round(Turned(Math.Atan2(x, y) * 180 / Math.PI), 6);
            }

            var site = _model.Instances.OfType<IIfcSite>().FirstOrDefault();
            if (site?.RefLatitude is { } latitude && site.RefLongitude is { } longitude)
            {
                var (north, east) = (Georeference.FromCompound(Parts(latitude)), Georeference.FromCompound(Parts(longitude)));
                if (Math.Abs(north) <= 90 && Math.Abs(east) <= 180 && (north != 0 || east != 0))
                    (information.Render.Latitude, information.Render.Longitude) = (Math.Round(north, 8), Math.Round(east, 8));
            }
            if (site?.RefElevation is { } elevation) information.SiteAltitude = Math.Round(_geometry.Length(elevation) / 1000, 3);

            // The building's year and listing, as its Pset_BuildingCommon gives them.
            if (_model.Instances.OfType<IIfcBuilding>().FirstOrDefault() is { } building)
                foreach (var set in building.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Where(set => set.Name == "Pset_BuildingCommon"))
                    foreach (var property in set.HasProperties.OfType<IIfcPropertySingleValue>())
                    {
                        if (property.Name == "YearOfConstruction" && int.TryParse(property.NominalValue?.Value?.ToString(), out var year) && year is > 0 and < 3000) information.YearOfConstruction = year;
                        if (property.Name == "IsLandmarked" && property.NominalValue?.Value is bool listed) information.Listed = listed;
                    }

            var postal = site?.SiteAddress ?? _model.Instances.OfType<IIfcBuilding>().FirstOrDefault()?.BuildingAddress;
            if (postal is not null)
            {
                var address = Georeference.Address(postal.AddressLines.Select(line => line.ToString()), postal.Town?.ToString(), postal.Region?.ToString(), postal.PostalCode?.ToString());
                if (address.Length > 0) information.Address = address;
            }

            var shift = new Vector2D(-_shift.X / _millimetres, -_shift.Y / _millimetres);
            if (_model.Instances.OfType<IIfcMapConversion>().FirstOrDefault() is { } conversion)
            {
                var target = conversion.TargetCRS;
                var metres = target is IIfcProjectedCRS { MapUnit: { } unit } && Metres(unit) is { } perUnit ? perUnit : _millimetres / 1000;
                Place(target?.Name.ToString(), conversion.Eastings, conversion.Northings, conversion.OrthogonalHeight,
                    conversion.XAxisAbscissa is { } a ? (double)a : 1, conversion.XAxisOrdinate is { } b ? (double)b : 0, conversion.Scale is { } scale ? (double)scale : 1, metres, shift);
                return;
            }

            // IFC2x3's: the property sets on the site, or the project.
            var sets = _model.Instances.OfType<IIfcPropertySet>().ToList();
            IIfcPropertySet? Named(string name) => sets.FirstOrDefault(set => string.Equals(set.Name?.ToString(), name, StringComparison.OrdinalIgnoreCase));
            if (Named("ePSet_MapConversion") is not { } map) return;
            object? Raw(IIfcPropertySet? set, string name) =>
                set?.HasProperties.OfType<IIfcPropertySingleValue>().FirstOrDefault(each => string.Equals(each.Name.ToString(), name, StringComparison.OrdinalIgnoreCase))?.NominalValue?.Value;
            double? Value(string name) =>
                Raw(map, name) is { } value && double.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : null;
            var crs = Named("ePSet_ProjectedCRS");
            var said = (Raw(crs, "MapUnit")?.ToString() ?? "METRE").ToUpperInvariant();
            var metresPerUnit = said.Contains("SURVEY") ? 1200.0 / 3937 : said.Contains("FOOT") || said.Contains("FEET") ? 0.3048 : said.Contains("MILLI") ? 0.001 : 1;
            Place(Raw(crs, "Name")?.ToString(), Value("Eastings") ?? 0, Value("Northings") ?? 0, Value("OrthogonalHeight") ?? 0,
                Value("XAxisAbscissa") ?? 1, Value("XAxisOrdinate") ?? 0, Value("Scale") ?? 1, metresPerUnit, shift);
        }

        /// <summary>The project put on the map grid a file's map conversion gives: the grid's name, its origin's eastings and northings, grid north, and the height of its 0.</summary>
        private void Place(string? crs, double eastings, double northings, double height, double abscissa, double ordinate, double scale, double metresPerUnit, Vector2D shift)
        {
            var information = _document.ProjectInformation;
            if (!double.IsFinite(eastings) || !double.IsFinite(northings) || scale <= 0) return;
            var (easting, northing, grid) = Georeference.FromMapConversion(eastings, northings, abscissa, ordinate, scale, shift, metresPerUnit);
            information.MapCrs = Georeference.Named(crs);
            information.MapUnit = Georeference.UnitOf(metresPerUnit);
            (information.MapEasting, information.MapNorthing) = (Math.Round(easting, 4), Math.Round(northing, 4));
            var apart = Turned(grid - information.TrueNorth + 180) - 180;
            information.GridNorth = Math.Abs(apart) < 1e-6 ? null : Math.Round(grid, 6);
            if (double.IsFinite(height)) information.SiteAltitude = Math.Round(height * metresPerUnit, 3);
            _result.Notes.Add($"It is georeferenced: {Georeference.Status(information)}.");
        }

        /// <summary>Metres in a unit of length: a metre with its prefix, or a foot by its conversion - none for what is not a length.</summary>
        private static double? Metres(IIfcNamedUnit unit) => unit switch
        {
            IIfcSIUnit si => si.Prefix switch { IfcSIPrefix.MILLI => 1e-3, IfcSIPrefix.CENTI => 1e-2, IfcSIPrefix.DECI => 1e-1, IfcSIPrefix.KILO => 1e3, _ => 1 },
            IIfcConversionBasedUnit converted => Convert.ToDouble(converted.ConversionFactor.ValueComponent.Value)
                * (converted.ConversionFactor.UnitComponent is IIfcSIUnit inner ? inner.Prefix switch { IfcSIPrefix.MILLI => 1e-3, IfcSIPrefix.CENTI => 1e-2, _ => 1 } : 1),
            _ => null
        };

        /// <summary>An IfcCompoundPlaneAngleMeasure's degrees, minutes, seconds and millionths.</summary>
        private static IReadOnlyList<long> Parts(Xbim.Ifc4.MeasureResource.IfcCompoundPlaneAngleMeasure measure) =>
            measure.Value is IEnumerable<long> parts ? parts.ToList() : Array.Empty<long>();

        private static double Turned(double degrees) => (degrees % 360 + 360) % 360;

        private readonly HashSet<Guid> _ids = new();

        /// <summary>
        /// An element's id as its IFC GlobalId stands for, so the IFC it came from and the BCF other programs
        /// write about it find it here - and the IFC written from here gives it back; a new one where
        /// the GlobalId does not read or is taken, by a second element made of the same product.
        /// </summary>
        private Guid IdOf(IIfcRoot root) =>
            IfcGuids.TryExpand(root.GlobalId.ToString(), out var id) && id != Guid.Empty && _document.FindElement(id) is null && _ids.Add(id) ? id : Guid.NewGuid();

        private static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(value => value).ToList();
            return sorted[sorted.Count / 2];
        }

        private Point2D Plan(Point3D world) => new(world.X + _shift.X, world.Y + _shift.Y);

        /// <summary>The storey a product is on: where it is contained, what it is part of, or the highest storey under it.</summary>
        private Level LevelOf(IIfcProduct product, double z)
        {
            for (IIfcObjectDefinition? current = product; current is not null;)
            {
                if (current is IIfcBuildingStorey storey && _levels.TryGetValue(storey.EntityLabel, out var level)) return level;
                if (current is IIfcElement element && element.ContainedInStructure.FirstOrDefault()?.RelatingStructure is { } structure)
                {
                    current = structure;
                    if (structure is IIfcBuildingStorey) continue;
                    break;
                }

                current = current.Decomposes.FirstOrDefault()?.RelatingObject;
            }

            return _document.Levels.Where(level => level.Elevation <= z + 1).OrderByDescending(level => level.Elevation).FirstOrDefault()
                   ?? _document.Levels.OrderBy(level => level.Elevation).First();
        }

        // ---- representations and properties ---------------------------------------------

        private static IEnumerable<IIfcRepresentationItem> Items(IIfcProduct product, string identifier) =>
            product.Representation?.Representations
                .Where(representation => string.Equals(representation.RepresentationIdentifier, identifier, StringComparison.OrdinalIgnoreCase))
                .SelectMany(representation => representation.Items) ?? Enumerable.Empty<IIfcRepresentationItem>();

        /// <summary>A product's body: the representation called Body, or whatever solid one it has.</summary>
        private static List<IIfcRepresentationItem> Body(IIfcProduct product)
        {
            var body = Items(product, "Body").ToList();
            if (body.Count > 0) return body;
            return product.Representation?.Representations
                .Where(representation => representation.RepresentationIdentifier?.ToString() is not ("Axis" or "FootPrint" or "Box" or "Annotation" or "Profile" or "Reference"))
                .SelectMany(representation => representation.Items)
                .ToList() ?? new List<IIfcRepresentationItem>();
        }

        private static object? Property(IIfcObject item, string set, string name)
        {
            IEnumerable<IIfcPropertySetDefinition> sets = item.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySetDefinition>();
            if (item.IsTypedBy.FirstOrDefault()?.RelatingType is { } type) sets = sets.Concat(type.HasPropertySets ?? Enumerable.Empty<IIfcPropertySetDefinition>());
            return sets.OfType<IIfcPropertySet>()
                .Where(candidate => string.Equals(candidate.Name, set, StringComparison.OrdinalIgnoreCase))
                .SelectMany(candidate => candidate.HasProperties.OfType<IIfcPropertySingleValue>())
                .FirstOrDefault(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))?.NominalValue?.Value;
        }

        private static string TypeName(IIfcObject item) => item.IsTypedBy.FirstOrDefault()?.RelatingType?.Name?.ToString() ?? string.Empty;

        /// <summary>The material layers an element - or its type - is built of, in order, and how they sit on its axis.</summary>
        private static (IIfcMaterialLayerSet? Set, IIfcMaterialLayerSetUsage? Usage) Layers(IIfcObject item)
        {
            var materials = item.HasAssociations.OfType<IIfcRelAssociatesMaterial>().Select(relation => relation.RelatingMaterial).ToList();
            if (item.IsTypedBy.FirstOrDefault()?.RelatingType is { } type)
                materials.AddRange(type.HasAssociations.OfType<IIfcRelAssociatesMaterial>().Select(relation => relation.RelatingMaterial));
            foreach (var material in materials)
            {
                if (material is IIfcMaterialLayerSetUsage usage) return (usage.ForLayerSet, usage);
                if (material is IIfcMaterialLayerSet set) return (set, null);
            }

            return (null, null);
        }

        private Guid MaterialNamed(string? name)
        {
            name = string.IsNullOrWhiteSpace(name) ? "Imported" : name.Trim();
            if (_materials.TryGetValue(name, out var id)) return id;
            var material = new CoreMaterial(name);
            _document.AddMaterial(material);
            _materials[name] = material.Id;
            return material.Id;
        }

        /// <summary>A layer set as a build-up: each layer its material, thickness and - read from its name - what it does.</summary>
        private CompoundStructure? Structure(IIfcMaterialLayerSet? set)
        {
            if (set is null || set.MaterialLayers.Count == 0) return null;
            var structure = new CompoundStructure();
            foreach (var layer in set.MaterialLayers)
            {
                var thickness = _geometry.Length(layer.LayerThickness);
                var function = LayerFunctions.TryParse(layer.Name, out var named) ? named
                    : layer.Category?.ToString() switch
                    {
                        "Insulation" => LayerFunction.ThermalAir,
                        "InnerFinish" or "OuterFinish" or "Finish" => LayerFunction.Finish1,
                        _ => Equals(layer.IsVentilated?.Value, true) ? LayerFunction.ThermalAir : LayerFunction.Structure
                    };
                if (thickness <= 0 && function != LayerFunction.Membrane) continue;
                structure.Add(new MaterialLayer(function, MaterialNamed(layer.Material?.Name), thickness));
            }

            return structure.Layers.Count == 0 ? null : structure;
        }

        // ---- walls --------------------------------------------------------------------

        private bool ImportWall(IIfcWall wall)
        {
            var frame = _geometry.Placement(wall.ObjectPlacement);
            if (!frame.IsUpright) return false;

            // Its body: extrusions straight up, one or a tier each - clipped, perhaps, to a roof over it.
            var clippings = new List<IIfcHalfSpaceSolid>();
            var extrusions = new List<IIfcExtrudedAreaSolid>();
            foreach (var item in Body(wall))
            {
                if (IfcGeometry.Unclipped(item) is not { Start: IIfcExtrudedAreaSolid extrusion } unclipped) return SolidWall(wall, frame);
                extrusions.Add(extrusion);
                clippings.AddRange(unclipped.Clippings);
            }

            if (extrusions.Count == 0) return SolidWall(wall, frame);
            var bottom = double.MaxValue;
            var top = double.MinValue;
            var outline = new List<Point2D>();
            foreach (var extrusion in extrusions)
            {
                var position = frame.Then(_geometry.Axis(extrusion.Position));
                var up = position.Turn(IfcGeometry.Direction(extrusion.ExtrudedDirection));
                if (Math.Abs(Math.Abs(up.Z) - 1) > 1e-6) return SolidWall(wall, frame);
                var depth = _geometry.Length(extrusion.Depth) * Math.Sign(up.Z);
                var (z0, z1) = (position.Origin.Z, position.Origin.Z + depth);
                (bottom, top) = (Math.Min(bottom, Math.Min(z0, z1)), Math.Max(top, Math.Max(z0, z1)));

                // The outline in the wall's own frame: along it, and across it.
                var local = frame.Then(_geometry.Axis(extrusion.Position));
                foreach (var point in _geometry.Profile(extrusion.SweptArea))
                {
                    var world = local.Apply(new Point3D(point.X, point.Y, 0));
                    var d = new Point3D(world.X - frame.Origin.X, world.Y - frame.Origin.Y, 0);
                    outline.Add(new Point2D(Frame.Dot(d, frame.X), Frame.Dot(d, frame.Y)));
                }
            }

            if (outline.Count < 3 || top - bottom < 1) return false;

            // Its axis, as drawn; or down the middle of its body along its longest side.
            var axis = Items(wall, "Axis").Select(item => _geometry.Curve(item as IIfcCurve)).FirstOrDefault(points => points.Count >= 2);
            Point2D start, end;
            var bulge = 0.0;
            if (axis is not null)
            {
                (start, end) = (axis[0], axis[^1]);
                if (axis.Count >= 3)
                {
                    var middle = axis[axis.Count / 2];
                    var chord = end - start;
                    if (chord.Length < 1) return false;
                    var left = chord.NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft().Dot(middle - start);
                    if (Math.Abs(left) > 5)
                    {
                        // Sagitta to bulge: the tangent of a quarter of the arc's turn, positive turning left.
                        bulge = -2 * left / chord.Length;
                        if (Math.Abs(bulge) >= 1) return false;
                    }
                }
            }
            else
            {
                var longest = Enumerable.Range(0, outline.Count).Select(i => (outline[i], outline[(i + 1) % outline.Count])).OrderByDescending(e => e.Item1.DistanceTo(e.Item2)).First();
                var along = (longest.Item2 - longest.Item1).NormalisedOrDefault(Vector2D.UnitX);
                var across = along.PerpendicularLeft();
                var (a0, a1) = (outline.Min(p => along.Dot(p - Origin)), outline.Max(p => along.Dot(p - Origin)));
                var (c0, c1) = (outline.Min(p => across.Dot(p - Origin)), outline.Max(p => across.Dot(p - Origin)));
                var middle = (c0 + c1) / 2;
                start = Origin + along * a0 + across * middle;
                end = Origin + along * a1 + across * middle;
            }

            // Its build-up, and where on the axis it sits.
            var (set, usage) = Layers(wall);
            var structure = Structure(set);
            var direction = (end - start).NormalisedOrDefault(Vector2D.UnitX);
            var thickness = structure?.TotalWidth ?? outline.Max(p => direction.PerpendicularLeft().Dot(p - Origin)) - outline.Min(p => direction.PerpendicularLeft().Dot(p - Origin));
            if (thickness < 1) return false;
            structure ??= CompoundStructure.Single(MaterialNamed("Imported"), thickness);

            var flipped = usage is not null && usage.DirectionSense == IfcDirectionSenseEnum.NEGATIVE;
            if (usage is not null && usage.LayerSetDirection == IfcLayerSetDirectionEnum.AXIS2)
            {
                // The layers' middle off the axis: where they start - the offset, measured the positive way -
                // and on from there half their thickness, the way they run.
                var shift = _geometry.Length(usage.OffsetFromReferenceLine) + structure.TotalWidth / 2 * (flipped ? -1 : 1);
                var across = direction.PerpendicularLeft() * shift;
                (start, end) = (start + across, end + across);
            }

            // Clipped to the roof over it: its elevation the shape the clippings leave.
            var profile = bulge == 0 ? Clipped(clippings, start, end, bottom - frame.Origin.Z, top - bottom) : null;
            return Place(wall, frame, start, end, bulge, bottom, top, structure, flipped, profile);
        }

        /// <summary>
        /// A wall whose body is a solid - faces, rather than an outline stood up - read as a wall where
        /// it is one: upright, its plan a long thin rectangle, its axis down the middle of it. Its
        /// openings are cut in it already and are put back as its doors and windows; a top that is not
        /// level - a gable, a wall under a sloping roof - comes in as its outline.
        /// </summary>
        private bool SolidWall(IIfcWall wall, Frame frame)
        {
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
            foreach (var item in Body(wall)) _geometry.Triangles(item, Frame.Identity, mesh);
            if (mesh.TriangleCount < 4) return false;

            var points = mesh.Positions.Select(p => new Point2D(p.X, p.Y)).ToList();
            var hull = ConvexHull(points);
            if (hull.Count < 3) return false;

            // Along the axis drawn, or the way it is narrowest across.
            var axis = Items(wall, "Axis").Select(item => _geometry.Curve(item as IIfcCurve)).FirstOrDefault(curve => curve.Count == 2);
            var along = axis is not null
                ? (axis[1] - axis[0]).NormalisedOrDefault(Vector2D.UnitX)
                : Enumerable.Range(0, hull.Count).Select(i => (hull[(i + 1) % hull.Count] - hull[i]).NormalisedOrDefault(Vector2D.UnitX))
                    .OrderBy(edge => Width(hull, edge.PerpendicularLeft())).First();
            var across = along.PerpendicularLeft();
            var (a0, a1) = (hull.Min(p => along.Dot(p - Origin)), hull.Max(p => along.Dot(p - Origin)));
            var (c0, c1) = (hull.Min(p => across.Dot(p - Origin)), hull.Max(p => across.Dot(p - Origin)));
            var (length, thickness) = (a1 - a0, c1 - c0);

            // A wall: thinner than it is long, and filling the rectangle round it.
            if (thickness < 1 || length < thickness || Polygon2D.Area(hull) < 0.8 * length * thickness) return false;

            var (low, high) = (mesh.Positions.Min(p => p.Z), mesh.Positions.Max(p => p.Z));
            if (high - low < 1) return false;
            var start = Origin + along * a0 + across * ((c0 + c1) / 2);
            var end = Origin + along * a1 + across * ((c0 + c1) / 2);

            var structure = Structure(Layers(wall).Set);
            if (structure is null || Math.Abs(structure.TotalWidth - thickness) > 1) structure = CompoundStructure.Single(structure?.Layers.FirstOrDefault()?.MaterialId ?? MaterialNamed("Imported"), thickness);

            // Its top as the solid's top along it, where that is not level.
            var elevation = mesh.Positions.Select(p => new Point2D(along.Dot(new Point2D(p.X, p.Y) - Origin) - a0, p.Z - low)).ToList();
            var profile = UpperHull(elevation, length, high - low);
            return Place(wall, frame, start, end, 0, frame.Origin.Z + low, frame.Origin.Z + high, structure, false, profile);
        }

        /// <summary>A wall made: its line and height in the model, its type, its storey - and its outline, where it has one.</summary>
        private bool Place(IIfcWall wall, Frame frame, Point2D start, Point2D end, double bulge, double bottom, double top,
            CompoundStructure structure, bool flipped, IReadOnlyList<Point2D>? profile)
        {
            var worldStart = Plan(frame.Apply(new Point3D(start.X, start.Y, 0)));
            var worldEnd = Plan(frame.Apply(new Point3D(end.X, end.Y, 0)));
            if (worldStart.DistanceTo(worldEnd) < 1) return false;

            var type = WallTypeFor(wall, structure);
            var level = LevelOf(wall, bottom);
            var created = new CoreWall
            {
                Id = IdOf(wall),
                Start = worldStart, End = worldEnd, Bulge = bulge, TypeId = type.Id, LevelId = level.Id, Flipped = flipped,
                BaseOffset = Math.Round(bottom - level.Elevation, 3), UnconnectedHeight = Math.Round(top - bottom, 3), Mark = wall.Tag?.ToString() ?? string.Empty
            };
            if (profile is not null)
            {
                created.Profile = profile;
                created.ProfileLength = created.Length;
                _result.Count("Walls shaped to a roof");
            }

            _document.Add(created);
            _made[wall.EntityLabel] = created;
            _walls[wall.EntityLabel] = created;
            _result.Count("Walls");
            return true;
        }

        /// <summary>
        /// A wall's elevation - from its start to its end, from its base to its top - as the clippings
        /// taken off it leave it: cut down under a roof's slopes to a gable or a rake, or up over a
        /// slope it stands on. Null where they leave it whole. Each clipping is a plane through the
        /// wall's middle; one bounded takes away only as far along the wall as its bound reaches.
        /// </summary>
        private IReadOnlyList<Point2D>? Clipped(List<IIfcHalfSpaceSolid> clippings, Point2D start, Point2D end, double baseZ, double height)
        {
            var length = start.DistanceTo(end);
            if (clippings.Count == 0 || length < 1) return null;
            var direction = (end - start) / length;
            Point3D At(double along, double up) => new(start.X + direction.X * along, start.Y + direction.Y * along, baseZ + up);

            // Each as a line on the elevation: what is above it (or below it) taken away, where it reaches.
            var lines = new List<(double F0, double Fa, double Fh, HalfSpace Cut)>();
            foreach (var half in clippings)
            {
                if (_geometry.Cut(half, Frame.Identity) is not { } cut) continue;
                var f0 = cut.Depth(At(0, 0));
                var (fa, fh) = (cut.Depth(At(1, 0)) - f0, cut.Depth(At(0, 1)) - f0);

                // Upright, it cuts the wall's end off square or at an angle: its joins see to that.
                if (Math.Abs(fh) < 1e-9) continue;
                lines.Add((f0, fa, fh, cut));
            }

            if (lines.Count == 0) return null;
            double HeightOf((double F0, double Fa, double Fh, HalfSpace Cut) line, double along) => -(line.F0 + line.Fa * along) / line.Fh;
            bool Reaches((double F0, double Fa, double Fh, HalfSpace Cut) line, double along) => line.Cut.Within(At(along, height / 2));

            // Where the outline can bend: the ends, where two lines cross or one meets the top or the
            // base, and either side of where a bound stops.
            var breaks = new List<double> { 0, length };
            foreach (var line in lines)
            {
                if (Math.Abs(line.Fa) > 1e-12)
                    breaks.AddRange(new[] { 0.0, height }.Select(up => -(line.F0 + line.Fh * up) / line.Fa));
                if (line.Cut.Boundary is null) continue;
                const int steps = 400;
                for (var i = 0; i < steps; i++)
                {
                    var (a, b) = (length * i / steps, length * (i + 1) / steps);
                    if (Reaches(line, a) == Reaches(line, b)) continue;
                    for (var k = 0; k < 40; k++)
                    {
                        var m = (a + b) / 2;
                        if (Reaches(line, m) == Reaches(line, a)) a = m;
                        else b = m;
                    }

                    breaks.AddRange(new[] { a - 0.5, b + 0.5 });
                }
            }

            for (var i = 0; i < lines.Count; i++)
            for (var j = i + 1; j < lines.Count; j++)
            {
                // Where they are as high as each other.
                var (p, q) = (lines[i], lines[j]);
                var denominator = p.Fa / p.Fh - q.Fa / q.Fh;
                if (Math.Abs(denominator) > 1e-12) breaks.Add((q.F0 / q.Fh - p.F0 / p.Fh) / denominator);
            }

            var at = breaks.Where(a => a >= 0 && a <= length).Select(a => Math.Round(a, 3)).Distinct().OrderBy(a => a).ToList();
            var tops = at.Select(a => (A: a, H: Math.Min(height, lines.Where(l => l.Fh > 0 && Reaches(l, a)).Select(l => HeightOf(l, a)).DefaultIfEmpty(height).Min()))).ToList();
            var bases = at.Select(a => (A: a, H: Math.Max(0, lines.Where(l => l.Fh < 0 && Reaches(l, a)).Select(l => HeightOf(l, a)).DefaultIfEmpty(0).Max()))).ToList();
            if (tops.All(t => t.H >= height - 0.5) && bases.All(b => b.H <= 0.5)) return null;

            // Cut down to nothing at a point - a rake coming down to the floor - it is there no higher than its base.
            tops = tops.Zip(bases, (t, b) => (t.A, H: Math.Max(t.H, b.H))).ToList();

            var outline = bases.Select(b => new Point2D(b.A, Math.Round(b.H, 3)))
                .Concat(tops.AsEnumerable().Reverse().Select(t => new Point2D(t.A, Math.Round(t.H, 3))))
                .ToList();
            return Simplified(outline);
        }

        /// <summary>
        /// A solid's top along a wall, where it is not level: the highest of its points, seen square
        /// to the wall, joined over the top - a gable's two rakes, a wall under a lean-to's slope.
        /// Null where the top is level all along.
        /// </summary>
        private static IReadOnlyList<Point2D>? UpperHull(List<Point2D> elevation, double length, double height)
        {
            var sorted = elevation.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            var upper = new List<Point2D>();
            foreach (var p in sorted)
            {
                while (upper.Count >= 2 && (upper[^1] - upper[^2]).Cross(p - upper[^2]) >= 0) upper.RemoveAt(upper.Count - 1);
                upper.Add(p);
            }

            // The base corners at either end are not its top.
            if (upper.Count < 2 || upper.Where(p => p.Y > 0.5 || (p.X > 0.5 && p.X < length - 0.5)).All(p => p.Y >= height - 0.5)) return null;
            var outline = new List<Point2D> { new(0, 0), new(length, 0) };
            outline.AddRange(upper.AsEnumerable().Reverse().Select(p => new Point2D(Math.Clamp(Math.Round(p.X, 3), 0, length), Math.Round(p.Y, 3))));
            return Simplified(outline);
        }

        /// <summary>An outline without corners that are not corners: points on the line between their neighbours, and points twice over.</summary>
        private static IReadOnlyList<Point2D>? Simplified(List<Point2D> outline)
        {
            var points = new List<Point2D>();
            foreach (var p in outline)
                if (points.Count == 0 || points[^1].DistanceTo(p) > 0.5) points.Add(p);
            if (points.Count > 1 && points[0].DistanceTo(points[^1]) <= 0.5) points.RemoveAt(points.Count - 1);

            for (var changed = true; changed && points.Count > 3;)
            {
                changed = false;
                for (var i = 0; i < points.Count && points.Count > 3; i++)
                {
                    var (a, b, c) = (points[(i + points.Count - 1) % points.Count], points[i], points[(i + 1) % points.Count]);
                    if (Math.Abs((b - a).Cross(c - a)) > 0.5 * Math.Max(a.DistanceTo(c), 1)) continue;
                    points.RemoveAt(i);
                    changed = true;
                    break;
                }
            }

            return points.Count >= 3 && Polygon2D.Area(points) > 1 ? points : null;
        }

        /// <summary>The convex hull of points, anticlockwise.</summary>
        private static List<Point2D> ConvexHull(List<Point2D> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            if (sorted.Count < 3) return sorted;
            var hull = new List<Point2D>();
            foreach (var pass in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
            {
                var start = hull.Count;
                foreach (var p in pass)
                {
                    while (hull.Count >= start + 2 && (hull[^1] - hull[^2]).Cross(p - hull[^2]) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }

                hull.RemoveAt(hull.Count - 1);
            }

            return hull;
        }

        private static double Width(List<Point2D> hull, Vector2D across) =>
            hull.Max(p => across.Dot(p - Origin)) - hull.Min(p => across.Dot(p - Origin));

        /// <summary>
        /// Walls meeting as they meet here: the end of each on the middle line of the wall it runs
        /// into. Some programs draw a wall's line on one of its faces, or stop a wall at the face of
        /// the wall it meets; read down the middle of its body, such a wall stops short of the other's
        /// middle, or runs past it, by up to half the other's thickness - and then nothing joins and no
        /// room closes. Each end within that reach of another wall's middle line, not running along it,
        /// is carried on or cut back to it; its doors and windows and its outline go with its start.
        /// </summary>
        private void JoinEnds()
        {
            var walls = _walls.Values.Where(wall => !wall.IsCurved).ToList();
            var widths = walls.ToDictionary(wall => wall, wall => _document.GetWallType(wall)?.Width ?? 0);
            foreach (var wall in walls)
            foreach (var atStart in new[] { true, false })
            {
                var end = atStart ? wall.Start : wall.End;
                var outward = atStart ? -wall.Direction : wall.Direction;
                Point2D? best = null;
                var nearest = double.MaxValue;
                foreach (var other in walls)
                {
                    if (ReferenceEquals(other, wall) || other.LevelId != wall.LevelId) continue;
                    var along = other.Direction;
                    var turn = outward.Cross(along);
                    if (Math.Abs(turn) < 0.1) continue;

                    // Where this wall's line meets the other's: how far on from the end, and how far along the other.
                    var t = (other.Start - end).Cross(along) / turn;
                    var reach = widths[other] / 2 + widths[wall] / 2 + 10;
                    if (Math.Abs(t) > reach || Math.Abs(t) >= nearest) continue;
                    var meet = end + outward * t;
                    var s = along.Dot(meet - other.Start);
                    if (s < -widths[wall] / 2 - 10 || s > other.Length + widths[wall] / 2 + 10) continue;
                    (best, nearest) = (meet, Math.Abs(t));
                }

                if (best is not { } to || to.DistanceTo(end) < 0.5) continue;
                if (atStart) MoveStart(wall, to);
                else wall.End = to;
            }
        }

        /// <summary>A wall's start moved along its line: its doors and windows, and its outline, measured from it, kept where they were.</summary>
        private void MoveStart(CoreWall wall, Point2D to)
        {
            var shift = wall.Direction.Dot(to - wall.Start);
            wall.Start = to;
            foreach (var opening in _document.All<Opening>().Where(opening => opening.HostWallId == wall.Id))
                opening.DistanceAlongWall -= shift;
            if (wall.Profile is not { } profile) return;

            // Its corners at the start stay at the start; the rest keep their place in the building.
            wall.Profile = profile.Select(p => p.X <= 1e-6 ? p : new Point2D(Math.Max(0, p.X - shift), p.Y)).ToList();
            wall.ProfileLength -= shift;
        }

        private WallType WallTypeFor(IIfcWall wall, CompoundStructure structure)
        {
            var name = TypeName(wall);
            if (string.IsNullOrWhiteSpace(name)) name = Layers(wall).Set?.LayerSetName?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name)) name = $"Wall {structure.TotalWidth:0} mm";

            var key = "wall:" + name + ":" + string.Join(",", structure.Layers.Select(layer => $"{layer.MaterialId}/{layer.Thickness:0.#}"));
            if (_types.TryGetValue(key, out var known)) return (WallType)known;

            // One of the project's own, the same by name and thickness, is that type.
            var type = _document.TypesOf<WallType>().FirstOrDefault(candidate => candidate.Name == name && Math.Abs(candidate.Structure.TotalWidth - structure.TotalWidth) < 0.5);
            if (type is null)
            {
                type = new WallType(UniqueName(name), structure)
                {
                    Function = Property(wall, "Pset_WallCommon", "IsExternal") is true ? WallFunction.Exterior : WallFunction.Interior,
                    FireRating = Property(wall, "Pset_WallCommon", "FireRating")?.ToString() ?? string.Empty
                };
                _document.AddType(type);
            }

            _types[key] = type;
            return type;
        }

        private string UniqueName(string name)
        {
            var taken = _document.ElementTypes.Select(type => type.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!taken.Contains(name)) return name;
            return Enumerable.Range(2, 999).Select(i => $"{name} ({i})").First(candidate => !taken.Contains(candidate));
        }

        // ---- doors and windows -------------------------------------------------------------

        private bool ImportOpening(IIfcElement element)
        {
            // The wall it fills a hole in - or, where it says of none, the wall it stands in.
            var hole = element.FillsVoids.FirstOrDefault()?.RelatingOpeningElement;
            var host = hole?.VoidsElements?.RelatingBuildingElement;

            // Where the hole is, along the wall and up it: its shape, or the door's own.
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
            if (hole is not null) foreach (var item in Body(hole)) _geometry.Triangles(item, _geometry.Placement(hole.ObjectPlacement), mesh);
            if (mesh.IsEmpty) foreach (var item in Body(element)) _geometry.Triangles(item, _geometry.Placement(element.ObjectPlacement), mesh);
            if (mesh.IsEmpty) return false;

            CoreWall? wall = null;
            if (host is not null) _walls.TryGetValue(host.EntityLabel, out wall);
            else wall = WallAround(mesh);
            if (wall is null || _document.GetWallType(wall) is null) return false;

            var direction = (wall.End - wall.Start).NormalisedOrDefault(Vector2D.UnitX);
            var along = mesh.Positions.Select(p => direction.Dot(Plan(p) - wall.Start)).ToList();
            var (from, to) = (Math.Max(0, along.Min()), Math.Min(wall.Length, along.Max()));
            var (low, high) = (mesh.Positions.Min(p => p.Z), mesh.Positions.Max(p => p.Z));

            var (width, height) = element switch
            {
                IIfcDoor door => (door.OverallWidth is { } w ? _geometry.Length(w) : to - from, door.OverallHeight is { } h ? _geometry.Length(h) : high - low),
                IIfcWindow window => (window.OverallWidth is { } w ? _geometry.Length(w) : to - from, window.OverallHeight is { } h ? _geometry.Length(h) : high - low),
                _ => (to - from, high - low)
            };
            if (width < 1 || height < 1 || to - from < 1) return false;

            var baseElevation = (_document.FindLevel(wall.LevelId)?.Elevation ?? 0) + wall.BaseOffset;
            var isWindow = element is IIfcWindow;
            var type = OpeningTypeFor(element, isWindow, Math.Round(width, 1), Math.Round(height, 1));
            Opening opening = isWindow ? new CoreWindow { Id = IdOf(element) } : new Door { Id = IdOf(element) };
            opening.HostWallId = wall.Id;
            opening.TypeId = type.Id;
            opening.LevelId = wall.LevelId;
            opening.DistanceAlongWall = (from + to) / 2;
            opening.SillHeight = Math.Max(0, Math.Round(low - baseElevation, 3));
            opening.Mark = element.Tag?.ToString() ?? string.Empty;
            _document.Add(opening);
            _made[element.EntityLabel] = opening;
            _result.Count(isWindow ? "Windows" : "Doors");
            return true;
        }

        /// <summary>
        /// The wall a door or window stands in, where the file does not say: the one whose body its
        /// middle is in, in plan, along its length and between its base and top - the nearest such.
        /// </summary>
        private CoreWall? WallAround(Mesh3D mesh)
        {
            var middle = Plan(new Point3D(
                (mesh.Positions.Min(p => p.X) + mesh.Positions.Max(p => p.X)) / 2,
                (mesh.Positions.Min(p => p.Y) + mesh.Positions.Max(p => p.Y)) / 2, 0));
            var z = (mesh.Positions.Min(p => p.Z) + mesh.Positions.Max(p => p.Z)) / 2;

            CoreWall? best = null;
            var nearest = double.MaxValue;
            foreach (var wall in _walls.Values)
            {
                if (wall.IsCurved || _document.GetWallType(wall) is not { } type) continue;
                var bottom = (_document.FindLevel(wall.LevelId)?.Elevation ?? 0) + wall.BaseOffset;
                if (z < bottom || z > bottom + wall.UnconnectedHeight) continue;

                var along = wall.Direction.Dot(middle - wall.Start);
                var off = Math.Abs(wall.Direction.PerpendicularLeft().Dot(middle - wall.Start));
                if (along < 0 || along > wall.Length || off > type.Width / 2 + 50 || off >= nearest) continue;
                (best, nearest) = (wall, off);
            }

            return best;
        }

        private OpeningType OpeningTypeFor(IIfcElement element, bool isWindow, double width, double height)
        {
            var name = TypeName(element);
            if (string.IsNullOrWhiteSpace(name)) name = element.Name?.ToString() ?? (isWindow ? "Window" : "Door");
            var key = $"{(isWindow ? "window" : "door")}:{name}:{width:0.#}x{height:0.#}";
            if (_types.TryGetValue(key, out var known)) return (OpeningType)known;

            // One of the project's own, the same by name and size, is that type; else a copy of the first, sized.
            OpeningType? type = isWindow
                ? _document.TypesOf<WindowType>().FirstOrDefault(t => t.Name == name && Math.Abs(t.Width - width) < 0.5 && Math.Abs(t.Height - height) < 0.5)
                : _document.TypesOf<DoorType>().FirstOrDefault(t => t.Name == name && Math.Abs(t.Width - width) < 0.5 && Math.Abs(t.Height - height) < 0.5);
            if (type is null)
            {
                var label = UniqueName(_document.ElementTypes.Any(t => t.Name == name) ? $"{name} {width:0} x {height:0}" : name);
                OpeningType made = isWindow
                    ? _document.TypesOf<WindowType>().FirstOrDefault()?.Duplicate(label) ?? new WindowType(label, width, height)
                    : _document.TypesOf<DoorType>().FirstOrDefault()?.Duplicate(label) ?? new DoorType(label, width, height);
                (made.Width, made.Height) = (width, height);
                _document.AddType(made);
                type = made;
            }

            _types[key] = type;
            return type;
        }

        // ---- floors, roofs and ceilings ------------------------------------------------------

        /// <summary>An element laid flat - one outline extruded, or a solid with a level top and bottom: its outline in plan, its holes, its bottom and its top.</summary>
        private (List<Point2D> Outline, List<List<Point2D>> Holes, double Bottom, double Top)? Flat(IIfcProduct product) =>
            Extruded(product) ?? Prism(product);

        /// <summary>
        /// An element whose body is a solid - faces rather than an outline stood up - with a level top
        /// and bottom: a floor, a ceiling or a room drawn that way. Its outline and holes are the edges
        /// of its top that no two faces share; null where any point of it is neither at its top nor its bottom.
        /// </summary>
        private (List<Point2D> Outline, List<List<Point2D>> Holes, double Bottom, double Top)? Prism(IIfcProduct product)
        {
            var frame = _geometry.Placement(product.ObjectPlacement);
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
            foreach (var item in Body(product)) _geometry.Triangles(item, frame, mesh);
            if (mesh.TriangleCount < 4) return null;

            var (low, high) = (mesh.Positions.Min(p => p.Z), mesh.Positions.Max(p => p.Z));
            if (high - low < 1 || mesh.Positions.Any(p => Math.Abs(p.Z - low) > 1 && Math.Abs(p.Z - high) > 1)) return null;

            // The top's edges, each counted for the faces on it: those on one face only go round it.
            static (long, long) Key(Point3D p) => ((long)Math.Round(p.X * 100), (long)Math.Round(p.Y * 100));
            var edges = new Dictionary<((long, long), (long, long)), (Point3D A, Point3D B, int Count)>();
            var (positions, indices) = (mesh.Positions, mesh.Indices);
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var corners = new[] { positions[indices[i]], positions[indices[i + 1]], positions[indices[i + 2]] };
                if (corners.Any(p => Math.Abs(p.Z - high) > 1)) continue;
                for (var k = 0; k < 3; k++)
                {
                    var (a, b) = (corners[k], corners[(k + 1) % 3]);
                    var key = Key(a).CompareTo(Key(b)) < 0 ? (Key(a), Key(b)) : (Key(b), Key(a));
                    if (key.Item1 == key.Item2) continue;
                    edges[key] = edges.TryGetValue(key, out var seen) ? (seen.A, seen.B, seen.Count + 1) : (a, b, 1);
                }
            }

            var loops = IfcGeometry.Loops(edges.Values.Where(edge => edge.Count == 1).Select(edge => (edge.A, edge.B)).ToList())
                .Select(loop => loop.Select(Plan).ToList())
                .Where(loop => loop.Count >= 3 && Polygon2D.Area(loop) > 1)
                .OrderByDescending(Polygon2D.Area)
                .ToList();
            if (loops.Count == 0) return null;

            var outline = loops[0];
            var holes = loops.Skip(1).Where(loop => Polygon2D.Contains(outline, loop[0])).ToList();
            return (outline, holes, low, high);
        }

        /// <summary>An element made of one outline extruded straight up or down: its outline in plan, its bottom and its top.</summary>
        private (List<Point2D> Outline, List<List<Point2D>> Holes, double Bottom, double Top)? Extruded(IIfcProduct product)
        {
            var body = Body(product);
            if (body.Count != 1 || body[0] is not IIfcExtrudedAreaSolid extrusion) return null;

            var frame = _geometry.Placement(product.ObjectPlacement).Then(_geometry.Axis(extrusion.Position));
            var up = frame.Turn(IfcGeometry.Direction(extrusion.ExtrudedDirection));
            if (Math.Abs(Math.Abs(up.Z) - 1) > 1e-6 || Math.Abs(Math.Abs(frame.Z.Z) - 1) > 1e-6) return null;

            List<Point2D> ToPlan(IEnumerable<Point2D> points) => points.Select(p => Plan(frame.Apply(new Point3D(p.X, p.Y, 0)))).ToList();
            var outline = ToPlan(_geometry.Profile(extrusion.SweptArea));
            if (outline.Count < 3) return null;

            var holes = extrusion.SweptArea is IIfcArbitraryProfileDefWithVoids voids
                ? voids.InnerCurves.Select(curve => ToPlan(_geometry.Curve(curve))).Where(hole => hole.Count >= 3).ToList()
                : new List<List<Point2D>>();
            var depth = _geometry.Length(extrusion.Depth) * Math.Sign(up.Z);
            var (z0, z1) = (frame.Origin.Z, frame.Origin.Z + depth);
            return (outline, holes, Math.Min(z0, z1), Math.Max(z0, z1));
        }

        private bool ImportSlab(IIfcSlab slab)
        {
            if (Flat(slab) is not { } flat || flat.Top - flat.Bottom < 1) return false;
            var isRoof = slab.PredefinedType == IfcSlabTypeEnum.ROOF;
            var thickness = flat.Top - flat.Bottom;
            var structure = Structure(Layers(slab).Set);
            if (structure is not null && Math.Abs(structure.TotalWidth - thickness) > 1) structure = null;
            var level = LevelOf(slab, flat.Bottom);

            Slab made = isRoof
                ? new Roof { Id = IdOf(slab), TypeId = SlabTypeFor<RoofType>(slab, thickness, structure, (name, s) => new RoofType(name, s)).Id }
                : new Floor { Id = IdOf(slab), TypeId = SlabTypeFor<FloorType>(slab, thickness, structure, (name, s) => new FloorType(name, s)).Id };
            made.LevelId = level.Id;
            // A floor is held by its top, a roof by its underside - where it sits on its walls.
            made.HeightOffset = Math.Round((isRoof ? flat.Bottom : flat.Top) - level.Elevation, 3);
            made.SetBoundary(flat.Outline);
            if (made is Roof roof) roof.SetEdges(flat.Outline.Select(_ => new RoofEdge()));
            if (flat.Holes.Count > 0) made.SetHoles(flat.Holes);
            made.Mark = slab.Tag?.ToString() ?? string.Empty;
            _document.Add(made);
            _made[slab.EntityLabel] = made;
            _result.Count(isRoof ? "Roofs" : "Floors");
            return true;
        }

        private bool ImportRoof(IIfcRoof roof)
        {
            // A roof made of parts: its faces taken back into a roof by its footprint where they are the faces of one; where
            // they are not, the parts come in as themselves.
            if (roof.IsDecomposedBy.Any(relation => relation.RelatedObjects.Any()))
            {
                Pitched(roof);
                return true;
            }
            if (Flat(roof) is not { } flat || flat.Top - flat.Bottom < 1) return false;

            var level = LevelOf(roof, flat.Bottom);
            var made = new Roof { Id = IdOf(roof), TypeId = SlabTypeFor<RoofType>(roof, flat.Top - flat.Bottom, null, (name, s) => new RoofType(name, s)).Id, LevelId = level.Id, HeightOffset = Math.Round(flat.Bottom - level.Elevation, 3) };
            made.SetBoundary(flat.Outline);
            made.SetEdges(flat.Outline.Select(_ => new RoofEdge()));
            _document.Add(made);
            _made[roof.EntityLabel] = made;
            _result.Count("Roofs");
            return true;
        }

        /// <summary>
        /// A part that is one outline extruded square out of its own sloping plane, as a face of a pitched roof is built: its
        /// underside's plane, z = A x + B y + C, its outline in plan, and its thickness square to the plane. Null for anything
        /// else - a part with holes in it among them, which a roof by footprint would fill back in.
        /// </summary>
        private (List<Point2D> Outline, RoofPlane Plane, double Thickness)? Sloped(IIfcProduct product)
        {
            var body = Body(product);
            if (body.Count != 1 || body[0] is not IIfcExtrudedAreaSolid extrusion || extrusion.SweptArea is IIfcArbitraryProfileDefWithVoids) return null;

            var frame = _geometry.Placement(product.ObjectPlacement).Then(_geometry.Axis(extrusion.Position));
            var direction = Frame.Normalised(frame.Turn(IfcGeometry.Direction(extrusion.ExtrudedDirection)));
            var depth = _geometry.Length(extrusion.Depth);
            var points = _geometry.Profile(extrusion.SweptArea).Select(p => frame.Apply(new Point3D(p.X, p.Y, 0))).ToList();
            if (points.Count < 3 || depth <= 0) return null;

            // Extruded down, the profile is the top: the underside is the far face.
            if (direction.Z < 0) points = points.Select(p => new Point3D(p.X + direction.X * depth, p.Y + direction.Y * depth, p.Z + direction.Z * depth)).ToList();

            // The plane through the profile, which must lie flat in it and be no wall.
            var (a, b, c) = (points[0], points[1], points.Skip(2).OrderByDescending(p => Frame.Cross(Sub(points[1], points[0]), Sub(p, points[0])).Z is var z ? Math.Abs(z) : 0).First());
            var normal = Frame.Cross(Sub(b, a), Sub(c, a));
            if (Math.Abs(normal.Z) < 1e-9 * Math.Max(1, Frame.Dot(normal, normal))) return null;
            var (slopeA, slopeB) = (-normal.X / normal.Z, -normal.Y / normal.Z);
            var plane = new RoofPlane(slopeA, slopeB, a.Z - slopeA * a.X - slopeB * a.Y, 0);
            if (points.Any(p => Math.Abs(plane.HeightAt(new Point2D(p.X, p.Y)) - p.Z) > 1)) return null;

            // Square to it, the way a roof's build-up is measured.
            var unit = Frame.Normalised(normal);
            var thickness = depth * Math.Abs(Frame.Dot(direction, unit));
            return (points.Select(Plan).ToList(), plane, thickness);

            static Point3D Sub(Point3D p, Point3D q) => new(p.X - q.X, p.Y - q.Y, p.Z - q.Z);
        }

        /// <summary>
        /// A roof whose parts are its sloping faces, taken back into a roof by its footprint: their outlines joined into its
        /// outline, each edge an eave where the face behind it lies level along it and rises inward - at that face's pitch, its
        /// plate at that face's height there - and a gable where it does not. Kept only where the roof it makes is the one drawn:
        /// every face's middle at the height its own plane gives; otherwise false, the parts coming in as themselves.
        /// </summary>
        private bool Pitched(IIfcRoof roof)
        {
            var parts = roof.IsDecomposedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcProduct>().ToList();
            var faces = parts.Select(part => (Part: part, Face: Sloped(part))).ToList();
            if (faces.Count == 0 || faces.Any(entry => entry.Face is null)) return false;
            var shapes = faces.Select(entry => entry.Face!.Value).ToList();
            var thickness = shapes[0].Thickness;
            if (shapes.Any(face => Math.Abs(face.Thickness - thickness) > 1) || shapes.All(face => face.Plane.Rise < 1e-6)) return false;

            // The footprint: the faces' outlines, each joined to those it meets.
            var regions = new List<PolygonBoolean.Region>();
            foreach (var face in shapes)
            {
                var current = new PolygonBoolean.Region(face.Outline, Array.Empty<IReadOnlyList<Point2D>>());
                var apart = new List<PolygonBoolean.Region>();
                foreach (var region in regions)
                {
                    var joined = PolygonBoolean.Combine(new[] { region.Outer }.Concat(region.Holes).ToList(), new[] { current.Outer }.Concat(current.Holes).ToList(), BooleanOperation.Union);
                    if (joined.Count == 1) current = joined[0];
                    else apart.Add(region);
                }

                apart.Add(current);
                regions = apart;
            }

            if (regions.Count != 1) return false;
            var footprint = Straightened(regions[0].Outer);
            if (footprint.Count < 3) return false;
            if (Polygon2D.SignedArea(footprint) < 0) footprint.Reverse();

            // Each edge: what the face behind it does there.
            var edges = new List<(bool Eave, double Slope, double Plate)>();
            for (var i = 0; i < footprint.Count; i++)
            {
                var (from, to) = (footprint[i], footprint[(i + 1) % footprint.Count]);
                var along = (to - from).NormalisedOrDefault(Vector2D.UnitX);
                var inward = along.PerpendicularLeft();
                var middle = from.MidpointTo(to);
                var behind = shapes.Where(face => Polygon2D.Contains(face.Outline, middle + inward * 20)).Select(face => (RoofPlane?)face.Plane).FirstOrDefault();
                if (behind is not { } plane) return false;
                var level = Math.Abs(plane.A * along.X + plane.B * along.Y) <= 1e-3 * Math.Max(plane.Rise, 1e-9);
                var rises = plane.A * inward.X + plane.B * inward.Y > 1e-6;
                var eave = plane.Rise > 1e-4 && level && rises;
                edges.Add((eave, plane.SlopeDegrees, plane.HeightAt(middle)));
            }

            if (!edges.Any(edge => edge.Eave)) return false;
            var bottom = edges.Where(edge => edge.Eave).Min(edge => edge.Plate);
            var storey = LevelOf(roof, bottom);
            var structure = Structure(Layers(parts[0]).Set);
            if (structure is not null && Math.Abs(structure.TotalWidth - thickness) > 1) structure = null;
            var made = new Roof
            {
                Id = IdOf(roof), LevelId = storey.Id, HeightOffset = Math.Round(bottom - storey.Elevation, 3),
                TypeId = SlabTypeFor<RoofType>(roof, thickness, structure, (name, s) => new RoofType(name, s)).Id
            };
            made.SetBoundary(footprint);
            made.SetEdges(edges.Select(edge => new RoofEdge
            {
                DefinesSlope = edge.Eave,
                SlopeDegrees = edge.Eave ? Math.Round(edge.Slope, 4) : RoofEdge.DefaultSlopeDegrees,
                PlateOffset = edge.Eave ? Math.Round(edge.Plate - bottom, 3) : 0
            }));

            // The holes between its faces: openings through it, as a loop sketched inside its outline is.
            if (regions[0].Holes.Count > 0) made.SetOpenings(regions[0].Holes.Where(hole => hole.Count >= 3).Select(hole => new RoofOpening(hole.ToList(), new Guid?[hole.Count])));
            _document.Add(made);

            // The roof drawn, or none: each face's middle where its own plane has it.
            var surface = made.Surface(_document);
            if (shapes.Any(face => Math.Abs(surface.HeightAt(Polygon2D.Centroid(face.Outline, face.Outline[0])) - face.Plane.HeightAt(Polygon2D.Centroid(face.Outline, face.Outline[0]))) > 20))
            {
                _document.Remove(made);
                return false;
            }

            foreach (var part in parts) _handled.Add(part.EntityLabel);
            _made[roof.EntityLabel] = made;
            _result.Count("Roofs");
            return true;
        }

        /// <summary>
        /// A curtain wall made of its panels and its mullions and transoms, back as a curtain wall: its line the way its parts
        /// spread most in plan, through the middle of their depth, from end to end of them, from the lowest of them to the
        /// highest; its grid its own - each member standing taller than it is wide a mullion at its middle along the wall, each
        /// lying longer than it is tall a transom at its middle up it, those at its edges its borders. Its type the project's of
        /// the name it carries, or one made with its mullions' size. False where its parts are not one upright sheet - thicker
        /// than 600 mm across - leaving them to come in as themselves.
        /// </summary>
        private bool ImportCurtainWall(IIfcCurtainWall curtain)
        {
            var parts = curtain.IsDecomposedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcProduct>().ToList();
            if (parts.Count == 0) parts.Add(curtain);
            var all = new List<Point3D>();
            var members = new List<List<Point3D>>();
            var panels = new List<Point3D>();
            foreach (var part in parts)
            {
                var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
                foreach (var item in Body(part)) _geometry.Triangles(item, _geometry.Placement(part.ObjectPlacement), mesh);
                all.AddRange(mesh.Positions);
                if (part is IIfcMember && mesh.Positions.Count > 0) members.Add(mesh.Positions.ToList());
                if (part is IIfcPlate) panels.AddRange(mesh.Positions);
            }

            if (all.Count < 4) return false;

            // The way it runs: its points' spread in plan, the long way, as its own placement runs where that agrees.
            var (meanX, meanY) = (all.Average(p => p.X), all.Average(p => p.Y));
            var (xx, xy, yy) = (all.Average(p => (p.X - meanX) * (p.X - meanX)), all.Average(p => (p.X - meanX) * (p.Y - meanY)), all.Average(p => (p.Y - meanY) * (p.Y - meanY)));
            var angle = 0.5 * Math.Atan2(2 * xy, xx - yy);
            var along = new Vector2D(Math.Cos(angle), Math.Sin(angle));
            var placed = _geometry.Placement(curtain.ObjectPlacement).X;
            if (along.X * placed.X + along.Y * placed.Y < 0) along = along * -1;

            // Its own placement, where it runs level and within 5° of that, exactly: its parts' spread leans with whatever stands to one side.
            var level2D = new Vector2D(placed.X, placed.Y);
            if (Math.Abs(placed.Z) < 1e-6 && level2D.Length > 1e-9 && along.Dot(level2D.NormalisedOrDefault(along)) > Math.Cos(5 * Math.PI / 180)) along = level2D.NormalisedOrDefault(along);
            var across = along.PerpendicularLeft();
            var middle = new Point2D(meanX, meanY);
            double Along(Point3D p) => (p.X - meanX) * along.X + (p.Y - meanY) * along.Y;
            double Across(Point3D p) => (p.X - meanX) * across.X + (p.Y - meanY) * across.Y;

            var (from, to) = (all.Min(Along), all.Max(Along));
            var (near, far) = (all.Min(Across), all.Max(Across));
            var (bottom, top) = (all.Min(p => p.Z), all.Max(p => p.Z));
            if (far - near > 600 || to - from < 300 || top - bottom < 300) return false;
            // Through the middle of its panels, which its mullions may stand to one side of; of all of it where it has none.
            var depth = panels.Count > 0 ? (panels.Min(Across) + panels.Max(Across)) / 2 : (near + far) / 2;
            var length = to - from;

            // Its grid: each member a mullion or a transom by its shape, those along its edges its borders.
            var (verticals, horizontals, widths, depths) = (new List<double>(), new List<double>(), new List<double>(), new List<double>());
            var borders = false;
            foreach (var member in members)
            {
                var (s0, s1) = (member.Min(Along) - from, member.Max(Along) - from);
                var (z0, z1) = (member.Min(p => p.Z) - bottom, member.Max(p => p.Z) - bottom);
                var (wide, tall) = (s1 - s0, z1 - z0);
                depths.Add(member.Max(Across) - member.Min(Across));
                if (tall > 3 * wide)
                {
                    widths.Add(wide);
                    var at = (s0 + s1) / 2;
                    if (at > wide && at < length - wide) verticals.Add(at);
                    else borders = true;
                }
                else if (wide > 3 * tall)
                {
                    var at = (z0 + z1) / 2;
                    if (at > tall && at < top - bottom - tall) horizontals.Add(at);
                    else borders = true;
                }
            }

            static List<double> Distinct(IEnumerable<double> lines) =>
                lines.OrderBy(line => line).Aggregate(new List<double>(), (kept, line) => { if (kept.Count == 0 || line - kept[^1] > 5) kept.Add(Math.Round(line, 1)); return kept; });

            var level = LevelOf(curtain, bottom);
            var type = CurtainTypeFor(curtain, widths.Count > 0 ? widths.Average() : 50, depths.Count > 0 ? depths.Max() : 150, borders);
            var made = new CoreWall
            {
                Id = IdOf(curtain),
                Start = middle + along * from + across * depth, End = middle + along * to + across * depth,
                TypeId = type.Id, LevelId = level.Id,
                BaseOffset = Math.Round(bottom - level.Elevation, 3), UnconnectedHeight = Math.Round(top - bottom, 3),
                Mark = curtain.Tag?.ToString() ?? string.Empty,
                CurtainGrid = new CurtainGrid(Distinct(verticals), Distinct(horizontals))
            };
            _document.Add(made);
            foreach (var part in parts) _handled.Add(part.EntityLabel);
            _made[curtain.EntityLabel] = made;
            _result.Count("Curtain walls");
            return true;
        }

        /// <summary>One straight flight of a stair as its geometry shows it: where its first riser's middle is, which way it goes up, how wide, from what height to what, its treads' heights and how far apart they are, and the box round it in plan.</summary>
        private sealed record FlightShape(Point2D Start, Vector2D Up, double Width, double Length, double Bottom, double Top, IReadOnlyList<double> Treads, double Rise, double? Going,
            double MinX, double MinY, double MaxX, double MaxY);

        /// <summary>
        /// A stair back as a stair: one straight flight, or two at a quarter or half turn with a landing between - an L or a U -
        /// up its first flight's long way from the middle of its first riser, as wide as its flights, turning the way its second
        /// goes, so many risers to its landing, its well the gap between its flights; from the storey it stands on to the storey
        /// its top reaches, of the project's stair type of its name - or one made from it with its going and its rise. Laid out
        /// again and kept only where its flights and landing lie where the file has them. False for winders, a stair of more
        /// turns, or one whose top reaches no storey, leaving it to come in as its shape.
        /// </summary>
        private bool ImportStair(IIfcStair stair)
        {
            var parts = stair.IsDecomposedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcProduct>().ToList();
            var flights = parts.OfType<IIfcStairFlight>().ToList();
            var landings = parts.OfType<IIfcSlab>().ToList();
            if (flights.Count is < 1 or > 8 || landings.Count > flights.Count - 1) return false;
            if (flights.Any(flight => flight.PredefinedType is { } shape && shape is not (IfcStairFlightTypeEnum.STRAIGHT or IfcStairFlightTypeEnum.NOTDEFINED))) return false;
            var shapes = flights.Select(MeasureFlight).ToList();
            if (shapes.Any(shape => shape is null)) return false;
            var measured = shapes.Select(shape => shape!).OrderBy(shape => shape.Bottom).ToList();
            if (measured.Count == 1) return ImportStraightStair(stair, parts, measured[0]);
            if (measured.Count == 2 && ImportTurningStair(stair, parts, measured, landings)) return true;
            return ImportPathStair(stair, parts, measured, landings);
        }

        /// <summary>A flight's points, placed.</summary>
        private List<Point3D> PointsOf(IIfcProduct product)
        {
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Stair, default, string.Empty);
            foreach (var item in Body(product)) _geometry.Triangles(item, _geometry.Placement(product.ObjectPlacement), mesh);
            return mesh.Positions.ToList();
        }

        /// <summary>
        /// A straight flight measured: its long way in plan by its points' spread - then exactly, the line through its treads'
        /// middles - up it toward the end its steps are higher at; its first riser's middle at its low end; its rise the step its
        /// treads' heights are apart, and its going how far apart along it their middles are. None for one too small to be a flight.
        /// </summary>
        private FlightShape? MeasureFlight(IIfcStairFlight flight)
        {
            var points = PointsOf(flight);
            if (points.Count < 8) return null;

            // Its long way in plan, by the points' spread, and up it toward the higher end.
            var (meanX, meanY) = (points.Average(p => p.X), points.Average(p => p.Y));
            var (xx, xy, yy) = (points.Average(p => (p.X - meanX) * (p.X - meanX)), points.Average(p => (p.X - meanX) * (p.Y - meanY)), points.Average(p => (p.Y - meanY) * (p.Y - meanY)));
            var angle = 0.5 * Math.Atan2(2 * xy, xx - yy);
            var up = new Vector2D(Math.Cos(angle), Math.Sin(angle));
            double Along(Point3D p) => (p.X - meanX) * up.X + (p.Y - meanY) * up.Y;
            var (low, high) = (points.Min(Along), points.Max(Along));
            var lowEnd = points.Where(p => Along(p) < low + (high - low) / 4).Average(p => p.Z);
            var highEnd = points.Where(p => Along(p) > high - (high - low) / 4).Average(p => p.Z);
            if (highEnd < lowEnd)
            {
                up = up * -1;
                (low, high) = (-high, -low);
            }

            // Exactly, where its treads show it: the line through their middles, the lowest to the highest, uphill - the spread leaning
            // with a string or a nosing on one side, or wider than long in a short flight.
            // The line is fitted through every middle - the lowest and highest left out where there are five or more, a solid
            // stair's soffit gathering points at its foot and head that pull them aside.
            var levels = points.GroupBy(p => Math.Round(p.Z)).Where(level => level.Count() >= 4).OrderBy(level => level.Key)
                .Select(level => new Point2D(level.Average(p => p.X), level.Average(p => p.Y))).ToList();
            if (levels.Count >= 3 && (levels[^1] - levels[0]).Length > 300)
            {
                var fitted = levels.Count >= 5 ? levels.Skip(1).Take(levels.Count - 2).ToList() : levels;
                var (cx, cy) = (fitted.Average(p => p.X), fitted.Average(p => p.Y));
                var (sxx, sxy, syy) = (fitted.Average(p => (p.X - cx) * (p.X - cx)), fitted.Average(p => (p.X - cx) * (p.Y - cy)), fitted.Average(p => (p.Y - cy) * (p.Y - cy)));
                var along = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
                var line = new Vector2D(Math.Cos(along), Math.Sin(along));
                up = line.Dot(levels[^1] - levels[0]) >= 0 ? line : line * -1;
                (low, high) = (points.Min(Along), points.Max(Along));
            }

            var across = up.PerpendicularLeft();
            double Across(Point3D p) => (p.X - meanX) * across.X + (p.Y - meanY) * across.Y;
            var (near, far) = (points.Min(Across), points.Max(Across));
            var (bottom, top) = (points.Min(p => p.Z), points.Max(p => p.Z));
            var width = far - near;
            if (width < 500 || high - low < 200 || top - bottom < 150) return null;

            // Its treads: the heights its points gather at - a tread's top and its underside a tread's thickness below taken as
            // one, its top - the step between them its rise, the step along it between their middles its going.
            var gathered = new List<(double Z, List<Point3D> Points)>();
            foreach (var level in points.GroupBy(p => Math.Round(p.Z)).Where(level => level.Count() >= 4).OrderBy(level => level.Key))
                if (gathered.Count > 0 && level.Key - gathered[^1].Z < 80) gathered[^1] = (level.Key, gathered[^1].Points.Concat(level).ToList());
                else gathered.Add((level.Key, level.ToList()));
            var treads = gathered.Select(level => level.Z).ToList();
            var steps = treads.Zip(treads.Skip(1), (a, b) => b - a).Where(gap => gap is > 100 and < 250).OrderBy(gap => gap).ToList();
            var rise = steps.Count > 0 ? steps[steps.Count / 2] : 0;
            var middles = gathered.Select(level => level.Points.Average(Along)).ToList();
            var goings = middles.Zip(middles.Skip(1), (a, b) => b - a).Where(gap => gap is > 150 and < 450).OrderBy(gap => gap).ToList();
            double? going = goings.Count > 0 ? goings[goings.Count / 2] : null;

            // Its first riser where it stands on the floor - its first tread's nosing reaches out past it, higher up.
            var foot = points.Where(p => p.Z <= bottom + 1).ToList();
            var start = new Point2D(meanX, meanY) + up * (foot.Count > 0 ? foot.Min(Along) : low) + across * ((near + far) / 2);
            return new FlightShape(start, up, width, high - low, bottom, top, treads, rise, going, points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
        }

        /// <summary>The storey a stair's top reaches: one a rise over its top tread, or at its top; none where it reaches none above its foot.</summary>
        private Level? HeadOf(FlightShape last, Level foot)
        {
            var reached = last.Treads.Count > 0 ? last.Treads[^1] + last.Rise : last.Top;
            var head = _document.Levels.Where(level => Math.Abs(level.Elevation - reached) <= 60 || Math.Abs(level.Elevation - last.Top) <= 60)
                .OrderBy(level => Math.Min(Math.Abs(level.Elevation - reached), Math.Abs(level.Elevation - last.Top))).FirstOrDefault();
            return head is null || head.Elevation <= foot.Elevation ? null : head;
        }

        /// <summary>
        /// The stair type a stair comes in as: the project's whose name it carries - or, failing that, the first - where its going
        /// is the one measured and its risers come out as many; otherwise one made from it with the going and the rise measured,
        /// named for its going.
        /// </summary>
        private StairType? StairTypeFor(IIfcStair stair, double? going, double rise, double height)
        {
            var name = string.IsNullOrWhiteSpace(stair.Name) ? string.Empty : stair.Name.ToString()!;
            var named = _document.TypesOf<StairType>().Where(each => name.StartsWith(each.Name, StringComparison.Ordinal)).OrderByDescending(each => each.Name.Length).FirstOrDefault()
                        ?? _document.TypesOf<StairType>().FirstOrDefault();
            if (named is null || rise <= 0) return named;

            var risers = (int)Math.Round(height / rise);
            bool Fits(StairType type) => (going is not { } g || Math.Abs(type.Going - g) <= 1) && (int)Math.Ceiling(height / type.MaxRiser - 1e-9) == risers;
            if (Fits(named)) return named;

            var key = $"StairType:{named.Name}:{going:0}:{rise:0.0}";
            if (_types.TryGetValue(key, out var made)) return (StairType)made;
            var copy = named.Duplicate(UniqueName($"{named.Name} - {(going ?? named.Going):0} going"));
            (copy.Going, copy.MaxRiser) = (Math.Round(going ?? named.Going, 1), Math.Round(height / risers + 0.5, 1));
            _document.AddType(copy);
            _types[key] = copy;
            return copy;
        }

        private bool ImportStraightStair(IIfcStair stair, IReadOnlyList<IIfcProduct> parts, FlightShape flight)
        {
            var foot = LevelOf(stair, flight.Bottom);
            if (HeadOf(flight, foot) is not { } head) return false;
            if (StairTypeFor(stair, flight.Going, flight.Rise, head.Elevation - flight.Bottom) is not { } type) return false;

            var made = new Stair
            {
                Id = IdOf(stair), TypeId = type.Id, LevelId = foot.Id, TopLevelId = head.Id, Shape = StairShape.Straight,
                Start = flight.Start, Angle = Math.Round(Math.Atan2(flight.Up.Y, flight.Up.X) * 180 / Math.PI, 4),
                Width = Math.Round(flight.Width, 1), BaseOffset = Math.Round(flight.Bottom - foot.Elevation, 3), Mark = stair.Tag?.ToString() ?? string.Empty
            };
            _document.Add(made);
            foreach (var part in parts) _handled.Add(part.EntityLabel);
            _made[stair.EntityLabel] = made;
            _result.Count("Stairs");
            return true;
        }

        /// <summary>
        /// A stair of two straight flights at a quarter turn - an L - or a half turn - a U - with a landing between: turning the way
        /// its second flight goes from its first, so many risers to its landing, its well the gap across between its flights. Laid
        /// out again, it is kept only where its flights fall within 100 mm of where the file has them in plan and its landing within
        /// 30 mm of the height.
        /// </summary>
        /// <summary>
        /// A stair of straight flights with a landing between each two - a straight run broken by a landing, a three-quarter turn, a
        /// stair turning round a well on landings at its corners - back as a stair laid along its walking line: a stretch for each
        /// flight, as long as its treads at its going and half a landing at each end that turns, so each flight comes out with the
        /// treads it has; a turn at each landing, straight on or a right angle either way, as the next flight goes from the last.
        /// Laid out again, it is kept only where each flight falls within 100 mm of where the file has it in plan and each landing
        /// within 30 mm of its height; a turn of any other angle, or a landing deeper than the stair is wide, leaves it its shape.
        /// </summary>
        private bool ImportPathStair(IIfcStair stair, IReadOnlyList<IIfcProduct> parts, IReadOnlyList<FlightShape> flights, IReadOnlyList<IIfcSlab> landings)
        {
            var k = flights.Count;
            if (landings.Count != k - 1) return false;
            var rises = flights.Where(flight => flight.Rise > 0).Select(flight => flight.Rise).ToList();
            if (rises.Count == 0) return false;
            var rise = rises.Average();
            var goings = flights.Select(flight => flight.Going).OfType<double>().ToList();
            if (goings.Count == 0) return false;
            var going = goings.Average();

            // Each landing's top, lowest first; the turns, each the way the next flight goes from the last - right positive.
            var tops = landings.Select(landing => PointsOf(landing) is { Count: > 0 } points ? points.Max(p => p.Z) : double.NaN).OrderBy(z => z).ToList();
            if (tops.Any(double.IsNaN)) return false;
            var turns = new List<double>();
            for (var j = 0; j + 1 < k; j++)
            {
                var anticlockwise = Math.Atan2(flights[j].Up.Cross(flights[j + 1].Up), flights[j].Up.Dot(flights[j + 1].Up)) * 180 / Math.PI;
                var square = Math.Round(anticlockwise / 90) * 90;
                if (Math.Abs(anticlockwise - square) > 10 || Math.Abs(square) > 90) return false;
                turns.Add(-square + 0.0);
            }

            var foot = LevelOf(stair, flights[0].Bottom);
            if (HeadOf(flights[^1], foot) is not { } head) return false;
            if (StairTypeFor(stair, going, rise, head.Elevation - flights[0].Bottom) is not { } type) return false;

            // Each flight's treads: one fewer than its risers, from its foot to the landing or the floor it rises onto.
            var bottoms = new[] { flights[0].Bottom }.Concat(tops).ToList();
            var heads = tops.Append(head.Elevation).ToList();
            var counts = Enumerable.Range(0, k).Select(j => (int)Math.Round((heads[j] - bottoms[j]) / rise) - 1).ToList();
            if (counts.Any(count => count < 0)) return false;

            var width = flights.Min(flight => flight.Width);
            var legs = Enumerable.Range(0, k).Select(j => Math.Round(counts[j] * type.Going + (j > 0 ? width / 2 : 0) + (j < k - 1 ? width / 2 : 0), 3)).ToList();
            var made = new Stair
            {
                Id = IdOf(stair), TypeId = type.Id, LevelId = foot.Id, TopLevelId = head.Id, Shape = StairShape.Custom, Corner = StairCorner.Landing,
                Start = flights[0].Start, Angle = Math.Round(Math.Atan2(flights[0].Up.Y, flights[0].Up.X) * 180 / Math.PI, 4), Width = Math.Round(width, 1),
                BaseOffset = Math.Round(flights[0].Bottom - foot.Elevation, 3), Mark = stair.Tag?.ToString() ?? string.Empty
            };
            made.PathLengths.AddRange(legs);
            made.PathTurns.AddRange(turns);
            _document.Add(made);

            // Laid out again: each landing at its height, each flight's treads where the file's flight is.
            var layout = Stairs.Layout(_document, made);
            var steps = layout.Steps.OrderBy(step => step.Number).ToList();
            var laid = steps.Where(step => step.Kind == StairStepKind.Landing).ToList();
            bool Within(FlightShape flight, IEnumerable<StairStep> treads)
            {
                var outline = treads.SelectMany(step => step.Outline).ToList();
                return outline.Count == 0 ? flight.Treads.Count <= 1
                    : Math.Abs(outline.Min(p => p.X) - flight.MinX) <= 100 && Math.Abs(outline.Max(p => p.X) - flight.MaxX) <= 100
                      && Math.Abs(outline.Min(p => p.Y) - flight.MinY) <= 100 && Math.Abs(outline.Max(p => p.Y) - flight.MaxY) <= 100;
            }

            var fits = laid.Count == k - 1 && laid.Zip(tops, (landing, top) => Math.Abs(landing.Top - top) <= 30).All(near => near);
            for (var j = 0; fits && j < k; j++)
            {
                var (from, to) = (j == 0 ? 0 : laid[j - 1].Number, j == k - 1 ? int.MaxValue : laid[j].Number);
                fits = Within(flights[j], steps.Where(step => step.Kind == StairStepKind.Tread && step.Number > from && step.Number < to));
            }

            if (!fits)
            {
                _document.Remove(made);
                return false;
            }

            foreach (var part in parts) _handled.Add(part.EntityLabel);
            _made[stair.EntityLabel] = made;
            _result.Count("Stairs");
            return true;
        }

        private bool ImportTurningStair(IIfcStair stair, IReadOnlyList<IIfcProduct> parts, IReadOnlyList<FlightShape> flights, IReadOnlyList<IIfcSlab> landings)
        {
            var (first, second) = (flights[0], flights[1]);
            var turn = Math.Atan2(first.Up.Cross(second.Up), first.Up.Dot(second.Up)) * 180 / Math.PI;
            var left = first.Up.PerpendicularLeft();
            StairShape shape;
            bool turnsLeft;
            if (Math.Abs(Math.Abs(turn) - 90) <= 10) (shape, turnsLeft) = (StairShape.QuarterTurn, turn > 0);
            else if (Math.Abs(Math.Abs(turn) - 180) <= 10) (shape, turnsLeft) = (StairShape.HalfTurn, (second.Start - first.Start).Dot(left) > 0);
            else return false;

            // Its rise and going, as its flights have them between them; its landing's height, its top - or a rise over its first flight.
            var rises = flights.Where(flight => flight.Rise > 0).Select(flight => flight.Rise).ToList();
            if (rises.Count == 0) return false;
            var rise = rises.Average();
            var goings = flights.Select(flight => flight.Going).OfType<double>().ToList();
            double? going = goings.Count > 0 ? goings.Average() : null;
            var landingTop = landings.Count == 1 && PointsOf(landings[0]) is { Count: > 0 } slab ? slab.Max(p => p.Z) : first.Treads.Count > 0 ? first.Treads[^1] + rise : first.Top;
            var beforeTurn = (int)Math.Round((landingTop - first.Bottom) / rise);
            if (beforeTurn < 1) return false;

            var foot = LevelOf(stair, first.Bottom);
            if (HeadOf(second, foot) is not { } head) return false;
            if (StairTypeFor(stair, going, rise, head.Elevation - first.Bottom) is not { } type) return false;

            // A half turn's well: how far apart across its two flights' middles are, less a flight's width.
            var width = Math.Min(first.Width, second.Width);
            var well = shape == StairShape.HalfTurn ? Math.Max(0, Math.Abs(((second.Start - first.Start).Dot(left))) - width) : 100;
            var made = new Stair
            {
                Id = IdOf(stair), TypeId = type.Id, LevelId = foot.Id, TopLevelId = head.Id, Shape = shape, Corner = StairCorner.Landing, TurnsLeft = turnsLeft,
                Start = first.Start, Angle = Math.Round(Math.Atan2(first.Up.Y, first.Up.X) * 180 / Math.PI, 4), Width = Math.Round(width, 1),
                RisersBeforeTurn = beforeTurn, Well = Math.Round(well, 1), BaseOffset = Math.Round(first.Bottom - foot.Elevation, 3), Mark = stair.Tag?.ToString() ?? string.Empty
            };
            _document.Add(made);

            // Laid out again: each flight's treads where the file's flight is, the landing at its height.
            var layout = Stairs.Layout(_document, made);
            bool Within(FlightShape flight, IEnumerable<StairStep> steps)
            {
                var outline = steps.SelectMany(step => step.Outline).ToList();
                return outline.Count > 0 && Math.Abs(outline.Min(p => p.X) - flight.MinX) <= 100 && Math.Abs(outline.Max(p => p.X) - flight.MaxX) <= 100
                       && Math.Abs(outline.Min(p => p.Y) - flight.MinY) <= 100 && Math.Abs(outline.Max(p => p.Y) - flight.MaxY) <= 100;
            }

            var landing = layout.Steps.FirstOrDefault(step => step.Kind == StairStepKind.Landing);
            var fits = landing is not null && Math.Abs(landing.Top - landingTop) <= 30
                       && Within(first, layout.Steps.Where(step => step.Kind == StairStepKind.Tread && step.Number < landing.Number))
                       && Within(second, layout.Steps.Where(step => step.Kind == StairStepKind.Tread && step.Number > landing.Number));
            if (!fits)
            {
                _document.Remove(made);
                return false;
            }

            foreach (var part in parts) _handled.Add(part.EntityLabel);
            _made[stair.EntityLabel] = made;
            _result.Count("Stairs");
            return true;
        }

        /// <summary>The curtain wall type a curtain wall comes in as: the project's whose name it carries, or one made with its mullions.</summary>
        private CurtainWallType CurtainTypeFor(IIfcCurtainWall curtain, double mullionWidth, double mullionDepth, bool borders)
        {
            var name = TypeName(curtain);
            if (string.IsNullOrWhiteSpace(name)) name = curtain.Name?.ToString() ?? string.Empty;
            var known = _document.TypesOf<CurtainWallType>().Where(type => name.StartsWith(type.Name, StringComparison.Ordinal)).OrderByDescending(type => type.Name.Length).FirstOrDefault();
            if (known is not null) return known;
            if (string.IsNullOrWhiteSpace(name)) name = "Curtain Wall";
            var key = $"CurtainWallType:{name}";
            if (_types.TryGetValue(key, out var made)) return (CurtainWallType)made;
            var type = new CurtainWallType(UniqueName(name))
            {
                MullionWidth = Math.Round(Math.Clamp(mullionWidth, 20, 300)), MullionDepth = Math.Round(Math.Clamp(mullionDepth, 20, 600)), BorderMullions = borders
            };
            _document.AddType(type);
            type.TakeDepth(_document);
            _types[key] = type;
            return type;
        }

        /// <summary>An outline with the corners that are no corners taken out: points on a straight run between their neighbours.</summary>
        private static List<Point2D> Straightened(IReadOnlyList<Point2D> outline)
        {
            var points = outline.ToList();
            for (var changed = true; changed && points.Count > 3;)
            {
                changed = false;
                for (var i = 0; i < points.Count && points.Count > 3; i++)
                {
                    var (before, at, after) = (points[(i - 1 + points.Count) % points.Count], points[i], points[(i + 1) % points.Count]);
                    var (u, v) = (at - before, after - at);
                    if (u.Length < 1 || v.Length < 1 || Math.Abs(u.Cross(v)) <= u.Length * v.Length * 1e-6 && u.Dot(v) > 0)
                    {
                        points.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }

            return points;
        }

        private bool ImportCovering(IIfcCovering covering)
        {
            if (covering.PredefinedType != IfcCoveringTypeEnum.CEILING || Flat(covering) is not { } flat || flat.Top - flat.Bottom < 1) return false;
            var thickness = flat.Top - flat.Bottom;
            var level = LevelOf(covering, flat.Bottom);
            var ceiling = new Ceiling
            {
                Id = IdOf(covering),
                TypeId = SlabTypeFor<CeilingType>(covering, thickness, Structure(Layers(covering).Set), (name, s) => new CeilingType(name, s)).Id,
                LevelId = level.Id, HeightOffset = Math.Round(flat.Top - level.Elevation, 3)
            };
            ceiling.SetBoundary(flat.Outline);
            _document.Add(ceiling);
            _made[covering.EntityLabel] = ceiling;
            _result.Count("Ceilings");
            return true;
        }

        private T SlabTypeFor<T>(IIfcObject item, double thickness, CompoundStructure? structure, Func<string, CompoundStructure, T> make) where T : SlabType
        {
            var name = TypeName(item);
            if (string.IsNullOrWhiteSpace(name)) name = item.Name?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name)) name = $"{typeof(T).Name.Replace("Type", string.Empty)} {thickness:0} mm";
            var key = $"{typeof(T).Name}:{name}:{thickness:0.#}";
            if (_types.TryGetValue(key, out var known)) return (T)known;

            var type = _document.TypesOf<T>().FirstOrDefault(candidate => candidate.Name == name && Math.Abs(candidate.Structure.TotalWidth - thickness) < 0.5);
            if (type is null)
            {
                type = make(UniqueName(name), structure ?? CompoundStructure.Single(MaterialNamed("Concrete, Cast In Situ"), thickness));
                _document.AddType(type);
            }

            _types[key] = type;
            return type;
        }

        // ---- spaces and grids ----------------------------------------------------------------

        private bool ImportSpace(IIfcSpace space)
        {
            var frame = _geometry.Placement(space.ObjectPlacement);
            var location = Plan(frame.Origin);
            var bottom = frame.Origin.Z;

            // Its outline, from its body or the footprint drawn of it: the room is told by a point inside that.
            var outline = Flat(space) is { } flat ? flat.Outline : Footprint(space, frame);
            if (outline is not null) location = Inside(outline);
            if (Flat(space) is { } solid) bottom = solid.Bottom;

            var level = LevelOf(space, bottom);
            var hasLongName = !string.IsNullOrWhiteSpace(space.LongName);
            var room = new Room
            {
                Id = IdOf(space),
                Location = location, LevelId = level.Id,
                Name = hasLongName ? space.LongName!.ToString()! : space.Name?.ToString() ?? "Room",
                Number = hasLongName ? space.Name?.ToString() ?? string.Empty : string.Empty
            };
            _document.Add(room);
            _made[space.EntityLabel] = room;
            if (outline is not null) _spaces[room] = outline;
            _result.Count("Rooms");
            return true;
        }

        /// <summary>
        /// The dwellings of a block or a terrace: each IfcZone the file calls a dwelling, an apartment or a flat names its spaces' rooms
        /// into it. Zones of other kinds - a fire compartment, a heating zone - are left alone.
        /// </summary>
        private void ReadDwellings()
        {
            foreach (var zone in _model.Instances.OfType<IIfcZone>())
            {
                var kind = zone.ObjectType?.ToString() ?? string.Empty;
                if (!new[] { "Dwelling", "Apartment", "Flat" }.Contains(kind.Trim(), StringComparer.OrdinalIgnoreCase)) continue;
                var name = zone.Name?.ToString()?.Trim() ?? string.Empty;
                if (name.Length == 0) continue;
                foreach (var space in zone.IsGroupedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcSpace>())
                    if (_made.GetValueOrDefault(space.EntityLabel) is Room room)
                        room.Dwelling = name;
            }
        }

        /// <summary>
        /// Rooms the walls do not close - open to the room next door - parted by room separators
        /// where the file's outline of them runs with no wall along it, each line carried on to the
        /// middle of the wall it ends at, and laid once where two rooms share it. A room the walls
        /// close as the file draws it is left as it is.
        /// </summary>
        private void SeparateRooms()
        {
            var laid = new List<RoomSeparator>();

            // Each end where it is reached, the same for every line ending at the same point, so a chain of them stays joined.
            var reached = new Dictionary<(long, long), Point2D>();
            Point2D Reached(Point2D end, Vector2D outward, List<CoreWall> walls)
            {
                var key = ((long)Math.Round(end.X), (long)Math.Round(end.Y));
                if (!reached.TryGetValue(key, out var at)) reached[key] = at = Reach(end, outward, walls);
                return at;
            }

            // Which rooms the walls leave open, found together: each storey's walls split where they cross once, not once a room.
            List<(Room Room, List<Point2D> Outline)> open;
            using (ModelCache.Begin(_document))
                open = _spaces.Select(space => (Room: space.Key, Outline: space.Value))
                    .Where(space => RoomBoundary.Trace(_document, space.Room.LevelId, space.Room.Location) is var traced
                                    && !(traced.IsEnclosed && Math.Abs(traced.Area - Polygon2D.Area(space.Outline)) <= 0.1 * Polygon2D.Area(space.Outline)))
                    .ToList();

            foreach (var (room, outline) in open)
            {

                var walls = _walls.Values.Where(wall => wall.LevelId == room.LevelId && !wall.IsCurved && wall.RoomBounding).ToList();
                for (var i = 0; i < outline.Count; i++)
                {
                    var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
                    if (a.DistanceTo(b) < 10) continue;

                    // Along a wall's face: the wall bounds it there.
                    var middle = new Point2D((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                    var along = (b - a).NormalisedOrDefault(Vector2D.UnitX);
                    if (walls.Any(wall => Math.Abs(wall.Direction.Cross(along)) < 0.05
                                          && Line2D.DistanceFromSegment(middle, wall.Start, wall.End) <= (_document.GetWallType(wall)?.Width ?? 0) / 2 + 30))
                        continue;

                    // Laid already, for the room the other side.
                    if (laid.Any(line => line.LevelId == room.LevelId && Line2D.DistanceFromSegment(a, line.Start, line.End) <= 50 && Line2D.DistanceFromSegment(b, line.Start, line.End) <= 50))
                        continue;

                    var separator = new RoomSeparator { LevelId = room.LevelId, Start = Reached(a, -along, walls), End = Reached(b, along, walls) };
                    if (separator.Length < 10) continue;
                    _document.Add(separator);
                    laid.Add(separator);
                    _result.Count("Room separators");
                }
            }
        }

        /// <summary>
        /// An end of a room separator carried on - or back - to the middle of the wall it meets there,
        /// if one is within its thickness; else, where it carries on from a wall's face past the wall's
        /// end, moved onto that end.
        /// </summary>
        private Point2D Reach(Point2D end, Vector2D outward, List<CoreWall> walls)
        {
            var best = end;
            var nearest = double.MaxValue;
            foreach (var wall in walls)
            {
                var turn = outward.Cross(wall.Direction);
                if (Math.Abs(turn) < 0.1) continue;
                var t = (wall.Start - end).Cross(wall.Direction) / turn;
                var reach = (_document.GetWallType(wall)?.Width ?? 0) / 2 + 30;
                if (Math.Abs(t) > reach || Math.Abs(t) >= nearest) continue;
                var meet = end + outward * t;
                var s = wall.Direction.Dot(meet - wall.Start);
                if (s < -1 || s > wall.Length + 1) continue;
                (best, nearest) = (meet, Math.Abs(t));
            }

            if (nearest < double.MaxValue) return best;

            // Off the corner where walls end - diagonally, as far as their thickness puts it: onto that corner.
            foreach (var wall in walls)
            foreach (var corner in new[] { wall.Start, wall.End })
            {
                var off = corner.DistanceTo(end);
                if (off > 1.5 * (_document.GetWallType(wall)?.Width ?? 0) / 2 + 30 || off >= nearest) continue;
                (best, nearest) = (corner, off);
            }

            if (nearest < double.MaxValue) return best;
            foreach (var wall in walls)
            {
                var on = Line2D.ClosestPointOnSegment(end, wall.Start, wall.End);
                var off = on.DistanceTo(end);
                if (off > (_document.GetWallType(wall)?.Width ?? 0) / 2 + 30 || off >= nearest) continue;
                (best, nearest) = (on, off);
            }

            return best;
        }

        /// <summary>The outline drawn of an element's footprint - the largest of the closed curves given for it - in plan.</summary>
        private List<Point2D>? Footprint(IIfcProduct product, Frame frame) =>
            Items(product, "FootPrint")
                .SelectMany(item => item switch
                {
                    IIfcGeometricCurveSet set => set.Elements.OfType<IIfcCurve>(),
                    IIfcCurve curve => new[] { curve },
                    _ => Enumerable.Empty<IIfcCurve>()
                })
                .Select(curve => _geometry.Curve(curve).Select(p => Plan(frame.Apply(new Point3D(p.X, p.Y, 0)))).ToList())
                .Where(points => points.Count >= 3 && Polygon2D.Area(points) > 1)
                .OrderByDescending(Polygon2D.Area)
                .FirstOrDefault();

        /// <summary>A point well inside an outline: its middle, where that is inside it; else the middle of the largest piece it divides into.</summary>
        private static Point2D Inside(List<Point2D> outline)
        {
            var middle = Polygon2D.Centroid(outline, new Point2D(outline.Average(p => p.X), outline.Average(p => p.Y)));
            if (Polygon2D.Contains(outline, middle)) return middle;

            var pieces = Polygon2D.Triangulate(outline);
            if (pieces.Count == 0) return middle;
            var (a, b, c) = pieces.OrderByDescending(t => Math.Abs((outline[t.B] - outline[t.A]).Cross(outline[t.C] - outline[t.A]))).First();
            return new Point2D((outline[a].X + outline[b].X + outline[c].X) / 3, (outline[a].Y + outline[b].Y + outline[c].Y) / 3);
        }

        private bool ImportGrid(IIfcGrid grid)
        {
            var frame = _geometry.Placement(grid.ObjectPlacement);
            foreach (var axis in grid.UAxes.Concat(grid.VAxes).Concat(grid.WAxes ?? Enumerable.Empty<IIfcGridAxis>()))
            {
                var points = _geometry.Curve(axis.AxisCurve);
                if (points.Count < 2) continue;
                var (start, end) = (Plan(frame.Apply(new Point3D(points[0].X, points[0].Y, 0))), Plan(frame.Apply(new Point3D(points[^1].X, points[^1].Y, 0))));
                if (axis.SameSense is { } same && !(bool)same) (start, end) = (end, start);
                if (start.DistanceTo(end) < 1) continue;
                _document.Add(new Grid { Name = axis.AxisTag?.ToString() ?? string.Empty, Start = start, End = end, LevelId = _document.Levels[0].Id });
                _result.Count("Grids");
            }

            return true;
        }

        /// <summary>A single gridline written as an annotation, its ObjectType GRID - IFC's grid having two rows of axes at least - back as a gridline.</summary>
        private bool ImportGridLine(IIfcAnnotation note)
        {
            var frame = _geometry.Placement(note.ObjectPlacement);
            var curve = note.Representation?.Representations.SelectMany(each => each.Items).OfType<IIfcGeometricCurveSet>().SelectMany(set => set.Elements).OfType<IIfcCurve>().FirstOrDefault();
            if (curve is null) return false;
            var points = _geometry.Curve(curve);
            if (points.Count < 2) return false;
            var (start, end) = (Plan(frame.Apply(new Point3D(points[0].X, points[0].Y, 0))), Plan(frame.Apply(new Point3D(points[^1].X, points[^1].Y, 0))));
            if (start.DistanceTo(end) < 1) return false;
            _document.Add(new Grid { Name = note.Name?.ToString() ?? string.Empty, Start = start, End = end, LevelId = _document.Levels[0].Id });
            _result.Count("Grids");
            return true;
        }

        // ---- pipes, ducts and their systems -------------------------------------------------------

        private readonly Dictionary<int, Element> _segments = new();

        /// <summary>
        /// A pipe or duct segment from another program as a pipe or duct: its centre line the long way
        /// through its shape, its size across it - round where its section has many sides - on its storey,
        /// its kind from the system it is assigned to or its name.
        /// </summary>
        private bool ImportSegment(IIfcFlowSegment segment)
        {
            var typed = segment.IsTypedBy.FirstOrDefault()?.RelatingType;
            var isPipe = segment is IIfcPipeSegment || typed is IIfcPipeSegmentType;
            var isDuct = segment is IIfcDuctSegment || typed is IIfcDuctSegmentType;
            if (!isPipe && !isDuct) return false;
            var body = Body(segment);
            if (body.Count == 0) return false;
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Pipe, default, string.Empty);
            var frame = _geometry.Placement(segment.ObjectPlacement);
            foreach (var item in body) _geometry.Triangles(item, frame, mesh);
            // The long way through it: an extrusion's own direction, which a piece shorter than it is wide still has; else the way its points spread most.
            var along = body.Count == 1 && IfcGeometry.Unclipped(body[0]) is { Start: IIfcExtrudedAreaSolid extrusion }
                ? Frame.Normalised(frame.Then(_geometry.Axis(extrusion.Position)).Turn(IfcGeometry.Direction(extrusion.ExtrudedDirection)))
                : (Point3D?)null;
            if (mesh.IsEmpty || Axis(mesh.Positions, along) is not var (start, end, width, height, round)) return false;

            var level = LevelOf(segment, Math.Min(start.Z, end.Z));
            var named = $"{segment.Name} {typed?.Name} {SystemNameOf(segment)}".ToLowerInvariant();
            var kind = KindOf(segment) ?? KindFromName(named) ?? (isPipe ? SystemKind.ColdWater : SystemKind.SupplyAir);
            if (isPipe != (kind.Domain() == ConnectorDomain.Pipe)) kind = isPipe ? SystemKind.ColdWater : SystemKind.SupplyAir;
            Element made;
            if (isPipe)
            {
                var material = named.Contains("pvc") || named.Contains("soil") || Drainage.IsDrainage(kind) ? PipeMaterial.PvcU
                    : named.Contains("pex") || named.Contains("pe-x") || named.Contains("plastic") ? PipeMaterial.PeX
                    : named.Contains("stainless") ? PipeMaterial.StainlessSteel
                    : named.Contains("galv") || named.Contains("steel") ? PipeMaterial.GalvanisedSteel
                    : PipeMaterial.Copper;
                var type = _document.TypesOf<PipeType>().FirstOrDefault(each => each.Material == material) ?? _document.TypesOf<PipeType>().FirstOrDefault();
                made = new Pipe
                {
                    Id = IdOf(segment),
                    LevelId = level.Id, TypeId = type?.Id ?? Guid.Empty, Start = Plan(start), End = Plan(end), StartOffset = start.Z - level.Elevation, EndOffset = end.Z - level.Elevation,
                    Diameter = (width + height) / 2, Kind = kind
                };
            }
            else
            {
                var type = _document.TypesOf<DuctType>().FirstOrDefault(each => each.Material == DuctMaterial.GalvanisedSteel && each.Shape == (round ? DuctShape.Round : DuctShape.Rectangular))
                           ?? _document.TypesOf<DuctType>().FirstOrDefault();
                made = new Duct
                {
                    Id = IdOf(segment),
                    LevelId = level.Id, TypeId = type?.Id ?? Guid.Empty, Start = Plan(start), End = Plan(end), StartOffset = start.Z - level.Elevation, EndOffset = end.Z - level.Elevation,
                    Width = round ? (width + height) / 2 : width, Height = round ? (width + height) / 2 : height, Kind = kind
                };
            }

            made.Mark = segment.Name?.ToString() ?? string.Empty;
            _document.Add(made);
            _made[segment.EntityLabel] = made;
            _segments[segment.EntityLabel] = made;
            _result.Count(isPipe ? "Pipes" : "Ducts");
            return true;
        }

        /// <summary>
        /// A segment's centre line and size from its shape: the long way through its points, their middle
        /// on it, and how far they spread across it - square to it level and upright - and whether its
        /// section has many sides, as a round one has, or four.
        /// </summary>
        private static (Point3D Start, Point3D End, double Width, double Height, bool Round)? Axis(IReadOnlyList<Point3D> points, Point3D? along = null)
        {
            if (points.Count < 4) return null;
            var (cx, cy, cz) = (points.Average(p => p.X), points.Average(p => p.Y), points.Average(p => p.Z));
            double xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var p in points)
            {
                var (x, y, z) = (p.X - cx, p.Y - cy, p.Z - cz);
                (xx, xy, xz, yy, yz, zz) = (xx + x * x, xy + x * y, xz + x * z, yy + y * y, yz + y * z, zz + z * z);
            }

            // The direction they spread most: the covariance's leading eigenvector, by repeated multiplication - or the way it is extruded.
            var (ax, ay, az) = along is { } given ? (given.X, given.Y, given.Z) : (1.0, 0.7, 0.3);
            for (var i = 0; i < (along is null ? 100 : 0); i++)
            {
                var (nx, ny, nz) = (xx * ax + xy * ay + xz * az, xy * ax + yy * ay + yz * az, xz * ax + yz * ay + zz * az);
                var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (length < 1e-12) return null;
                (ax, ay, az) = (nx / length, ny / length, nz / length);
            }

            // Across it: level where it is not upright, then up across it - square to it, however steeply it rises.
            var (ux, uy, uz) = Math.Abs(az) > 0.95 ? (1.0, 0.0, 0.0) : (-ay, ax, 0.0);
            var onto = ux * ax + uy * ay + uz * az;
            (ux, uy, uz) = (ux - onto * ax, uy - onto * ay, uz - onto * az);
            var norm = Math.Sqrt(ux * ux + uy * uy + uz * uz);
            (ux, uy, uz) = (ux / norm, uy / norm, uz / norm);
            var (vx, vy, vz) = (ay * uz - az * uy, az * ux - ax * uz, ax * uy - ay * ux);
            double tMin = double.MaxValue, tMax = double.MinValue, uMin = double.MaxValue, uMax = double.MinValue, vMin = double.MaxValue, vMax = double.MinValue;
            var angles = new HashSet<int>();
            foreach (var p in points)
            {
                var (x, y, z) = (p.X - cx, p.Y - cy, p.Z - cz);
                var (t, u, v) = (x * ax + y * ay + z * az, x * ux + y * uy + z * uz, x * vx + y * vy + z * vz);
                (tMin, tMax, uMin, uMax, vMin, vMax) = (Math.Min(tMin, t), Math.Max(tMax, t), Math.Min(uMin, u), Math.Max(uMax, u), Math.Min(vMin, v), Math.Max(vMax, v));
                if (u * u + v * v > 1) angles.Add((int)Math.Round(Math.Atan2(v, u) * 180 / Math.PI / 5));
            }

            if (tMax - tMin < 1 || uMax - uMin < 1 || vMax - vMin < 1) return null;
            var (mu, mv) = ((uMin + uMax) / 2, (vMin + vMax) / 2);
            Point3D At(double t) => new(cx + ax * t + ux * mu + vx * mv, cy + ay * t + uy * mu + vy * mv, cz + az * t + uz * mu + vz * mv);
            if (angles.Count < 8) return (At(tMin), At(tMax), uMax - uMin, vMax - vMin, false);

            // Round: its diameter from its corners, which lie on the circle - its flats fall short of it.
            var radius = points.Max(p =>
            {
                var (x, y, z) = (p.X - cx, p.Y - cy, p.Z - cz);
                var (u, v) = (x * ux + y * uy + z * uz - mu, x * vx + y * vy + z * vz - mv);
                return Math.Sqrt(u * u + v * v);
            });
            return (At(tMin), At(tMax), 2 * radius, 2 * radius, true);
        }

        /// <summary>The kind of the system a segment is assigned to, by the system's predefined type; none where it is on none.</summary>
        private static SystemKind? KindOf(IIfcProduct product) =>
            product.HasAssignments.OfType<IIfcRelAssignsToGroup>().Select(relation => relation.RelatingGroup).OfType<IIfcSystem>()
                .Select(system => system is IIfcDistributionSystem distribution ? KindOf(distribution) : KindFromName($"{system.Name} {system.Description}".ToLowerInvariant()))
                .FirstOrDefault(kind => kind is not null);

        private static SystemKind? KindOf(IIfcDistributionSystem system) => system.PredefinedType switch
        {
            IfcDistributionSystemEnum.DOMESTICCOLDWATER or IfcDistributionSystemEnum.WATERSUPPLY => SystemKind.ColdWater,
            IfcDistributionSystemEnum.DOMESTICHOTWATER => SystemKind.HotWater,
            IfcDistributionSystemEnum.HEATING => SystemKind.Heating,
            IfcDistributionSystemEnum.CHILLEDWATER => SystemKind.ChilledWater,
            IfcDistributionSystemEnum.DRAINAGE or IfcDistributionSystemEnum.SEWAGE or IfcDistributionSystemEnum.WASTEWATER or IfcDistributionSystemEnum.DISPOSAL => SystemKind.Foul,
            IfcDistributionSystemEnum.RAINWATER or IfcDistributionSystemEnum.STORMWATER => SystemKind.Rainwater,
            IfcDistributionSystemEnum.GAS or IfcDistributionSystemEnum.FUEL => SystemKind.Gas,
            IfcDistributionSystemEnum.FIREPROTECTION => SystemKind.Sprinkler,
            IfcDistributionSystemEnum.EXHAUST => SystemKind.ExtractAir,
            // Air its name says returns or comes from outside; otherwise supplied.
            IfcDistributionSystemEnum.VENTILATION or IfcDistributionSystemEnum.AIRCONDITIONING =>
                KindFromName($"{system.Name} {system.LongName}".ToLowerInvariant()) is (SystemKind.ReturnAir or SystemKind.OutsideAir or SystemKind.ExtractAir) and var named ? named : SystemKind.SupplyAir,
            _ => KindFromName($"{system.Name} {system.LongName}".ToLowerInvariant())
        };

        /// <summary>The kind a name says: "Domestic Cold Water", "LTHW Flow", "CHW Return", "Supply Air".</summary>
        private static SystemKind? KindFromName(string name) =>
            name.Contains("chilled") || System.Text.RegularExpressions.Regex.IsMatch(name, @"\bchw\b") ? SystemKind.ChilledWater
            : name.Contains("cold") ? SystemKind.ColdWater
            : name.Contains("hot water") || name.Contains("dhw") ? SystemKind.HotWater
            : name.Contains("heating") || name.Contains("lthw") || name.Contains("radiator") ? SystemKind.Heating
            : name.Contains("rain") || name.Contains("storm") ? SystemKind.Rainwater
            : name.Contains("soil") || name.Contains("waste") || name.Contains("foul") || name.Contains("sanitary") || name.Contains("drain") ? SystemKind.Foul
            : name.Contains("sprinkler") || name.Contains("fire protection") ? SystemKind.Sprinkler
            : name.Contains("gas") ? SystemKind.Gas
            : name.Contains("extract") || name.Contains("exhaust") ? SystemKind.ExtractAir
            : name.Contains("return air") || System.Text.RegularExpressions.Regex.IsMatch(name, @"^return\b") ? SystemKind.ReturnAir
            : name.Contains("supply air") || name.Contains("ventilation") ? SystemKind.SupplyAir
            : name.Contains("outside air") || name.Contains("intake") || name.Contains("fresh air") ? SystemKind.OutsideAir
            : null;

        private static string SystemNameOf(IIfcProduct product) =>
            product.HasAssignments.OfType<IIfcRelAssignsToGroup>().Select(relation => relation.RelatingGroup).OfType<IIfcSystem>().Select(system => system.Name?.ToString()).FirstOrDefault() ?? string.Empty;

        /// <summary>The distribution systems the pipes and ducts are on - IFC4's, or IFC2x3's systems - as systems of their kind with them on them.</summary>
        private void ReadSystems()
        {
            foreach (var system in _model.Instances.OfType<IIfcSystem>().Where(system => system is not (IIfcZone or IIfcStructuralAnalysisModel)))
            {
                var members = system.IsGroupedBy.SelectMany(relation => relation.RelatedObjects).OfType<IIfcProduct>()
                    .Select(product => _segments.GetValueOrDefault(product.EntityLabel)).OfType<Element>().ToList();
                if (members.Count == 0) continue;
                var kind = members[0] switch { Pipe pipe => pipe.Kind, Duct duct => duct.Kind, _ => SystemKind.ColdWater };
                var made = new MepSystem { Kind = kind, Name = string.IsNullOrWhiteSpace(system.Name) ? MepSystems.NextName(_document, kind) : system.Name!.ToString()! };
                _document.Add(made);
                foreach (var member in members)
                    switch (member)
                    {
                        case Pipe pipe when pipe.Kind == kind: pipe.SystemId = made.Id; break;
                        case Duct duct when duct.Kind == kind: duct.SystemId = made.Id; break;
                    }

                _made[system.EntityLabel] = made;
                _result.Count("Systems");
            }
        }

        // ---- everything else, as its shape -------------------------------------------------------

        private void ImportShape(IIfcProduct product)
        {
            var body = Body(product);
            if (body.Count == 0) return;

            // Its shape in its own frame where it stands upright - so things alike share a type - else as it is.
            var frame = _geometry.Placement(product.ObjectPlacement);
            var upright = frame.IsUpright;
            var mesh = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
            foreach (var item in body) _geometry.Triangles(item, upright ? Frame.Identity with { Scale = frame.Scale } : frame, mesh);
            if (mesh.IsEmpty)
            {
                _result.Notes.Add($"{Describe(product)} has a shape this does not read: left out.");
                return;
            }

            // Turned square to its own long side, so its box fits it in plan: a thing set at an angle
            // within its frame, or with no upright frame to turn it by.
            var turn = Squared(mesh);
            if (turn != 0) mesh = Turned(mesh, -turn);

            var category = CategoryOf(product);
            var name = TypeName(product);
            if (string.IsNullOrWhiteSpace(name)) name = string.IsNullOrWhiteSpace(product.Name) ? Kind(product) : product.Name!.ToString()!;
            var (minX, maxX) = (mesh.Positions.Min(p => p.X), mesh.Positions.Max(p => p.X));
            var (minY, maxY) = (mesh.Positions.Min(p => p.Y), mesh.Positions.Max(p => p.Y));
            // Things alike are one type: the same shape point for point, not just the same size -
            // a roof's two slopes are the same size, and lean opposite ways.
            var shape = new HashCode();
            foreach (var p in mesh.Positions)
            {
                shape.Add(Math.Round(p.X - minX));
                shape.Add(Math.Round(p.Y - minY));
                shape.Add(Math.Round(p.Z));
            }

            var key = $"shape:{product.ExpressType.Name}:{name}:{maxX - minX:0}x{maxY - minY:0}x{mesh.Positions.Max(p => p.Z) - mesh.Positions.Min(p => p.Z):0}:{mesh.TriangleCount}:{shape.ToHashCode()}";
            if (!_types.TryGetValue(key, out var known))
            {
                if (ComponentMeshes.From(mesh.Positions.ToList(), mesh.Indices.ToList(), ModelUnits.Millimetres, yUp: false, $"IFC {product.ExpressType.Name}") is not { } fitted)
                {
                    _result.Notes.Add($"{Describe(product)} has a shape too small or broken to keep: left out.");
                    return;
                }

                var type = new ComponentType(UniqueName($"{Kind(product)} - {name}"), category, ComponentForm.Custom, fitted.Width, fitted.Depth, fitted.Height)
                {
                    Mesh = fitted.Mesh, AgainstWall = false, Placement = ComponentPlacement.Freestanding
                };
                _document.AddType(type);
                known = type;
                _types[key] = type;
            }

            var componentType = (ComponentType)known;

            // Where its box stands: the middle of it in plan, its underside, turned as it was.
            var middle = Turn(new Point3D((minX + maxX) / 2, (minY + maxY) / 2, mesh.Positions.Min(p => p.Z)), turn);
            var world = upright ? frame.Apply(middle) : middle;
            var level = LevelOf(product, world.Z);
            var placed = new Component
            {
                Id = IdOf(product),
                TypeId = componentType.Id, LevelId = level.Id, Location = Plan(world),
                Rotation = Math.Round((upright ? frame.Rotation : 0) + turn * 180 / Math.PI, 6),
                Elevation = Math.Round(world.Z - level.Elevation, 3),
                Mark = (product as IIfcElement)?.Tag?.ToString() ?? string.Empty
            };
            _document.Add(placed);
            _made[product.EntityLabel] = placed;
            _result.Count(category switch
            {
                BuiltInCategory.Furniture => "Furniture",
                BuiltInCategory.PlumbingFixtures => "Sanitary fittings",
                _ => "Other elements"
            });
        }

        /// <summary>
        /// How far a shape is turned from square in plan, radians: the turn that makes the box round
        /// it smallest, within an eighth of a turn either way; none where square already fits it near enough.
        /// </summary>
        private static double Squared(Mesh3D mesh)
        {
            var hull = ConvexHull(mesh.Positions.Select(p => new Point2D(p.X, p.Y)).ToList());
            if (hull.Count < 3) return 0;

            double Box(double angle)
            {
                var (cos, sin) = (Math.Cos(-angle), Math.Sin(-angle));
                var xs = hull.Select(p => p.X * cos - p.Y * sin).ToList();
                var ys = hull.Select(p => p.X * sin + p.Y * cos).ToList();
                return (xs.Max() - xs.Min()) * (ys.Max() - ys.Min());
            }

            var square = Box(0);
            var (best, least) = (0.0, square);
            for (var i = 0; i < hull.Count; i++)
            {
                var edge = hull[(i + 1) % hull.Count] - hull[i];
                var angle = Math.Atan2(edge.Y, edge.X);
                angle -= Math.Round(angle / (Math.PI / 2)) * (Math.PI / 2);
                var area = Box(angle);
                if (area < least) (best, least) = (angle, area);
            }

            return least < square * 0.95 ? best : 0;
        }

        private static Point3D Turn(Point3D p, double angle)
        {
            var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
            return new Point3D(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos, p.Z);
        }

        private static Mesh3D Turned(Mesh3D mesh, double angle)
        {
            var turned = new Mesh3D(Guid.Empty, Guid.Empty, MeshKind.Wall, default, string.Empty);
            var points = mesh.Positions.Select(p => Turn(p, angle)).ToList();
            for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
                turned.AddTriangle(points[mesh.Indices[i]], points[mesh.Indices[i + 1]], points[mesh.Indices[i + 2]]);
            return turned;
        }

        /// <summary>What a kind of IFC element is called here: "Stair", "Railing", "Column".</summary>
        private static string Kind(IIfcProduct product)
        {
            var name = product.ExpressType.Name;
            if (name.StartsWith("Ifc", StringComparison.Ordinal)) name = name[3..];
            if (name.EndsWith("StandardCase", StringComparison.Ordinal)) name = name[..^"StandardCase".Length];
            return string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]) ? " " + c : c.ToString()));
        }

        private static BuiltInCategory CategoryOf(IIfcProduct product) => product switch
        {
            IIfcFurniture or IIfcFurnishingElement => BuiltInCategory.Furniture,
            IIfcSanitaryTerminal => BuiltInCategory.PlumbingFixtures,
            IIfcLightFixture => BuiltInCategory.LightingFixtures,
            IIfcSpaceHeater => BuiltInCategory.MechanicalEquipment,
            IIfcFlowTerminal terminal when terminal.IsTypedBy.FirstOrDefault()?.RelatingType is IIfcSanitaryTerminalType => BuiltInCategory.PlumbingFixtures,
            _ => BuiltInCategory.GenericModels
        };
    }
}
