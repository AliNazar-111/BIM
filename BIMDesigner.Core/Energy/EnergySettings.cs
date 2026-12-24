namespace BIMDesigner.Core.Energy;

/// <summary>
/// How the junctions' ψ-values are taken: SAP's defaults (Table K1); the notional home's (Table R2) -
/// what junctions detailed and calculated to BR 497 commonly come to, to be shown when they are; or a
/// y-value over the area facing outside, with no junctions measured.
/// </summary>
public enum ThermalBridging
{
    ReferenceDetails,
    Defaults,
    YValue
}

/// <summary>
/// Where a block of flats' solar arrays go, as SAP's Appendix M1 shares them: to the landlord's supply - each flat credited with its share of the
/// building's floor, towards its emissions and primary energy and not its costs (case c); to each flat's own supply (case a); or straight to every
/// flat with no grid or landlord's connection of their own, so none is sold (case b).
/// </summary>
public enum SolarSupply
{
    Landlord,
    EachHome,
    SharedDirectly
}

/// <summary>
/// What a heat network the homes are on is (Approved Document L 2026, 1.6 to 1.9): the building's own - a communal network, the notional home on a heat pump
/// network as Appendix R has it; a district network, the notional home as though it were on none; or a district one declared sleeved, the notional home on it too.
/// </summary>
public enum HeatNetworkKind
{
    Communal,
    District,
    DistrictSleeved
}

/// <summary>
/// How a heat network's distribution losses are taken where it is not in the PCDB (SAP 10.3 C3.1, Table 12c): not designed and commissioned to CIBSE and
/// the ADE's Heat Networks Code of Practice, 2.0; designed and commissioned to it, 1.5; one system shared by two homes, its pipes not outside the heated
/// space, 1.0; or the design's own figure, its developer's notice of it to be given to the assessor.
/// </summary>
public enum NetworkLosses
{
    NotToCodeOfPractice,
    CodeOfPractice,
    TwoHomes,
    Design
}

/// <summary>
/// What the energy rating asks of a project that its model does not say: how sheltered it is and how
/// shaded its windows are, how its thermal bridges are taken, any waste water heat recovery on its
/// showers, a battery for its solar electricity, and whether it is a flat.
/// </summary>
public sealed class EnergySettings
{
    public SapOvershading Overshading { get; set; } = SapOvershading.AverageOrUnknown;

    /// <summary>Its sides sheltered by buildings or trees as tall as it within ten times its height, 0 to 4 (box 19).</summary>
    public int ShelteredSides { get; set; } = 2;

    public ThermalBridging Bridging { get; set; } = ThermalBridging.ReferenceDetails;

    /// <summary>The y-value taken where the bridging is a y-value, W/m²K.</summary>
    public double YValue { get; set; } = 0.15;

    /// <summary>Each junction's own ψ, W/m·K, by its reference in Table K1 - from calculated details; what is not here is taken by <see cref="Bridging"/>.</summary>
    public Dictionary<string, double> Psi { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Instantaneous waste water heat recovery on the showers: its efficiency, 0 to 1, and utilisation; none at 0.</summary>
    public double WasteWaterRecovery { get; set; }
    public double WasteWaterUtilisation { get; set; } = 0.98;

    /// <summary>A battery's usable capacity for the solar electricity, kWh; none at 0 - a building's of several homes, shared as its arrays are.</summary>
    public double Battery { get; set; }

    /// <summary>Where a block of flats' solar arrays go.</summary>
    public SolarSupply SolarSupply { get; set; }

    /// <summary>Whether the home is a flat - its solar array sized to its share of the block's ground floor. Homes named in their rooms are found to be flats by what is over and under them.</summary>
    public bool Flat { get; set; }

    /// <summary>What a heat network the homes are on is; how its distribution losses are taken, and the design's own factor; and whether each home is charged for the heat it uses, by its own meter.</summary>
    public HeatNetworkKind NetworkKind { get; set; }
    public NetworkLosses NetworkLosses { get; set; }
    public double NetworkLossFactor { get; set; } = 1.5;
    public bool NetworkChargedByUse { get; set; } = true;

    /// <summary>Where the home is for Approved Document O - by its postcode, here or in the project's address, or as set.</summary>
    public OverheatingLocation OverheatingLocation { get; set; }

    public string Postcode { get; set; } = string.Empty;

    /// <summary>Whether its glazing has external shutters with means of ventilation, lockable - shading it and keeping it secure open at night (Approved Document O 1.9, 3.7).</summary>
    public bool Shutters { get; set; }

    /// <summary>Whether noise at night will keep its windows shut - as the planning authority found - so only dynamic thermal modelling can show it does not overheat (3.1 to 3.3).</summary>
    public bool NoisyAtNight { get; set; }

    /// <summary>The weather file Part O's dynamic method is run with - CIBSE's design summer year for the nearest place - where it is, and from the project's folder; not kept in the project itself.</summary>
    public string WeatherFile { get; set; } = string.Empty;

    public string WeatherFileRelative { get; set; } = string.Empty;

    /// <summary>Which of TM59's criteria the homes are judged by: as naturally ventilated, or - their windows not to be relied on - as mechanically.</summary>
    public OverheatingRoute OverheatingRoute { get; set; }

    /// <summary>Whether its occupants are vulnerable - old, ill or very young - and so judged by a limit a degree lower (TM52's Category I).</summary>
    public bool VulnerableOccupants { get; set; }

    /// <summary>A copy, to change and put back as one step.</summary>
    public EnergySettings Copy()
    {
        var copy = new EnergySettings
        {
            Overshading = Overshading, ShelteredSides = ShelteredSides, Bridging = Bridging, YValue = YValue,
            WasteWaterRecovery = WasteWaterRecovery, WasteWaterUtilisation = WasteWaterUtilisation, Battery = Battery, SolarSupply = SolarSupply, Flat = Flat,
            NetworkKind = NetworkKind, NetworkLosses = NetworkLosses, NetworkLossFactor = NetworkLossFactor, NetworkChargedByUse = NetworkChargedByUse,
            OverheatingLocation = OverheatingLocation, Postcode = Postcode, Shutters = Shutters, NoisyAtNight = NoisyAtNight,
            WeatherFile = WeatherFile, WeatherFileRelative = WeatherFileRelative, OverheatingRoute = OverheatingRoute, VulnerableOccupants = VulnerableOccupants
        };
        foreach (var (code, psi) in Psi) copy.Psi[code] = psi;
        return copy;
    }

    /// <summary>Whether another's settings are the same as these.</summary>
    public bool SameAs(EnergySettings other) =>
        Overshading == other.Overshading && ShelteredSides == other.ShelteredSides && Bridging == other.Bridging && YValue.Equals(other.YValue)
        && WasteWaterRecovery.Equals(other.WasteWaterRecovery) && WasteWaterUtilisation.Equals(other.WasteWaterUtilisation) && Battery.Equals(other.Battery)
        && SolarSupply == other.SolarSupply && Flat == other.Flat
        && NetworkKind == other.NetworkKind && NetworkLosses == other.NetworkLosses && NetworkLossFactor.Equals(other.NetworkLossFactor) && NetworkChargedByUse == other.NetworkChargedByUse
        && Psi.Count == other.Psi.Count && Psi.All(entry => other.Psi.TryGetValue(entry.Key, out var psi) && psi.Equals(entry.Value))
        && OverheatingLocation == other.OverheatingLocation && Postcode == other.Postcode && Shutters == other.Shutters && NoisyAtNight == other.NoisyAtNight
        && WeatherFile == other.WeatherFile && OverheatingRoute == other.OverheatingRoute && VulnerableOccupants == other.VulnerableOccupants;

    /// <summary>Takes on another's settings.</summary>
    public void CopyFrom(EnergySettings other)
    {
        Overshading = other.Overshading;
        ShelteredSides = other.ShelteredSides;
        Bridging = other.Bridging;
        YValue = other.YValue;
        WasteWaterRecovery = other.WasteWaterRecovery;
        WasteWaterUtilisation = other.WasteWaterUtilisation;
        Battery = other.Battery;
        SolarSupply = other.SolarSupply;
        Flat = other.Flat;
        (NetworkKind, NetworkLosses, NetworkLossFactor, NetworkChargedByUse) = (other.NetworkKind, other.NetworkLosses, other.NetworkLossFactor, other.NetworkChargedByUse);
        OverheatingLocation = other.OverheatingLocation;
        Postcode = other.Postcode;
        Shutters = other.Shutters;
        NoisyAtNight = other.NoisyAtNight;
        (WeatherFile, WeatherFileRelative) = (other.WeatherFile, other.WeatherFileRelative);
        (OverheatingRoute, VulnerableOccupants) = (other.OverheatingRoute, other.VulnerableOccupants);
        Psi.Clear();
        foreach (var (code, psi) in other.Psi) Psi[code] = psi;
    }
}

/// <summary>A project's energy settings changed, as one step to undo.</summary>
public sealed class SetEnergySettingsCommand : Documents.Commands.IUndoableCommand
{
    private readonly EnergySettings _settings;
    private readonly EnergySettings _before;
    private readonly EnergySettings _after;

    public SetEnergySettingsCommand(EnergySettings settings, EnergySettings after)
    {
        _settings = settings;
        _before = settings.Copy();
        _after = after.Copy();
    }

    public string Name => "Energy Settings";

    public void Redo() => _settings.CopyFrom(_after);

    public void Undo() => _settings.CopyFrom(_before);
}
