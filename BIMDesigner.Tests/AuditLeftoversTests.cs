using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// The audit of 2026-12-04's last leftovers (round 193): a curtain wall's parts classified, one aggregation a whole, a cast stair's own waist,
/// a railing's infill saying what it is made of, and the US's own specialist types - its elevator held to the ADA's Table 407.4.1.
/// </summary>
[Collection("Wpf")]
public class AuditLeftoversTests
{
    private static IEnumerable<string> CodesOf(IIfcObjectDefinition item) =>
        item.HasAssociations.OfType<IIfcRelAssociatesClassification>().Select(relation => relation.RelatingClassification).OfType<IIfcClassificationReference>()
            .Select(reference => reference.Identification.ToString() ?? string.Empty);

    [Fact]
    public void ACurtainWallsPartsAreClassifiedAndAggregatedOnce()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<CurtainWallType>().Single(t => t.Name.Contains("Storefront"));
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        var stair = new Stair { TypeId = document.TypesOf<StairType>().First().Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(2000, 3000), Angle = 90, Width = 1000 };
        document.Add(stair);

        using var model = IfcExport.Build(document);

        // The glass as insulated glass units (Pr_25_71_33_42), each mullion as its type's metal mullions and transoms (Pr_20_76_51_51).
        var panels = Assert.Single(model.Instances.OfType<IIfcPlate>());
        Assert.Contains("Pr_25_71_33_42", CodesOf(panels));
        Assert.All(model.Instances.OfType<IIfcMember>().Where(member => member.PredefinedType == IfcMemberTypeEnum.MULLION),
            member => Assert.Contains("Pr_20_76_51_51", CodesOf(member)));

        // One IfcRelAggregates a whole: the stair's flights, landings and railings in one, the building's storeys in one.
        var wholes = model.Instances.OfType<IIfcRelAggregates>().GroupBy(relation => relation.RelatingObject).ToList();
        Assert.All(wholes, whole => Assert.Single(whole));
        var stairs = Assert.Single(wholes, whole => whole.Key is IIfcStair).Single();
        Assert.True(stairs.RelatedObjects.Count() > 1);
    }

    [Fact]
    public void ACastStairsWaistIsItsOwnDrawnAndSaid()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<StairType>().First(candidate => candidate.Construction == StairConstruction.Concrete);
        Assert.Equal(150, type.WaistThickness);
        Assert.Contains(type.GetTypeParameters(document), parameter => parameter.Definition.Name == "Waist Thickness");
        Assert.DoesNotContain(document.TypesOf<StairType>().First(candidate => candidate.Construction == StairConstruction.Timber).GetTypeParameters(document),
            parameter => parameter.Definition.Name == "Waist Thickness");
        var stair = new Stair { TypeId = type.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(0, 0), Angle = 90, Width = 1000 };
        document.Add(stair);
        var thin = BaseQuantities.Volume(StairModel.Meshes(document, stair));

        // 200 square to the pitch: 50 more under the whole flight, so much more concrete as the soffit's area by 50.
        type.WaistThickness = 200;
        var thick = BaseQuantities.Volume(StairModel.Meshes(document, stair));
        Assert.True(thick > thin * 1.1, $"{thin / 1e9:0.000} m³ to {thick / 1e9:0.000}");

        using (var model = IfcExport.Build(document))
        {
            var flights = model.Instances.OfType<IIfcStairFlight>().ToList();
            Assert.NotEmpty(flights);
            var said = flights.SelectMany(flight => flight.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>())
                .Where(set => set.Name == "Pset_StairFlightCommon").SelectMany(set => set.HasProperties.OfType<IIfcPropertySingleValue>())
                .First(property => property.Name == "WaistThickness");
            Assert.Equal(200, Convert.ToDouble(said.NominalValue!.Value), 6);
        }

        var path = Path.Combine(Path.GetTempPath(), $"waist-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            Assert.Equal(200, ProjectFile.Load(path).FindType<StairType>(type.Id)!.WaistThickness);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ARailingNamedForNothingIsMadeOfWhatItsInfillIs()
    {
        var document = BimDocument.CreateDefault();
        var type = new RailingType("Guard 1100 - Type A") { Infill = RailingInfill.Cables };
        document.AddType(type);
        var railing = new Railing { TypeId = type.Id, LevelId = document.Levels[0].Id };
        railing.SetPath(new[] { new Point2D(0, 0), new Point2D(3000, 0) });
        document.Add(railing);
        using var model = IfcExport.Build(document);
        var made = model.Instances.OfType<IIfcRailing>().Single().HasAssociations.OfType<IIfcRelAssociatesMaterial>().Select(relation => relation.RelatingMaterial).OfType<IIfcMaterial>().Single();
        Assert.Equal("Stainless Steel", made.Name.ToString());
    }

    [Fact]
    public void AUsProjectHasItsOwnSpecialistTypesAndItsElevatorIsHeldToTheAda()
    {
        var document = BimDocument.CreateDefault();
        var english = BimDocument.CreateDefault();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Ada;
        foreach (var name in new[] { "Elevator - Car 80 x 51 in, Door 42 in Centered", "Fire Alarm Control Unit - UL 864", "Manual Pull Station - Double Action, UL 38", "EV Charger - Level 2, 7.7 kW Wall",
                     "Grease Interceptor - Hydromechanical 50 gpm", "Wheelchair Space - 36 x 48 in", "Exit Sign - LED, UL 924" })
        {
            var type = document.ElementTypes.Single(each => each.Name == name);
            Assert.True(ProjectTemplates.Fits(document, type), name);
            Assert.False(ProjectTemplates.Fits(english, english.ElementTypes.Single(each => each.Name == name)), name);
            // Coded as England's of their kind are; a wheelchair space, a place kept clear, is no product Uniclass names.
            Assert.Equal(name.StartsWith("Wheelchair", StringComparison.Ordinal), string.IsNullOrEmpty(type.ClassificationCode));
        }

        // Table 407.4.1: 80 x 51 in is its first row, 60 x 60 its last; a car 54 in square meets none.
        Assert.Equal((2030.0, 1295.0), (Lifts.AdaCars[0].Wide, Lifts.AdaCars[0].Deep));
        var level = document.Levels[0].Id;
        Component Car(string type)
        {
            var family = document.TypesOf<ComponentType>().Single(each => each.Name == type);
            var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = level, Location = new Point2D(0, 0) };
            document.Add(piece);
            return piece;
        }

        Assert.Empty(Lifts.Problems(document, Car("Elevator - Car 60 x 60 in, Door 36 in"), ClearanceStandard.Ada));
        var small = document.TypesOf<ComponentType>().Single(each => each.Name == "Elevator - Car 60 x 60 in, Door 36 in").Duplicate("Elevator - Car 54 x 54 in");
        small.Width = small.Depth = 54 * 25.4;
        document.AddType(small);
        var problem = Assert.Single(Lifts.Problems(document, Car("Elevator - Car 54 x 54 in"), ClearanceStandard.Ada));
        Assert.Equal("its car is 54 in side to side and 54 in from its back wall to its front return.", problem.Said);
        Assert.Contains("Table 407.4.1", problem.Rule);
    }
}
