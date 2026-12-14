using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// A family's voids cutting the wall, floor or ceiling a component of it is fixed to: a cabinet's
/// recess into the wall behind it, a downlight's hole through the ceiling. Every volume and area
/// below is worked by hand from the family's numbers.
/// </summary>
[Collection("Wpf")]
public class HostCutTests
{
    /// <summary>
    /// A cabinet 600 wide, 150 deep and 800 high, fixed to a wall 1000 up: behind it a recess 500
    /// wide, 100 into the wall, from 100 to 700 up the cabinet - 500 x 100 x 600 = 30 000 000 mm³ -
    /// cutting only the wall, and a box of shelves 400 by 80 by 500 sitting in it, whole.
    /// </summary>
    private static FamilyDefinition Cabinet() => new()
    {
        Name = "Recessed Cabinet", Width = 600, Depth = 150, Height = 800,
        Placement = ComponentPlacement.FaceBased, DefaultElevation = 1000,
        Solids =
        {
            new ComponentSolid { Name = "Body", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
            new ComponentSolid
            {
                Name = "Recess", IsVoid = true, From = -250.0 / 600, To = 250.0 / 600, Back = -0.5 - 100.0 / 150, Front = -0.5,
                Bottom = 100.0 / 800, Top = 700.0 / 800, Cuts = VoidCuts.FixedTo
            },
            new ComponentSolid
            {
                Name = "Shelves", From = -200.0 / 600, To = 200.0 / 600, Back = -0.5 - 90.0 / 150, Front = -0.5 - 10.0 / 150,
                Bottom = 150.0 / 800, Top = 650.0 / 800
            }
        }
    };

    private const double Shelves = 400.0 * 80 * 500;

    private const double Recess = 500.0 * 100 * 600;

    private static (BimDocument Document, Wall Wall, WallType Type) Room()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(t => t.Name.StartsWith("Exterior"));
        var wall = new Wall
        {
            Start = new Point2D(0, 0), End = new Point2D(6000, 0),
            TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000
        };
        document.Add(wall);
        return (document, wall, type);
    }

    private static Component Fix(BimDocument document, ComponentType type, Wall wall, Point2D at)
    {
        var component = new Component { TypeId = type.Id, TypeKind = type.Kind, Elevation = type.DefaultElevation };
        document.Add(component);
        Assert.True(component.HostOn(document, wall, at));
        return component;
    }

    private static double VolumeOf(IEnumerable<Mesh3D> meshes) => meshes.Sum(mesh => new TriangleSolid(mesh.Positions, mesh.Indices).Volume);

    private static double WallVolume(BimDocument document, Wall wall) =>
        VolumeOf(ModelMeshBuilder.BuildWall(document, wall).Where(mesh => mesh.ElementId == wall.Id && mesh.Kind == MeshKind.Wall));

    private static double Quantity(QuantitySet set, string name) => set.Quantities.Single(quantity => quantity.Name == name).Value;

    [Fact]
    public void ACabinetsVoidRecessesTheWallBehindIt()
    {
        var (document, wall, wallType) = Room();
        var whole = WallVolume(document, wall);
        var netWhole = Quantity(BaseQuantities.Wall(document, wall), "NetVolume");

        var type = Cabinet().NewType(document);
        document.AddType(type);
        var cabinet = Fix(document, type, wall, new Point2D(2000, 400));

        // Cut out of the wall, the recess's size and no more - and every layer still a closed solid.
        var cuts = HostCuts.Of(document, wall.Id);
        Assert.Single(cuts);
        Assert.Equal(whole - Recess, WallVolume(document, wall), 0);
        Assert.Equal(Recess, HostCuts.Taken(document, wall), 0);
        Assert.All(ModelMeshBuilder.BuildWall(document, wall).Where(mesh => mesh.ElementId == wall.Id && mesh.Kind == MeshKind.Wall),
            mesh => Assert.True(mesh.IsClosed(), $"{mesh.Description} is not closed"));

        // Where it is: behind the cabinet, 100 into the face it is fixed to, 1100 to 1700 up.
        var bounds = cuts[0].Solid.Bounds!.Value;
        Assert.Equal(1750, bounds.Min.X, 6);
        Assert.Equal(2250, bounds.Max.X, 6);
        Assert.Equal(wallType.Width / 2 - 100, bounds.Min.Y, 6);
        Assert.Equal(wallType.Width / 2, bounds.Max.Y, 6);
        Assert.Equal(1100, bounds.Min.Z, 6);
        Assert.Equal(1700, bounds.Max.Z, 6);

        // The quantities: its net volume less the recess.
        Assert.Equal(netWhole - Recess, Quantity(BaseQuantities.Wall(document, wall), "NetVolume"), 0);

        // Mirrored, the same recess; moved along the wall, the recess with it; on the far face, into that face.
        cabinet.FlipHand = true;
        Assert.Equal(Recess, HostCuts.Taken(document, wall), 0);
        Assert.True(cabinet.HostOn(document, wall, new Point2D(4000, 400)));
        Assert.Equal(3750, HostCuts.Of(document, wall.Id)[0].Solid.Bounds!.Value.Min.X, 6);
        Assert.True(cabinet.HostOn(document, wall, new Point2D(4000, -400)));
        Assert.Equal(-wallType.Width / 2, HostCuts.Of(document, wall.Id)[0].Solid.Bounds!.Value.Min.Y, 6);
        Assert.Equal(whole - Recess, WallVolume(document, wall), 0);

        // Cutting only what it is fixed to, it leaves the shelves sitting in it whole.
        Assert.Contains(FamilyShapes.Of(type, cabinet).Parts, part =>
            Math.Abs((part.To - part.From) * (part.Front - part.Back) * (part.Top - part.Bottom) - Shelves) < 1 && Math.Abs(part.To - part.From - 400) < 1e-6);
        Assert.DoesNotContain(FamilyShapes.Of(type, cabinet).Pieces, piece => piece.Solid == 2);

        // Cutting everything it meets, the shelves in it go with the wall; cutting only its own solids, the wall is whole.
        var recess = type.Solids[1];
        recess.Cuts = VoidCuts.Everything;
        Assert.Equal(Recess, HostCuts.Taken(document, wall), 0);
        Assert.DoesNotContain(FamilyShapes.Of(type, cabinet).Parts, part => Math.Abs(part.To - part.From - 400) < 1e-6);
        recess.Cuts = VoidCuts.OwnSolids;
        Assert.Empty(HostCuts.Of(document, wall.Id));
        Assert.Equal(whole, WallVolume(document, wall), 0);

        // Gone, the wall is whole.
        recess.Cuts = VoidCuts.FixedTo;
        document.Remove(cabinet);
        Assert.Equal(whole, WallVolume(document, wall), 0);
    }

    [Fact]
    public void ADownlightsVoidCutsAHoleThroughTheCeiling()
    {
        var document = BimDocument.CreateDefault();
        var ceilingType = document.TypesOf<CeilingType>().First();
        var ceiling = new Ceiling { TypeId = ceilingType.Id, LevelId = document.Levels[0].Id, HeightOffset = 2400 };
        ceiling.SetBoundary(new[] { new Point2D(0, 0), new Point2D(3000, 0), new Point2D(3000, 2400), new Point2D(0, 2400) });
        document.Add(ceiling);
        var thickness = ceiling.GetTopElevation(document) - ceiling.GetBottomElevation(document);
        Assert.True(thickness > 0);
        var whole = VolumeOf(ModelMeshBuilder.BuildSlab(document, ceiling));

        // A light 200 across and 100 deep, hung from the ceiling; its void a cylinder 100 across, from its top up 300 - through the ceiling.
        var light = new FamilyDefinition
        {
            Name = "Downlight", Width = 200, Depth = 200, Height = 100, Placement = ComponentPlacement.FaceBased,
            Solids =
            {
                new ComponentSolid { Name = "Can", Shape = SolidShape.Cylinder, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
                new ComponentSolid { Name = "Hole", Shape = SolidShape.Cylinder, IsVoid = true, From = -0.25, To = 0.25, Back = -0.25, Front = 0.25, Bottom = 1, Top = 4 }
            }
        }.NewType(document);
        document.AddType(light);
        var placed = new Component { TypeId = light.Id, TypeKind = light.Kind };
        document.Add(placed);
        Assert.True(placed.HostOn(document, ceiling, new Point2D(1500, 1200), underneath: true));

        // A 32-sided hole of radius 50 through it: that much less area, and of volume that through its thickness.
        var hole = 32 * 50.0 * 50 / 2 * Math.Sin(2 * Math.PI / 32);
        Assert.Equal(hole, HostCuts.ThroughArea(document, ceiling), 3);
        Assert.Equal(hole * thickness, HostCuts.Taken(document, ceiling), 0);
        Assert.Equal(whole - hole * thickness, VolumeOf(ModelMeshBuilder.BuildSlab(document, ceiling)), 0);
        Assert.Equal(ceiling.Area - hole, Quantity(BaseQuantities.Covering(document, ceiling), "NetArea"), 3);
    }

    [Fact]
    public void AFloorBoxsVoidCutsAPocketIntoTheFloor()
    {
        var document = BimDocument.CreateDefault();
        var floorType = document.TypesOf<FloorType>().OrderByDescending(type => type.Thickness).First();
        var floor = new Floor { TypeId = floorType.Id, LevelId = document.Levels[0].Id };
        floor.SetBoundary(new[] { new Point2D(0, 0), new Point2D(4000, 0), new Point2D(4000, 3000), new Point2D(0, 3000) });
        document.Add(floor);
        Assert.True(floorType.Thickness > 60);
        var whole = VolumeOf(ModelMeshBuilder.BuildSlab(document, floor));
        var before = BaseQuantities.Slab(document, floor);

        // A floor box 200 square and 20 high on the floor; its void 150 square, from 60 down into the floor up into the lid - cutting only the floor.
        var box = new FamilyDefinition
        {
            Name = "Floor Box", Width = 200, Depth = 200, Height = 20, Placement = ComponentPlacement.FaceBased,
            Solids =
            {
                new ComponentSolid { Name = "Lid", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
                new ComponentSolid
                {
                    Name = "Pocket", IsVoid = true, Cuts = VoidCuts.FixedTo, From = -0.375, To = 0.375, Back = -0.375, Front = 0.375, Bottom = -3, Top = 0.5
                }
            }
        }.NewType(document);
        document.AddType(box);
        var placed = new Component { TypeId = box.Id, TypeKind = box.Kind };
        document.Add(placed);
        Assert.True(placed.HostOn(document, floor, new Point2D(2000, 1500), underneath: false));

        // 150 x 150 x 60 out of it, none of it right through: its volume less that, its area whole, and the lid whole.
        const double pocket = 150.0 * 150 * 60;
        Assert.Equal(pocket, HostCuts.Taken(document, floor), 0);
        Assert.Equal(0, HostCuts.ThroughArea(document, floor), 6);
        Assert.Equal(whole - pocket, VolumeOf(ModelMeshBuilder.BuildSlab(document, floor)), 0);
        var after = BaseQuantities.Slab(document, floor);
        Assert.Equal(Quantity(before, "NetVolume") - pocket, Quantity(after, "NetVolume"), 0);
        Assert.Equal(Quantity(before, "NetArea"), Quantity(after, "NetArea"), 6);
        if (before.Quantities.Any(quantity => quantity.Name == "NetWeight"))
            Assert.True(Quantity(after, "NetWeight") < Quantity(before, "NetWeight"));
        Assert.Contains(FamilyShapes.Of(box, placed).Parts, part => Math.Abs((part.To - part.From) * (part.Front - part.Back) * (part.Top - part.Bottom) - 200.0 * 200 * 20) < 1);
    }

    [Fact]
    public void WhereAPlaneCutsAVoidIsItsOutlineRoundWhatItCutsAway()
    {
        var (document, wall, wallType) = Room();
        var type = Cabinet().NewType(document);
        document.AddType(type);
        Fix(document, type, wall, new Point2D(2000, 400));
        var cut = HostCuts.Of(document, wall.Id).Single().Solid;

        // A plan cutting it 1400 up: the recess's 500 by 100, anticlockwise.
        var plan = Assert.Single(HostCuts.At(cut, 1400));
        Assert.Equal(500 * 100, Polygon2D.SignedArea(plan), 3);
        Assert.Equal(1750, plan.Min(p => p.X), 6);
        Assert.Equal(wallType.Width / 2 - 100, plan.Min(p => p.Y), 6);

        // Over it or under it, nothing.
        Assert.Empty(HostCuts.At(cut, 1800));
        Assert.Empty(HostCuts.At(cut, 1000));

        // A section across the wall at 2000, looking along it: 100 by 600, from 1100 to 1700 up - anticlockwise in the section's terms.
        var marker = new SectionMarker { Start = new Point2D(2000, -1000), End = new Point2D(2000, 1000) };
        var section = Assert.Single(HostCuts.Across(cut, marker));
        Assert.Equal(100 * 600, Polygon2D.SignedArea(section), 3);
        Assert.Equal(1100, section.Min(p => p.Y), 6);
        Assert.Equal(1700, section.Max(p => p.Y), 6);
        Assert.Equal(1000 + wallType.Width / 2 - 100, section.Min(p => p.X), 6);
    }

    [Fact]
    public void WhatEachVoidCutsIsKeptCopiedAndSaved()
    {
        var document = BimDocument.CreateDefault();
        var type = Cabinet().NewType(document);
        document.AddType(type);
        Assert.Equal(VoidCuts.FixedTo, type.Solids[1].Cuts);
        Assert.Equal(VoidCuts.FixedTo, FamilyDefinition.Of(type).Solids[1].Cuts);
        Assert.Equal(VoidCuts.FixedTo, FamilyDefinition.Of(type).Copy().Solids[1].Cuts);
        Assert.Equal(VoidCuts.FixedTo, type.Duplicate("Copy").Solids[1].Cuts);

        var other = Cabinet().NewType(document);
        other.Solids[1].Cuts = VoidCuts.OwnSolids;
        document.AddType(other);
        var third = Cabinet().NewType(document);
        third.Solids[1].Cuts = VoidCuts.Everything;
        document.AddType(third);

        var path = Path.Combine(Path.GetTempPath(), $"host-cuts-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var back = ProjectFile.Load(path);
            Assert.Equal(VoidCuts.FixedTo, back.TypesOf<ComponentType>().Single(t => t.Id == type.Id).Solids[1].Cuts);
            Assert.Equal(VoidCuts.OwnSolids, back.TypesOf<ComponentType>().Single(t => t.Id == other.Id).Solids[1].Cuts);
            Assert.Equal(VoidCuts.Everything, back.TypesOf<ComponentType>().Single(t => t.Id == third.Id).Solids[1].Cuts);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ASectionThroughTheRecessLeavesItOpenInTheWallsCutLayers()
    {
        var (document, wall, wallType) = Room();
        var type = Cabinet().NewType(document);
        document.AddType(type);
        Fix(document, type, wall, new Point2D(2000, 400));

        // Across the wall at 2000: the layers the recess reaches carry its 100 by 600, those it does not nothing.
        var marker = new SectionMarker { Start = new Point2D(2000, -1000), End = new Point2D(2000, 1000) };
        var cut = SectionProjection.Build(document, marker).Pieces.Where(piece => piece.ElementId == wall.Id && piece.Depth == SectionDepth.Cut).ToList();
        var reached = cut.Where(piece => piece.Cuts is not null).ToList();
        Assert.NotEmpty(reached);
        Assert.All(reached, piece => Assert.Equal(100 * 600, Polygon2D.SignedArea(piece.Cuts!.Single().Select(p => new Point2D(p.X, p.Y)).ToList()), 3));
        Assert.All(reached, piece => Assert.True(piece.Bounds.Right > 1000 + wallType.Width / 2 - 100));
        Assert.Contains(cut, piece => piece.Cuts is null);

        // Along the wall, clear of the cabinet: nothing.
        var clear = new SectionMarker { Start = new Point2D(500, -1000), End = new Point2D(500, 1000) };
        Assert.All(SectionProjection.Build(document, clear).Pieces, piece => Assert.Null(piece.Cuts));
    }

    [Fact]
    public void TheIfcFileHasEachVoidAsARecessOrAnOpeningInItsHost()
    {
        var (document, wall, _) = Room();
        var type = Cabinet().NewType(document);
        document.AddType(type);
        Fix(document, type, wall, new Point2D(2000, 400));

        using var model = IfcExport.Build(document);
        var recess = Assert.Single(model.Instances.OfType<IIfcOpeningElement>(), opening => opening.Name == "Recessed Cabinet void");
        Assert.Equal(IfcOpeningElementTypeEnum.RECESS, recess.PredefinedType);
        var voids = Assert.Single(model.Instances.OfType<IIfcRelVoidsElement>(), relation => relation.RelatedOpeningElement == recess);
        Assert.Equal(wall.Id, Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertFromBase64(voids.RelatingBuildingElement.GlobalId.ToString()));

        // Its shape the recess's own: 500 by 100 by 600, in the wall's frame.
        var faces = Assert.Single(recess.Representation.Representations.SelectMany(r => r.Items).OfType<IIfcTriangulatedFaceSet>());
        var points = faces.Coordinates.CoordList.Select(c => (X: (double)c[0].Value, Y: (double)c[1].Value, Z: (double)c[2].Value)).ToList();
        Assert.Equal(500, points.Max(p => p.X) - points.Min(p => p.X), 3);
        Assert.Equal(100, points.Max(p => p.Y) - points.Min(p => p.Y), 3);
        Assert.Equal(600, points.Max(p => p.Z) - points.Min(p => p.Z), 3);

        // In IFC2x3 the wall goes as it is drawn, cut.
        using var older = Ifc2x3Export.Build(document);
        Assert.DoesNotContain(older.Instances.OfType<Xbim.Ifc2x3.SharedBldgElements.IfcWallStandardCase>(), each => each.Name.ToString()!.StartsWith(document.GetWallType(wall)!.Name));
    }

    [Fact]
    public void ThePlanCutThroughTheRecessDrawsNoWallInIt()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                (byte[] Pixels, Point Recess, Point Solid) Draw(bool cuts)
                {
                    var (document, wall, wallType) = Room();
                    var type = Cabinet().NewType(document);
                    type.Solids[1].Cuts = cuts ? VoidCuts.FixedTo : VoidCuts.OwnSolids;
                    document.AddType(type);
                    Fix(document, type, wall, new Point2D(2000, 400));

                    var plan = new PlanView { Document = document, ActiveLevelId = document.Levels[0].Id, Width = 400, Height = 300, ShowUnderlay = false };
                    plan.Measure(new Size(400, 300));
                    plan.Arrange(new Rect(0, 0, 400, 300));
                    plan.ZoomTo(new Point2D(1500, -200), new Point2D(2500, 600));
                    typeof(PlanView).GetProperty("PixelsPerMm")!.SetValue(plan, 0.3);
                    plan.InvalidateVisual();
                    plan.UpdateLayout();
                    var bitmap = new RenderTargetBitmap(400, 300, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(plan);
                    var pixels = new byte[400 * 300 * 4];
                    bitmap.CopyPixels(pixels, 400 * 4, 0);
                    return (pixels, plan.ScreenFor(new Point2D(2000, wallType.Width / 2 - 50)), plan.ScreenFor(new Point2D(1400, wallType.Width / 2 - 50)));
                }

                static uint At(byte[] pixels, Point at) => BitConverter.ToUInt32(pixels, ((int)at.Y * 400 + (int)at.X) * 4);

                var (whole, recess, solid) = Draw(cuts: false);
                var (cut, _, _) = Draw(cuts: true);

                // Uncut, the recess's place is wall like the wall beside it; cut, it is not - and the wall beside it is as it was.
                Assert.Equal(At(whole, solid), At(whole, recess));
                Assert.NotEqual(At(cut, solid), At(cut, recess));
                Assert.Equal(At(whole, solid), At(cut, solid));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}
