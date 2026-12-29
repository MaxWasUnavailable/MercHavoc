using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Contracts;

/// <summary>A stored <see cref="Conclusion" />.</summary>
public sealed class ConclusionDocument
{
    /// <summary>The contract's id.</summary>
    public string ContractId { get; set; } = "";

    /// <summary>How the mission ended.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public ContractEnding Ending { get; set; }

    /// <summary>The bonus objectives completed.</summary>
    public int BonusObjectives { get; set; }

    /// <summary>The pieces beyond the contract's share.</summary>
    public int RestPieces { get; set; }

    /// <summary>The unit the player fielded, or null if unknown.</summary>
    public int? MainUnit { get; set; }

    /// <summary>True if the main unit was destroyed.</summary>
    public bool MainUnitDestroyed { get; set; }

    /// <summary>The main unit's hull health left as a fraction of full, or null if unknown.</summary>
    public double? MainUnitHull { get; set; }

    /// <summary>How the squadmates came out of it.</summary>
    public List<SquadmateOutcome> Squadmates { get; set; } = [];

    /// <summary>Each enemy destroyed, once per enemy.</summary>
    public List<KillDocument> Kills { get; set; } = [];

    /// <summary>The contract's salvage share.</summary>
    public int SalvageSharePercent { get; set; }

    /// <summary>The document that stores <paramref name="conclusion" />.</summary>
    public static ConclusionDocument From(Conclusion conclusion) => new()
    {
        ContractId = conclusion.ContractId,
        Ending = conclusion.Report.Ending,
        BonusObjectives = conclusion.Report.BonusObjectivesCompleted,
        RestPieces = conclusion.Report.RestPieces,
        MainUnit = conclusion.Outcome.MainUnitId,
        MainUnitDestroyed = conclusion.Outcome.MainUnitDestroyed,
        MainUnitHull = conclusion.Outcome.MainUnitHull,
        Squadmates = conclusion.Outcome.Squadmates.ToList(),
        Kills = conclusion.Outcome.Kills.Select(KillDocument.From).ToList(),
        SalvageSharePercent = conclusion.Outcome.SalvageSharePercent
    };

    internal Conclusion ToConclusion() => new(ContractId, new MissionReport(Ending, BonusObjectives) { RestPieces = RestPieces },
        new MissionOutcome(MainUnit, MainUnitDestroyed, Squadmates, Kills.Select(kill => kill.ToKill()).ToList(), SalvageSharePercent, MainUnitHull));
}

/// <summary>A stored <see cref="Kill" />.</summary>
public sealed class KillDocument
{
    /// <summary>The name the enemy is shown by; a HIVE unit's core name.</summary>
    public string Name { get; set; } = "";

    /// <summary>True for an enemy vehicle, false for a HIVE unit.</summary>
    public bool Vehicle { get; set; }

    /// <summary>What is left of an enemy vehicle, or null; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public WreckDocument? Wreck { get; set; }

    /// <summary>The document that stores <paramref name="kill" />.</summary>
    public static KillDocument From(Kill kill) => new()
    {
        Name = kill.Name, Vehicle = kill is VehicleKill, Wreck = kill is VehicleKill { Wreck: { } wreck } ? WreckDocument.From(wreck) : null
    };

    internal Kill ToKill() => Vehicle ? new VehicleKill(Name, Wreck?.ToWreck()) : new CoreKill(Name);
}

/// <summary>A stored <see cref="VehicleWreck" />.</summary>
public sealed class WreckDocument
{
    /// <summary>The game's identifier of its chassis.</summary>
    public string Chassis { get; set; } = "";

    /// <summary>Id of the variant it was built as, or null.</summary>
    public string? Variant { get; set; }

    /// <summary>Fitted weapons by mount.</summary>
    public List<WeaponFit> Weapons { get; set; } = [];

    /// <summary>Fitted modules by mount and slot.</summary>
    public List<ModuleFit> Modules { get; set; } = [];

    /// <summary>Its weapon sections' condition.</summary>
    public List<SectionConditionDocument> Sections { get; set; } = [];

    /// <summary>The document that stores <paramref name="wreck" />.</summary>
    public static WreckDocument From(VehicleWreck wreck) => new()
    {
        Chassis = wreck.Chassis,
        Variant = wreck.Variant,
        Weapons = wreck.Loadout.Weapons.ToList(),
        Modules = wreck.Loadout.Modules.ToList(),
        Sections = wreck.Sections.Select(SectionConditionDocument.From).ToList()
    };

    internal VehicleWreck ToWreck() => new(Chassis, new UnitLoadout(Weapons, Modules, []), Sections.Select(section => section.ToCondition()).ToList(), Variant);
}
