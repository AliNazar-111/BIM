using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Tests;

/// <summary>
/// How the healthcare checks read a room's name, now that they read it one way: a word where a word of the name begins, not inside another
/// (Transplant is no plant room, Network no works department), nor the start of a word that is something else (Stafford Ward is no staff
/// room, a Consultant's Office no consulting room); A&E a word; a bay a ward's only when it is a bed bay; a theatre an operating theatre only
/// when it is not a lecture theatre or the theatres' store; recovery a recovery room whatever it recovers from; delivery a birthing room
/// only when it is not goods delivery; a veterinary surgery no health centre.
/// </summary>
public class HealthNamesTests
{
    private static Room Room(string name) => new() { Name = name };

    [Theory]
    [InlineData("Plant Room", "plant", true)]
    [InlineData("Transplant Unit", "plant", false)]
    [InlineData("Works Department", "works", true)]
    [InlineData("Network Room", "works", false)]
    [InlineData("Staff Room", "staff", true)]
    [InlineData("Staffroom", "staff", true)]
    [InlineData("Stafford Ward", "staff", false)]
    [InlineData("Wardrobe Store", "ward", false)]
    [InlineData("Wards 3 and 4", "ward", true)]
    [InlineData("Consultant's Office", "consult", false)]
    [InlineData("Consulting Room 2", "consult", true)]
    [InlineData("Second Storey Landing", "store", false)]
    [InlineData("Theatre Store", "store", true)]
    [InlineData("Forest Ward", "rest", false)]
    public void AWordMatchesWhereAWordBeginsAndIsNotAnotherWord(string name, string term, bool found) =>
        Assert.Equal(found, HealthNames.Has(name, term));

    [Fact]
    public void AAndEIsAWord()
    {
        Assert.True(HealthNames.Word("A&E Majors", "a&e"));
        Assert.True(HealthNames.Word("A & E Waiting", "a&e"));
        Assert.False(HealthNames.Word("Bed & Breakfast", "a&e"));
        Assert.True(HealthNames.Emergency(Room("A&E Resus")));
    }

    [Theory]
    [InlineData("4-Bed Bay", true)]
    [InlineData("Bay A", true)]
    [InlineData("Stafford Ward", true)]
    [InlineData("Single Room 3", true)]
    [InlineData("Recovery Bay", false)]
    [InlineData("Resus Bay", false)]
    [InlineData("Equipment Bay", false)]
    [InlineData("ICU Equipment Bay", false)]
    [InlineData("Loading Bay", false)]
    [InlineData("Ward Dining Room", false)]
    [InlineData("Ward Entrance", false)]
    [InlineData("Ward Manager", false)]
    [InlineData("Wardrobe", false)]
    public void InPatientAccommodationIsABedsPlaceNotARoomNamedForTheWard(string name, bool inPatient) =>
        Assert.Equal(inPatient, Hospitals.InPatient(Room(name)));

    [Theory]
    [InlineData("Theatre 1", true)]
    [InlineData("Operating Theatre", true)]
    [InlineData("Lecture Theatre", false)]
    [InlineData("Theatre Store", false)]
    public void AnOperatingTheatreIsVeryHighDependencyALectureTheatreIsNot(string name, bool high) =>
        Assert.Equal(high, Hospitals.VeryHighDependency(Room(name)));

    [Theory]
    [InlineData("Consulting Room", true)]
    [InlineData("Treatment Room", true)]
    [InlineData("A&E Waiting", true)]
    [InlineData("Delivery Room", true)]
    [InlineData("Consultant's Office", false)]
    [InlineData("Water Treatment Room", false)]
    [InlineData("Goods Delivery", false)]
    public void PatientAccessIsWherePatientsAreCaredFor(string name, bool access) =>
        Assert.Equal(access, Hospitals.PatientAccess(Room(name)));

    [Theory]
    [InlineData("Transplant Unit", "neutropaenic patients' ward")]
    [InlineData("Theatre Recovery", "recovery room")]
    [InlineData("Endoscopy Recovery", "recovery room")]
    [InlineData("Recovery Bay", "recovery room")]
    [InlineData("Theatre 2", "operating theatre")]
    [InlineData("4-Bed Bay", "general ward")]
    [InlineData("Water Treatment Room", null)]
    [InlineData("Lecture Theatre", null)]
    [InlineData("Equipment Bay", null)]
    [InlineData("Goods Delivery", null)]
    public void TheVentilationAskedIsForWhatTheRoomIsFor(string name, string? kind) =>
        Assert.Equal(kind, HospitalVentilation.KindOf(Room(name))?.Name);

    [Fact]
    public void MinorsIsGradeBAndAnAdmissionLoungeIsNoEmergencyAdmissionsBay()
    {
        Assert.Equal('B', MedicalLocations.GradeOf(Room("Minors")));
        Assert.Equal('B', MedicalLocations.GradeOf(Room("A&E Minors Cubicle 1")));
        Assert.Null(BedheadServices.RowOf(Room("Admission Lounge")));
        Assert.Equal("emergency admissions", BedheadServices.RowOf(Room("Emergency Admissions Unit"))?.Name);
        Assert.Null(BedheadServices.RowOf(Room("Goods Delivery")));
        Assert.Equal("a birthing room", BedheadServices.RowOf(Room("Delivery Room 1"))?.Name);
    }

    [Fact]
    public void ATheatreStoreHasNoTheatreFinishesAndOnlyASpecialVentilatedIsolationRoomIsSealed()
    {
        Assert.True(HealthFinishes.Theatre(Room("Theatre 3")));
        Assert.True(HealthFinishes.Theatre(Room("Anaesthetic Room")));
        Assert.False(HealthFinishes.Theatre(Room("Theatre Store")));
        Assert.False(HealthFinishes.Theatre(Room("Lecture Theatre")));

        // Part D 3.15's Note: unopenable windows for operating theatres and special ventilated isolation rooms.
        Assert.False(HealthWindows.Isolation(Room("Isolation Room")));
        Assert.True(HealthWindows.Isolation(Room("Isolation Room (PPVL)")));
        Assert.True(HealthWindows.Isolation(Room("Negative Pressure Isolation Room")));
        Assert.False(HealthWindows.Isolation(Room("PPVL Isolation Lobby")));
    }

    [Theory]
    [InlineData("Health Centre", true)]
    [InlineData("GP Surgery", true)]
    [InlineData("Veterinary Surgery", false)]
    [InlineData("Clinical Research Centre", false)]
    public void AHealthCentreIsForPeople(string type, bool centre)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = type;
        Assert.Equal(centre, Hospitals.HealthCentre(document));
    }
}
