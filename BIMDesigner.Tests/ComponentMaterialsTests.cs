using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>What fittings, furniture and equipment are made of (round 184): said on their types, kept, and written to the IFC as their material.</summary>
public class ComponentMaterialsTests
{
    [Fact]
    public void EveryProductInTheLibrarySaysWhatItIsMadeOf()
    {
        var document = BimDocument.CreateDefault();
        var types = document.TypesOf<ComponentType>().ToList();
        Assert.True(types.Count > 200);

        // Every product but a generic box says something; what is not a product - a parking bay, a person, a tree - nothing.
        Assert.All(types.Where(type => ComponentMaterials.IsProduct(type.Form) && type.Form is not (ComponentForm.Box or ComponentForm.Custom)),
            type => Assert.False(string.IsNullOrWhiteSpace(type.MadeOf), type.Name));
        Assert.All(types.Where(type => !ComponentMaterials.IsProduct(type.Form)), type => Assert.Equal(string.Empty, type.MadeOf));

        string Of(string name) => types.Single(type => type.Name == name).MadeOf;
        Assert.Equal("Vitreous china", Of("WC - Close Coupled"));
        Assert.Equal("Vitreous china", Of("Basin - Pedestal"));
        Assert.Equal("Timber", Of("Chair - Dining"));
        Assert.Equal("Steel", Of("Consumer Unit - 12 Way"));
        Assert.Equal("Polypropylene", Of("Inspection Chamber - 450 Plastic"));
        Assert.Equal("Precast concrete", Of("Manhole - 1200 x 675 Precast"));
        Assert.Equal("Stainless steel", Of("Sink - Stainless Double Bowl 1500 x 700"));
        Assert.Equal(string.Empty, Of("Parking Bay - 2400 x 4800"));
    }

    [Fact]
    public void AMaterialsCategoryIsReadFromItsName()
    {
        Assert.Equal("steel", ComponentMaterials.CategoryOf("Stainless steel"));
        Assert.Equal("wood", ComponentMaterials.CategoryOf("Oak veneer on MDF"));
        Assert.Equal("ceramic", ComponentMaterials.CategoryOf("Vitreous china"));
        Assert.Equal("copper", ComponentMaterials.CategoryOf("Brass"));
        Assert.Equal("plastic", ComponentMaterials.CategoryOf("PVC-U"));
        Assert.Equal("aluminium", ComponentMaterials.CategoryOf("Anodised aluminium"));
        Assert.Null(ComponentMaterials.CategoryOf("Unobtainium"));
    }

    [Fact]
    public void WhatATypeIsMadeOfIsTypedKeptCopiedAndWrittenToTheIfc()
    {
        var document = BimDocument.CreateDefault();
        var basin = document.TypesOf<ComponentType>().Single(type => type.Name == "Basin - Pedestal");
        var chair = document.TypesOf<ComponentType>().Single(type => type.Name == "Chair - Dining");
        var bay = document.TypesOf<ComponentType>().Single(type => type.Name == "Parking Bay - 2400 x 4800");

        // Typed in Edit Type, as the specification says; a copy keeps it.
        Assert.True(chair.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Made Of").TrySetFromText(" Oak "));
        Assert.Equal("Oak", chair.MadeOf);
        Assert.Equal("Oak", chair.Duplicate("Chair - Copy").MadeOf);

        var path = Path.Combine(Path.GetTempPath(), $"madeof-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            Assert.Equal("Oak", ProjectFile.Load(path).FindType<ComponentType>(chair.Id)!.MadeOf);
        }
        finally
        {
            File.Delete(path);
        }

        // In the IFC: the basin and the chair each associated with a material of their own name and category; the parking bay with none.
        var level = document.Levels[0].Id;
        foreach (var (type, x) in new[] { (basin, 1000.0), (chair, 3000.0), (bay, 6000.0) })
            document.Add(new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = level, Location = new Point2D(x, 1000) });
        var ifc = Path.Combine(Path.GetTempPath(), $"madeof-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, ifc);
            var text = File.ReadAllText(ifc);
            Assert.Contains("IFCMATERIAL('Vitreous china',$,'ceramic')", text);
            Assert.Contains("IFCMATERIAL('Oak',$,'wood')", text);

            // Its type's Material, where one is set, is what it is made of instead.
            var brick = document.Materials.First(material => material.Name.StartsWith("Brick", StringComparison.Ordinal));
            chair.MaterialId = brick.Id;
            IfcExport.Save(document, ifc);
            var again = File.ReadAllText(ifc);
            Assert.DoesNotContain("IFCMATERIAL('Oak'", again);
            var lines = File.ReadAllLines(ifc);
            var chairLine = lines.Single(line => line.Contains("=IFCFURNITURE(", StringComparison.Ordinal) && line.Contains("'Chair - Dining'", StringComparison.Ordinal));
            var chairId = chairLine[..chairLine.IndexOf('=')];
            var brickLine = lines.First(line => line.Contains($"=IFCMATERIAL('{brick.Name}'", StringComparison.Ordinal));
            var brickId = brickLine[..brickLine.IndexOf('=')];
            bool Lists(string line, string id) => line.Contains($"({id},", StringComparison.Ordinal) || line.Contains($",{id},", StringComparison.Ordinal) || line.Contains($",{id})", StringComparison.Ordinal) || line.Contains($"({id})", StringComparison.Ordinal);
            Assert.Contains(lines, line => line.Contains("=IFCRELASSOCIATESMATERIAL(", StringComparison.Ordinal) && Lists(line, chairId) && line.EndsWith($",{brickId});", StringComparison.Ordinal));

            // IFC2x3 names it too.
            Ifc2x3Export.Save(document, ifc);
            Assert.Contains("IFCMATERIAL('Vitreous china')", File.ReadAllText(ifc));
        }
        finally
        {
            File.Delete(ifc);
        }
    }
}
