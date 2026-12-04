using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// What the whole-project audit of 2026-12-04 found and fixed: IFC values in the wrong units, sets on the wrong things, the services written after what
/// classifies them; a person's view worked out too slowly; a house's rules and England's in the wrong buildings and projects.
/// </summary>
public class WholeProjectAuditTests
{
    private static IIfcValue? Property(IIfcObject product, string set, string name) =>
        product.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Where(each => each.Name == set)
            .SelectMany(each => each.HasProperties).OfType<IIfcPropertySingleValue>().FirstOrDefault(each => each.Name == name)?.NominalValue;

    private static BimDocument Box(out Wall first)
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var type = document.TypesOf<WallType>().First(each => each.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var corners = new[] { new Point2D(0, 0), new Point2D(5000, 0), new Point2D(5000, 4000), new Point2D(0, 4000) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = ground, UnconnectedHeight = 3000 }).ToList();
        foreach (var wall in walls) document.Add(wall);
        document.Add(new Room { LevelId = ground, Location = new Point2D(2500, 2000), Name = "Office" });
        first = walls[0];
        return document;
    }

    [Fact]
    public void AreasAndVolumesGoToTheIfcInItsSquareAndCubicMetres()
    {
        var document = Box(out _);
        var room = document.All<Room>().Single();
        var area = room.GetInstanceParameters(document).Single(parameter => parameter.Name == "Area");
        var squareMillimetres = Convert.ToDouble(area.Value);

        using var model = IfcExport.Build(document);
        var space = model.Instances.OfType<IIfcSpace>().Single();
        Assert.Equal(squareMillimetres / 1e6, (double)Property(space, "BIMDesigner_Parameters", "Area")!.Value, 6);
        Assert.InRange((double)Property(space, "BIMDesigner_Parameters", "Area")!.Value, 10, 25);
        Assert.Null(Property(space, "Pset_SpaceCommon", "Category"));
    }

    [Fact]
    public void TheServicesAreClassifiedAndTheCostsHaveACurrency()
    {
        var document = Box(out _);
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        Assert.Equal("Pr_65_52_63_17", copper.ClassificationCode);
        var pipe = new Pipe { TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(500, 500), End = new Point2D(3000, 500), StartOffset = 2400, EndOffset = 2400, Diameter = 22 };
        document.Add(pipe);
        var lift = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Lift);
        document.Add(new Component { TypeId = lift.Id, TypeKind = lift.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(1500, 2000) });

        using var model = IfcExport.Build(document);
        var segment = model.Instances.OfType<IIfcPipeSegment>().Single();
        var coded = model.Instances.OfType<IIfcRelAssociatesClassification>()
            .Single(relation => (relation.RelatingClassification as IIfcClassificationReference)?.Identification?.ToString() == "Pr_65_52_63_17");
        Assert.Contains(segment, coded.RelatedObjects);
        Assert.Equal("GBP", model.Instances.OfType<IIfcMonetaryUnit>().Single().Currency.ToString());

        // A lift's common set is a transport element's - not a proxy's - and holds no sizes the set does not have.
        var transport = model.Instances.OfType<IIfcTransportElement>().Single();
        Assert.NotNull(transport.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().SingleOrDefault(set => set.Name == "Pset_TransportElementCommon"));
        Assert.Null(Property(transport, "Pset_TransportElementCommon", "NominalLength"));
        Assert.Empty(transport.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Where(set => set.Name == "Pset_BuildingElementProxyCommon"));

        var path = Path.Combine(Path.GetTempPath(), $"audit-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, path);
            Assert.DoesNotContain("'EaveHeight'", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void AnOfficesPartyWallIsAWallCommonToTwoBuildingsOfTheBuildingsPeriod()
    {
        var document = Box(out var wall);
        document.ProjectInformation.BuildingType = "Office";
        var type = document.GetWallType(wall)!.Duplicate("Party Wall - Unrated");
        type.Separating = true;
        type.FireRating = string.Empty;
        document.AddType(type);
        wall.TypeId = type.Id;

        var problem = WallRules.Problems(document, wall, document.ProjectInformation.ClearanceStandard).Single(each => each.Rule.Contains("8.15b", StringComparison.Ordinal));
        Assert.StartsWith("it is a wall common to two buildings", problem.Said);
        Assert.Contains($"{Math.Max(30, FireCompartments.Minutes(document))} minutes", problem.Rule);
        Assert.DoesNotContain(WallRules.Problems(document, wall, document.ProjectInformation.ClearanceStandard), each => each.Said.Contains("two homes", StringComparison.Ordinal));
    }

    [Fact]
    public void AUsProjectsTypesShowNoneOfEnglandsRowsAndItsGlazingByItsCountry()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var party = document.TypesOf<WallType>().First(type => type.Separating);
        Assert.DoesNotContain(party.AllTypeParameters(document), parameter => parameter.Name.Contains("Approved Document E", StringComparison.Ordinal) || parameter.Name == "Robust Detail");

        // A metric project switched to the IRC: the US's safety glazing, no manifestation.
        var window = document.TypesOf<WindowType>().First();
        var rows = window.AllTypeParameters(document).Select(parameter => parameter.Name).ToList();
        Assert.Contains(OpeningTypeParameters.SafetyGlazingUs.Name, rows);
        Assert.DoesNotContain(OpeningTypeParameters.Manifestation.Name, rows);

        // Cable trays by country.
        Assert.False(ProjectTemplates.Fits(document, document.TypesOf<CableTrayType>().First(type => !type.Inches)));
        Assert.True(ProjectTemplates.Fits(document, document.TypesOf<CableTrayType>().First(type => type.Inches)));
    }

    [Fact]
    public void WhatAPersonSeesIsTheSameAreaLookingOnlyAtTheEdgesEachRayCouldMeet()
    {
        // A room with furniture: each ray's reach found by looking at every edge, and found by the bucketed edges - the same outline.
        var document = Box(out _);
        var sofa = document.TypesOf<ComponentType>().First(type => type.Kind == BuiltInCategory.Furniture);
        foreach (var at in new[] { new Point2D(1200, 1000), new Point2D(3800, 3000), new Point2D(2500, 600) })
            document.Add(new Component { TypeId = sofa.Id, TypeKind = sofa.Kind, LevelId = document.Levels[0].Id, Location = at });
        var slice = Sight.SliceAt(ModelMeshBuilder.Build(document), 1600);
        var eye = new Point2D(2500, 2000);

        var fast = Sight.VisibleArea(slice, eye);
        var slow = Enumerable.Range(0, 720).Select(i => i * 0.5 * Math.PI / 180).Select(angle => new Vector2D(Math.Cos(angle), Math.Sin(angle)))
            .Select(direction => eye + direction * Sight.Reach(slice, eye, direction, 30000)).ToList();
        Assert.Equal(slow.Count, fast.Count);
        for (var i = 0; i < slow.Count; i++) Assert.True(slow[i].DistanceTo(fast[i]) < 1e-6, $"ray {i}: {slow[i]} against {fast[i]}");
        Assert.Equal(Sight.Area(slow), Sight.Area(fast), 9);
    }
}
