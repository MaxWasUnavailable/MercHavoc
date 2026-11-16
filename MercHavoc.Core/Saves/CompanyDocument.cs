using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Saves;

/// <summary>Why a company document couldn't be read.</summary>
public enum CompanyReadFailure
{
    /// <summary>It was read.</summary>
    None,

    /// <summary>The slot has no company document.</summary>
    Missing,

    /// <summary>The document isn't valid JSON or doesn't describe a company.</summary>
    Malformed,

    /// <summary>The document has a schema version this build doesn't read.</summary>
    UnsupportedVersion
}

/// <summary>The result of reading a company document.</summary>
/// <param name="Company">The company, or null if it couldn't be read.</param>
/// <param name="Failure">Why it couldn't be read.</param>
/// <param name="Detail">What went wrong, for the log; empty on success.</param>
public sealed record CompanyRead(Company? Company, CompanyReadFailure Failure, string Detail)
{
    internal static CompanyRead Failed(CompanyReadFailure failure, string detail) => new(null, failure, detail);
}

/// <summary>
///     An outfit's <see cref="Company" /> as stored in <c>Company.json</c> in the slot's folder. Version 10 holds the
///     calendar day, the units with their ids, variants, chassis changes (changed mounts, locked items and traits), loadouts,
///     section conditions (a destroyed section's items with their mounts, and its locked items) and whether they are
///     wrecks, the next unit id, the selected unit, the stock and chassis pieces, the
///     ledger (entries may reference what they settle, such as a contract), the jobs in work (refits and repairs), the
///     last contract's debrief and how the outfit ended. Versions 8 and 9 aren't read. Older versions are migrated
///     on read: version 7 has no chassis changes or variants; version 6 also has no wrecks,
///     chassis pieces, repairs, debrief or item mounts (its destroyed sections' items are matched to the loadout by
///     item); version 5 also has no section conditions, so its units are undamaged; version 4 also has no jobs and
///     numbers the next unit after its highest id; version 3 also has no ledger references; version 2 (units without ids, gear) numbers the units from 1 in roster order and stocks the
///     gear; version 1 (funds without a ledger) is read as founded on day 1 with its funds as starting funds.
/// </summary>
public sealed class CompanyDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Company.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 10;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; set; } = "";

    /// <summary>Today's day number on the outfit's calendar.</summary>
    public int Day { get; set; }

    /// <summary>The outfit's units, in the order they joined.</summary>
    public List<UnitDocument> Units { get; set; } = [];

    /// <summary>The id the next unit gets; null numbers it after the highest unit id.</summary>
    public int? NextUnitId { get; set; }

    /// <summary>Id of the unit the outfit fields and refits next; null selects the first.</summary>
    public int? SelectedUnit { get; set; }

    /// <summary>The items in stock.</summary>
    public List<GearStock> Stock { get; set; } = [];

    /// <summary>The chassis pieces in stock, by chassis identifier.</summary>
    public List<GearStock> ChassisPieces { get; set; } = [];

    /// <summary>The ledger entries, oldest first.</summary>
    public List<LedgerEntryDocument> Ledger { get; set; } = [];

    /// <summary>The jobs in work, in completion order.</summary>
    public List<JobDocument> Jobs { get; set; } = [];

    /// <summary>The debrief of the last settled contract, or null before the first.</summary>
    public DebriefDocument? Debrief { get; set; }

    /// <summary>How the outfit ended, or null while it is running.</summary>
    public OutfitEndDocument? End { get; set; }

    /// <summary>The document that stores <paramref name="company" />.</summary>
    public static CompanyDocument From(Company company) => new()
    {
        ScenarioId = company.ScenarioId,
        Day = company.Date.Day,
        Units = company.Units.Select(UnitDocument.From).ToList(),
        NextUnitId = company.NextUnitId,
        SelectedUnit = company.SelectedUnit?.Id,
        Stock = company.Stock.Items.ToList(),
        ChassisPieces = company.ChassisPieces.Items.ToList(),
        Ledger = company.Ledger.Entries
            .Select(entry => new LedgerEntryDocument { Day = entry.Date.Day, Kind = entry.Kind, Amount = entry.Amount, Description = entry.Description, Reference = entry.Reference })
            .ToList(),
        Jobs = company.Timeline.Jobs.Select(JobDocument.From).ToList(),
        Debrief = company.Debrief == null ? null : DebriefDocument.From(company.Debrief),
        End = company.End == null ? null : new OutfitEndDocument { Reason = company.End.Reason, Day = company.End.Date.Day }
    };

    /// <summary>Reads a company from the JSON of a company document of any version this build knows; null JSON means missing.</summary>
    public static CompanyRead Read(string? json)
    {
        if (json == null)
            return CompanyRead.Failed(CompanyReadFailure.Missing, $"There is no {FileName}");

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return CompanyRead.Failed(CompanyReadFailure.Malformed, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            return version switch
            {
                1 => new CompanyRead(document.ToObject<Version1>()!.Migrate(), CompanyReadFailure.None, ""),
                2 => new CompanyRead(document.ToObject<Version2>()!.Migrate(), CompanyReadFailure.None, ""),
                // Versions 3 to 7 are version 10 without its additions; their fields default to none. Versions 8 and 9 aren't read.
                3 or 4 or 5 or 6 or 7 or CurrentSchemaVersion => new CompanyRead(document.ToObject<CompanyDocument>()!.ToCompany(), CompanyReadFailure.None, ""),
                _ => CompanyRead.Failed(CompanyReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads versions 1 to 7 and {CurrentSchemaVersion}")
            };
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException or NullReferenceException)
        {
            return CompanyRead.Failed(CompanyReadFailure.Malformed, e.Message);
        }
    }

    private Company ToCompany() => new(
        ScenarioId,
        new CalendarDate(Day),
        Units.Select(unit => unit.ToUnit()),
        SelectedUnit,
        NextUnitId,
        new Stock(Stock),
        ToLedger(Ledger),
        new Timeline(Jobs.Select(job => job.ToJob())),
        ToEnd(End),
        new Stock(ChassisPieces),
        Debrief?.ToDebrief());

    private static Ledger ToLedger(IEnumerable<LedgerEntryDocument> entries) =>
        new(entries.Select(entry => new LedgerEntry(new CalendarDate(entry.Day), entry.Kind, entry.Amount, entry.Description, entry.Reference)));

    private static OutfitEnd? ToEnd(OutfitEndDocument? end) => end == null ? null : new OutfitEnd(end.Reason, new CalendarDate(end.Day));

    // Version 1: the founding funds, roster and gear, without a calendar or ledger.
    private sealed class Version1
    {
        public string ScenarioId { get; set; } = "";
        public int Funds { get; set; }
        public List<UnitSpec> Units { get; set; } = [];
        public List<GearStock> Gear { get; set; } = [];

        public Company Migrate() => Company.Found(new StartingScenario(ScenarioId, "", "", Funds, Units, Gear));
    }

    // Version 2: the roster as starter units without ids, and the stock as gear.
    private sealed class Version2
    {
        public string ScenarioId { get; set; } = "";
        public int Day { get; set; }
        public List<UnitSpec> Units { get; set; } = [];
        public List<GearStock> Gear { get; set; } = [];
        public List<LedgerEntryDocument> Ledger { get; set; } = [];
        public OutfitEndDocument? End { get; set; }

        public Company Migrate() => new(
            ScenarioId,
            new CalendarDate(Day),
            Units.Select((spec, index) => UnitInstance.FromSpec(index + 1, spec)),
            null,
            null,
            new Stock(Gear),
            ToLedger(Ledger),
            new Timeline([]),
            ToEnd(End));
    }
}

/// <summary>A stored <see cref="UnitInstance" />.</summary>
public sealed class UnitDocument
{
    /// <summary>The unit's number in its outfit.</summary>
    public int Id { get; set; }

    /// <summary>The unit's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>Identifier of the chassis.</summary>
    public string Chassis { get; set; } = "";

    /// <summary>Id of the variant the unit was built as, or null for a plain chassis.</summary>
    public string? Variant { get; set; }

    /// <summary>How the unit's chassis differs from the stock chassis, or null for a stock chassis; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public ChassisChangesDocument? Changes { get; set; }

    /// <summary>Structural integrity as a fraction of full.</summary>
    public double Condition { get; set; } = 1;

    /// <summary>True for a wreck, which can't deploy until repaired.</summary>
    public bool Wrecked { get; set; }

    /// <summary>The conditions of the damaged or destroyed weapon sections.</summary>
    public List<SectionConditionDocument> Sections { get; set; } = [];

    /// <summary>Fitted weapons by mount.</summary>
    public List<WeaponFit> Weapons { get; set; } = [];

    /// <summary>Fitted modules by mount and slot.</summary>
    public List<ModuleFit> Modules { get; set; } = [];

    /// <summary>Fitted support items by slot.</summary>
    public List<SupportFit> Supports { get; set; } = [];

    /// <summary>The weapon groups; empty means the default grouping.</summary>
    public List<WeaponGroup> WeaponGroups { get; set; } = [];

    /// <summary>The document that stores <paramref name="unit" />.</summary>
    public static UnitDocument From(UnitInstance unit) => new()
    {
        Id = unit.Id,
        Name = unit.Name,
        Chassis = unit.Chassis,
        Variant = unit.Variant,
        Changes = unit.Changes.IsNone ? null : ChassisChangesDocument.From(unit.Changes),
        Condition = unit.Condition,
        Wrecked = unit.Wrecked,
        Sections = unit.Sections.Select(SectionConditionDocument.From).ToList(),
        Weapons = unit.Loadout.Weapons.ToList(),
        Modules = unit.Loadout.Modules.ToList(),
        Supports = unit.Loadout.Supports.ToList(),
        WeaponGroups = unit.Loadout.WeaponGroups.ToList()
    };

    internal UnitInstance ToUnit() =>
        new(Id, Name, Chassis, Condition, new UnitLoadout(Weapons, Modules, Supports, WeaponGroups), Sections.Select(section => section.ToCondition()).ToList(),
            Wrecked, Variant, Changes?.ToChanges());
}

/// <summary>A stored <see cref="ChassisChanges" />.</summary>
public sealed class ChassisChangesDocument
{
    /// <summary>The weapon mounts that differ.</summary>
    public List<WeaponMountOverride> WeaponMounts { get; set; } = [];

    /// <summary>The module mounts that differ.</summary>
    public List<ModuleMountOverride> ModuleMounts { get; set; } = [];

    /// <summary>The locked weapons by mount.</summary>
    public List<WeaponFit> LockedWeapons { get; set; } = [];

    /// <summary>The locked modules by mount and slot.</summary>
    public List<ModuleFit> LockedModules { get; set; } = [];

    /// <summary>The locked support items by slot.</summary>
    public List<SupportFit> LockedSupports { get; set; } = [];

    /// <summary>The traits, with their names, descriptions and effects.</summary>
    public List<Trait> Traits { get; set; } = [];

    /// <summary>The document that stores <paramref name="changes" />.</summary>
    public static ChassisChangesDocument From(ChassisChanges changes) => new()
    {
        WeaponMounts = changes.WeaponMounts.ToList(),
        ModuleMounts = changes.ModuleMounts.ToList(),
        LockedWeapons = changes.Locked.Weapons.ToList(),
        LockedModules = changes.Locked.Modules.ToList(),
        LockedSupports = changes.Locked.Supports.ToList(),
        Traits = changes.Traits.ToList()
    };

    internal ChassisChanges ToChanges() => new(WeaponMounts, ModuleMounts, new UnitLoadout(LockedWeapons, LockedModules, LockedSupports, []), Traits);
}

/// <summary>A stored <see cref="SectionCondition" />.</summary>
public sealed class SectionConditionDocument
{
    /// <summary>The section's name.</summary>
    public string Section { get; set; } = "";

    /// <summary>Remaining structure as a fraction of full.</summary>
    public double Structure { get; set; } = 1;

    /// <summary>Remaining armor as a fraction of full.</summary>
    public double Armor { get; set; } = 1;

    /// <summary>The items the section carried when it was destroyed.</summary>
    public List<string> Items { get; set; } = [];

    /// <summary>The weapon mount of each item, in the same order; empty in records without mounts.</summary>
    public List<int> Mounts { get; set; } = [];

    /// <summary>The unit's locked items the destroyed section carried, which its repair restores.</summary>
    public List<string> LockedItems { get; set; } = [];

    /// <summary>The document that stores <paramref name="condition" />.</summary>
    public static SectionConditionDocument From(SectionCondition condition) => new()
    {
        Section = condition.Section,
        Structure = condition.Structure,
        Armor = condition.Armor,
        Items = condition.Items.ToList(),
        Mounts = condition.Mounts.ToList(),
        LockedItems = condition.LockedItems.ToList()
    };

    internal SectionCondition ToCondition() => new(Section, Structure, Armor, Items, Mounts, LockedItems);
}

/// <summary>A stored <see cref="LedgerEntry" />.</summary>
public sealed class LedgerEntryDocument
{
    /// <summary>The entry's day number.</summary>
    public int Day { get; set; }

    /// <summary>What the entry is for.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public LedgerEntryKind Kind { get; set; }

    /// <summary>Scrip received (positive) or paid (negative).</summary>
    public int Amount { get; set; }

    /// <summary>A line for the player.</summary>
    public string Description { get; set; } = "";

    /// <summary>Id of what the entry settles, or null; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Reference { get; set; }
}

/// <summary>What a scheduled job is.</summary>
public enum JobKind
{
    /// <summary>A <see cref="RefitJob" />.</summary>
    Refit,

    /// <summary>A <see cref="RepairJob" />.</summary>
    Repair
}

/// <summary>A stored <see cref="ScheduledJob" />.</summary>
public sealed class JobDocument
{
    /// <summary>What the job is.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public JobKind Kind { get; set; }

    /// <summary>Id of the unit the job holds.</summary>
    public int Unit { get; set; }

    /// <summary>The day the job started.</summary>
    public int StartDay { get; set; }

    /// <summary>The day the job completes.</summary>
    public int CompletesDay { get; set; }

    /// <summary>For a refit, the items fitted.</summary>
    public List<GearStock> Fitted { get; set; } = [];

    /// <summary>For a refit, the items removed.</summary>
    public List<GearStock> Removed { get; set; } = [];

    /// <summary>For a repair, the parts repaired; left out of the JSON for other jobs.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public List<string>? Parts { get; set; }

    /// <summary>The document that stores <paramref name="job" />.</summary>
    public static JobDocument From(ScheduledJob job) => job switch
    {
        RefitJob refit => new JobDocument
        {
            Kind = JobKind.Refit,
            Unit = refit.UnitId,
            StartDay = refit.Start.Day,
            CompletesDay = refit.Completes.Day,
            Fitted = refit.Change.Fitted.ToList(),
            Removed = refit.Change.Removed.ToList()
        },
        RepairJob repair => new JobDocument
        {
            Kind = JobKind.Repair,
            Unit = repair.UnitId,
            StartDay = repair.Start.Day,
            CompletesDay = repair.Completes.Day,
            Parts = repair.Parts.ToList()
        },
        _ => throw new ArgumentException($"Jobs of type {job.GetType().Name} can't be stored", nameof(job))
    };

    internal ScheduledJob ToJob() => Kind switch
    {
        JobKind.Refit => new RefitJob(Unit, new CalendarDate(StartDay), new CalendarDate(CompletesDay), new LoadoutChange(Fitted, Removed)),
        JobKind.Repair => new RepairJob(Unit, new CalendarDate(StartDay), new CalendarDate(CompletesDay), Parts ?? []),
        _ => throw new FormatException($"Unknown job kind {Kind}")
    };
}

/// <summary>A stored <see cref="OutfitEnd" />.</summary>
public sealed class OutfitEndDocument
{
    /// <summary>Why the outfit ended.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public OutfitEndReason Reason { get; set; }

    /// <summary>The day it ended.</summary>
    public int Day { get; set; }
}

/// <summary>A stored <see cref="Debriefs.Debrief" />.</summary>
public sealed class DebriefDocument
{
    /// <summary>The contract's id.</summary>
    public string ContractId { get; set; } = "";

    /// <summary>The contract's name.</summary>
    public string ContractName { get; set; } = "";

    /// <summary>The employer's name.</summary>
    public string EmployerName { get; set; } = "";

    /// <summary>How the mission ended.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public ContractEnding Ending { get; set; }

    /// <summary>The day the mission ended.</summary>
    public int Day { get; set; }

    /// <summary>Scrip earned.</summary>
    public int Pay { get; set; }

    /// <summary>The part of <see cref="Pay" /> earned by bonus objectives.</summary>
    public int Bonus { get; set; }

    /// <summary>The change in standing with the employer.</summary>
    public int StandingChange { get; set; }

    /// <summary>The units that deployed and what became of them.</summary>
    public List<UnitFateDocument> Units { get; set; } = [];

    /// <summary>The enemies destroyed, once per enemy.</summary>
    public List<string> Kills { get; set; } = [];

    /// <summary>Salvage the contract granted outright.</summary>
    public List<SalvageDocument> Rewards { get; set; } = [];

    /// <summary>The salvage to pick from.</summary>
    public List<SalvageDocument> SalvagePool { get; set; } = [];

    /// <summary>How many pieces of the pool may be claimed.</summary>
    public int Picks { get; set; }

    /// <summary>The indexes in the pool that were claimed.</summary>
    public List<int> Claimed { get; set; } = [];

    /// <summary>The units assembled from chassis pieces.</summary>
    public List<string> Assembled { get; set; } = [];

    /// <summary>True once the picks are claimed.</summary>
    public bool Closed { get; set; }

    /// <summary>The document that stores <paramref name="debrief" />.</summary>
    public static DebriefDocument From(Debrief debrief) => new()
    {
        ContractId = debrief.ContractId,
        ContractName = debrief.ContractName,
        EmployerName = debrief.EmployerName,
        Ending = debrief.Ending,
        Day = debrief.Date.Day,
        Pay = debrief.Pay,
        Bonus = debrief.Bonus,
        StandingChange = debrief.StandingChange,
        Units = debrief.Units.Select(UnitFateDocument.From).ToList(),
        Kills = debrief.Kills.ToList(),
        Rewards = debrief.Rewards.Select(SalvageDocument.From).ToList(),
        SalvagePool = debrief.SalvagePool.Select(SalvageDocument.From).ToList(),
        Picks = debrief.Picks,
        Claimed = debrief.Claimed.ToList(),
        Assembled = debrief.Assembled.ToList(),
        Closed = debrief.Closed
    };

    internal Debrief ToDebrief() => new(ContractId, ContractName, EmployerName, Ending, new CalendarDate(Day), Pay, StandingChange,
        Units.Select(fate => fate.ToFate()).ToList(), Kills, Rewards.Select(salvage => salvage.ToSalvage()).ToList(),
        SalvagePool.Select(salvage => salvage.ToSalvage()).ToList(), Picks, Claimed, Assembled, Closed, Bonus);
}

/// <summary>A stored <see cref="UnitFate" />.</summary>
public sealed class UnitFateDocument
{
    /// <summary>The unit's id.</summary>
    public int UnitId { get; set; }

    /// <summary>The unit's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>What became of it.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public UnitFateKind Fate { get; set; }

    /// <summary>The items lost.</summary>
    public List<string> ItemsLost { get; set; } = [];

    /// <summary>The items kept.</summary>
    public List<string> ItemsKept { get; set; } = [];

    /// <summary>The document that stores <paramref name="fate" />.</summary>
    public static UnitFateDocument From(UnitFate fate) => new()
    {
        UnitId = fate.UnitId, Name = fate.Name, Fate = fate.Fate, ItemsLost = fate.ItemsLost.ToList(), ItemsKept = fate.ItemsKept.ToList()
    };

    internal UnitFate ToFate() => new(UnitId, Name, Fate, ItemsLost, ItemsKept);
}

/// <summary>A stored <see cref="Salvage" />.</summary>
public sealed class SalvageDocument
{
    /// <summary>What it is.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public SalvageKind Kind { get; set; }

    /// <summary>The game's identifier of the item or chassis.</summary>
    public string Id { get; set; } = "";

    /// <summary>The document that stores <paramref name="salvage" />.</summary>
    public static SalvageDocument From(Salvage salvage) => new() { Kind = salvage.Kind, Id = salvage.Id };

    internal Salvage ToSalvage() => new(Kind, Id);
}
