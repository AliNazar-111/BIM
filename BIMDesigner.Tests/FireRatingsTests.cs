using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Handover;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>Fire ratings said on every type of the enclosure (round 183): a period, or "Not rated" in so many words - never nothing.</summary>
public class FireRatingsTests
{
    private static string RatingOf(ElementType type) => type switch
    {
        WallType wall => wall.FireRating,
        OpeningType opening => opening.FireRating,
        SlabType slab => slab.FireRating,
        CurtainWallType curtain => curtain.FireRating,
        StairType stair => stair.FireRating,
        RampType ramp => ramp.FireRating,
        _ => throw new ArgumentException(type.Name)
    };

    [Fact]
    public void EveryTypeOfTheEnclosureInTheLibrarySaysItsFireRating()
    {
        var document = BimDocument.CreateDefault();
        var types = document.ElementTypes.Where(type => type is WallType or OpeningType or SlabType or CurtainWallType or StairType or RampType).ToList();
        Assert.True(types.Count > 100);
        Assert.All(types, type => Assert.True(FireRatings.Said(RatingOf(type)), type.Name));

        // A fire door says its period and its smoke seals; an ordinary door, a window, curtain walling, a stair's flight and a roof's covering on rafters say they are not rated.
        Assert.All(document.TypesOf<DoorType>().Where(type => type.Name.StartsWith("Fire Door", StringComparison.Ordinal)),
            type => Assert.True(Doors.FireMinutes(type.FireRating) >= 30 && FireSeparation.Smoke(type.FireRating), type.Name));
        foreach (var name in new[] { "Interior Door - 30 x 80 in", "Front Door - 1000 x 2100", "Casement - 1200 x 1200", "Double Hung - 36 x 60 in, Louvred Shutters" })
            Assert.Equal(FireRatings.NotRated, document.TypesOf<OpeningType>().Single(type => type.Name == name).FireRating);
        Assert.All(document.TypesOf<CurtainWallType>(), type => Assert.Equal(FireRatings.NotRated, type.FireRating));
        Assert.All(document.TypesOf<StairType>(), type => Assert.Equal(FireRatings.NotRated, type.FireRating));
        Assert.Equal(FireRatings.NotRated, document.TypesOf<RoofType>().Single(type => type.Name == "Roof - Asphalt Shingles on Plywood, 2x8 Rafters").FireRating);
        Assert.Equal(FireRatings.NotRated, document.TypesOf<WallType>().Single(type => type.Name == "Log Wall - Square 180").FireRating);

        // Not rated is no period: nothing to the checks that count minutes, no fire door to the asset register, no smoke seals - as a blank was, but said.
        Assert.Equal(0, Doors.FireMinutes(FireRatings.NotRated));
        Assert.True(FireRatings.IsNotRated(FireRatings.NotRated));
        Assert.False(FireRatings.IsNotRated("30 min (FD30S)"));
        Assert.False(FireRatings.IsNotRated(string.Empty));
        Assert.False(Assets.IsFireRated(FireRatings.NotRated));
        Assert.False(FireSeparation.Smoke(FireRatings.NotRated));
    }

    [Fact]
    public void AConcreteWallIsRatedByTable54OfBsEn1992_1_2()
    {
        // Loaded to 0.7 and exposed on one side: 160 thick with its bars 35 in reaches 120 minutes, 210 and 50 would reach 180; so 250 at 35 is 120.
        Assert.Equal(120, FireRatings.ConcreteWall(250, 35, heavilyLoaded: true, bothSides: false));
        Assert.Equal(120, FireRatings.ConcreteWall(160, 35, heavilyLoaded: true, bothSides: false));
        Assert.Equal(90, FireRatings.ConcreteWall(150, 25, heavilyLoaded: true, bothSides: false));
        Assert.Equal(180, FireRatings.ConcreteWall(270, 55, heavilyLoaded: true, bothSides: true));
        Assert.Equal(30, FireRatings.ConcreteWall(100, 10, heavilyLoaded: false, bothSides: false));
        Assert.Equal(0, FireRatings.ConcreteWall(90, 10, heavilyLoaded: false, bothSides: false));

        var retaining = BimDocument.CreateDefault().TypesOf<WallType>().Single(type => type.Name == "Retaining - Concrete 250mm");
        Assert.Equal("120 min", retaining.FireRating);
    }

    [Fact]
    public void AStairsRampsAndCurtainWallsRatingIsTypedKeptCopiedAndWrittenToTheIfc()
    {
        var document = BimDocument.CreateDefault();
        var stairType = document.TypesOf<StairType>().Single(type => type.Name == "Stair - Concrete");
        var rampType = document.TypesOf<RampType>().Single(type => type.Name == "Ramp - Concrete Slab");
        var curtainType = document.TypesOf<CurtainWallType>().First();

        // Typed in the type's Properties, as on a drawing.
        var row = stairType.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Fire Rating");
        Assert.True(row.TrySetFromText(" 60 min "));
        Assert.Equal("60 min", stairType.FireRating);
        rampType.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Fire Rating").TrySetFromText("90 min");
        Assert.Equal("90 min", rampType.Duplicate("Ramp - Copy").FireRating);
        Assert.Equal("60 min", stairType.Duplicate("Stair - Copy").FireRating);
        Assert.Equal(FireRatings.NotRated, curtainType.Duplicate("Curtain - Copy").FireRating);

        // Saved and opened.
        var path = Path.Combine(Path.GetTempPath(), $"ratings-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path);
            Assert.Equal("60 min", opened.FindType<StairType>(stairType.Id)!.FireRating);
            Assert.Equal("90 min", opened.FindType<RampType>(rampType.Id)!.FireRating);
            Assert.Equal(FireRatings.NotRated, opened.FindType<CurtainWallType>(curtainType.Id)!.FireRating);
        }
        finally
        {
            File.Delete(path);
        }

        // In the IFC's common sets: a concrete stair rated 60, a curtain wall not rated.
        var stair = StairTests.Put(document, 3000, 600);
        stair.TypeId = stairType.Id;
        document.Add(new Wall { Start = new Point2D(0, 8000), End = new Point2D(6000, 8000), TypeId = curtainType.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        var ifc = Path.Combine(Path.GetTempPath(), $"ratings-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, ifc);
            var text = File.ReadAllText(ifc);
            Assert.Contains("IFCPROPERTYSINGLEVALUE('FireRating',$,IFCLABEL('60 min'),$)", text);
            Assert.Contains("IFCPROPERTYSINGLEVALUE('FireRating',$,IFCLABEL('Not rated'),$)", text);
            Assert.Contains("'Pset_StairCommon'", text);
            Assert.Contains("'Pset_CurtainWallCommon'", text);
        }
        finally
        {
            File.Delete(ifc);
        }
    }
}
