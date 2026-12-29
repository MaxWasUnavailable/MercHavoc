using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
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
///     An outfit's <see cref="Company" /> as stored in <c>Company.json</c> in the slot's folder. Version 16 holds the
///     starting scenario and the seed its picks were drawn with, the calendar day, the units with their ids, variants, chassis changes (changed mounts, locked items and traits), loadouts,
///     section conditions (a destroyed section's items with their mounts, and its locked items) and whether they are
///     wrecks, the next unit id, the stock, the chassis pieces by chassis and variant, the ledger (entries may reference what
///     they settle, such as a contract), the jobs in work (refits and repairs), the last contract's debrief (its chassis pieces with their variants), the market's stock
///     (absent for a stock never drawn), the outfit's settings, its base (the entry fitted in each section, the damaged sections and the installations and repairs in work), its pilots
///     (absent for an outfit without any: the pilots with their skills and experience, those lost, the next pilot id and the candidates for hire) and how the outfit ended. Other versions aren't read.
/// </summary>
public sealed class CompanyDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Company.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 16;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; set; } = "";

    /// <summary>The seed the starting scenario's picks were drawn with.</summary>
    public long FoundingSeed { get; set; }

    /// <summary>Today's day number on the outfit's calendar.</summary>
    public int Day { get; set; }

    /// <summary>The outfit's units, in the order they joined.</summary>
    public List<UnitDocument> Units { get; set; } = [];

    /// <summary>The id the next unit gets.</summary>
    public int NextUnitId { get; set; }

    /// <summary>The items in stock.</summary>
    public List<GearStock> Stock { get; set; } = [];

    /// <summary>The chassis pieces in stock, by chassis and variant.</summary>
    public List<ChassisPieceDocument> ChassisPieces { get; set; } = [];

    /// <summary>The ledger entries, oldest first.</summary>
    public List<LedgerEntryDocument> Ledger { get; set; } = [];

    /// <summary>The jobs in work, in completion order.</summary>
    public List<JobDocument> Jobs { get; set; } = [];

    /// <summary>The debrief of the last settled contract, or null before the first.</summary>
    public DebriefDocument? Debrief { get; set; }

    /// <summary>The market's stock, or null if it has never been drawn; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public MarketStockDocument? Market { get; set; }

    /// <summary>The outfit's settings, by setting id.</summary>
    public Dictionary<string, string> Settings { get; set; } = [];

    /// <summary>The outfit's base, or null for one with each section's start.</summary>
    public OutfitBaseDocument? Base { get; set; }

    /// <summary>The outfit's pilots, or null if it has never had any nor a hiring list; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public PilotRosterDocument? Pilots { get; set; }

    /// <summary>The key of the last encounter whose changes the company has, or null for none; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? LastEncounter { get; set; }

    /// <summary>How the outfit ended, or null while it is running.</summary>
    public OutfitEndDocument? End { get; set; }

    /// <summary>The document that stores <paramref name="company" />.</summary>
    public static CompanyDocument From(Company company) => new()
    {
        ScenarioId = company.ScenarioId,
        FoundingSeed = company.FoundingSeed,
        LastEncounter = company.LastEncounter,
        Day = company.Date.Day,
        Units = company.Units.Select(UnitDocument.From).ToList(),
        NextUnitId = company.NextUnitId,
        Stock = company.Stock.Items.ToList(),
        ChassisPieces = company.ChassisPieces.Items.Select(ChassisPieceDocument.From).ToList(),
        Ledger = company.Ledger.Entries
            .Select(entry => new LedgerEntryDocument { Day = entry.Date.Day, Kind = entry.Kind, Amount = entry.Amount, Description = entry.Description, Reference = entry.Reference })
            .ToList(),
        Jobs = company.Timeline.Jobs.Select(JobDocument.From).ToList(),
        Debrief = company.Debrief == null ? null : DebriefDocument.From(company.Debrief),
        Market = company.Market.RestockDay == 0 ? null : MarketStockDocument.From(company.Market),
        Settings = company.Settings.Values.ToDictionary(value => value.Key, value => value.Value),
        Base = OutfitBaseDocument.From(company.Base),
        Pilots = company.Pilots.NextId == 1 && company.Pilots.Hiring.RestockNumber == 0 ? null : PilotRosterDocument.From(company.Pilots),
        End = company.End == null ? null : new OutfitEndDocument { Reason = company.End.Reason, Day = company.End.Date.Day }
    };

    /// <summary>
    ///     Reads a company from the JSON of a company document; null JSON means missing. The base is one of the sections in
    ///     <paramref name="baseCatalog" />, and the settings are completed from <paramref name="settings" />
    ///     (<see cref="SettingCatalog.Complete" />) if given.
    /// </summary>
    public static CompanyRead Read(string? json, BaseCatalog baseCatalog, SettingCatalog? settings = null)
    {
        if (json == null)
            return CompanyRead.Failed(CompanyReadFailure.Missing, $"There is no {FileName}");

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return CompanyRead.Failed(CompanyReadFailure.Malformed, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            return version == CurrentSchemaVersion
                ? new CompanyRead(document.ToObject<CompanyDocument>()!.ToCompany(settings, baseCatalog), CompanyReadFailure.None, "")
                : CompanyRead.Failed(CompanyReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException or NullReferenceException)
        {
            return CompanyRead.Failed(CompanyReadFailure.Malformed, e.Message);
        }
    }

    private Company ToCompany(SettingCatalog? catalog, BaseCatalog baseCatalog)
    {
        var settings = new OutfitSettings(Settings);
        catalog?.Complete(settings);
        return new Company(
            ScenarioId,
            new CalendarDate(Day),
            Units.Select(unit => unit.ToUnit()),
            NextUnitId,
            new Stock(Stock),
            ToLedger(Ledger),
            new Timeline(Jobs.Select(job => job.ToJob())),
            ToEnd(End),
            new ChassisPieceStock(ChassisPieces.Select(pieces => pieces.ToCount())),
            Debrief?.ToDebrief(),
            FoundingSeed,
            Market?.ToStock(),
            settings,
            (Base ?? new OutfitBaseDocument()).ToBase(baseCatalog),
            Pilots?.ToRoster()) { LastEncounter = LastEncounter };
    }

    private static Ledger ToLedger(IEnumerable<LedgerEntryDocument> entries) =>
        new(entries.Select(entry => new LedgerEntry(new CalendarDate(entry.Day), entry.Kind, entry.Amount, entry.Description, entry.Reference)));

    private static OutfitEnd? ToEnd(OutfitEndDocument? end) => end == null ? null : new OutfitEnd(end.Reason, new CalendarDate(end.Day));
}

/// <summary>A stored <see cref="OutfitBase" />.</summary>
public sealed class OutfitBaseDocument
{
    /// <summary>The fitted entry ids by section id.</summary>
    public Dictionary<string, string> Fitted { get; set; } = [];

    /// <summary>The ids of the damaged sections.</summary>
    public List<string> Damaged { get; set; } = [];

    /// <summary>The installations and repairs in work, in completion order.</summary>
    public List<BaseInstallationDocument> InWork { get; set; } = [];

    /// <summary>The document that stores <paramref name="outfitBase" />.</summary>
    public static OutfitBaseDocument From(OutfitBase outfitBase) => new()
    {
        Fitted = outfitBase.Fitted.ToDictionary(entry => entry.Key, entry => entry.Value),
        Damaged = outfitBase.Damaged.ToList(),
        InWork = outfitBase.Installations
            .Select(work => new BaseInstallationDocument { Section = work.SectionId, Entry = work.EntryId, Start = work.Start.Day, Completes = work.Completes.Day })
            .ToList()
    };

    internal OutfitBase ToBase(BaseCatalog catalog) => new(catalog, Fitted,
        InWork.Select(work => new BaseInstallation(work.Section, work.Entry, new CalendarDate(work.Start), new CalendarDate(work.Completes))),
        Damaged);
}

/// <summary>A stored <see cref="BaseInstallation" />.</summary>
public sealed class BaseInstallationDocument
{
    /// <summary>Id of the section in work.</summary>
    public string Section { get; set; } = "";

    /// <summary>Id of the entry being installed, or null for a repair.</summary>
    public string? Entry { get; set; }

    /// <summary>The day number the work started.</summary>
    public int Start { get; set; }

    /// <summary>The day number the work is done.</summary>
    public int Completes { get; set; }
}

/// <summary>A stored <see cref="MarketStock" />.</summary>
public sealed class MarketStockDocument
{
    /// <summary>The number of the last restock that came.</summary>
    public int RestockNumber { get; set; }

    /// <summary>The day of the last restock that came.</summary>
    public int RestockDay { get; set; }

    /// <summary>The days between restocks.</summary>
    public int RestockDays { get; set; }

    /// <summary>The offers the base added to the last restock on its day, by kind.</summary>
    public Dictionary<ListingKind, int> AddedOffers { get; set; } = [];

    /// <summary>The entries of the sectors drawn since the last restock, by sector id, in the order they were drawn.</summary>
    public Dictionary<string, List<StockEntryDocument>> Sectors { get; set; } = [];

    /// <summary>The document that stores <paramref name="stock" />.</summary>
    public static MarketStockDocument From(MarketStock stock) => new()
    {
        RestockNumber = stock.RestockNumber,
        RestockDay = stock.RestockDay,
        RestockDays = stock.RestockDays,
        AddedOffers = stock.AddedOffers.ToDictionary(added => added.Key, added => added.Value),
        Sectors = stock.Sectors.ToDictionary(sector => sector.Key,
            sector => sector.Value.Select(entry => new StockEntryDocument { List = entry.List, Key = entry.Key, Kind = entry.Kind, Count = entry.Count }).ToList())
    };

    internal MarketStock ToStock() => new(RestockNumber, RestockDay, RestockDays,
        Sectors.Select(sector => new KeyValuePair<string, IReadOnlyList<StockEntry>>(sector.Key,
            sector.Value.Select(entry => new StockEntry(entry.List, entry.Key, entry.Kind, entry.Count)).ToList())), AddedOffers);
}

/// <summary>A stored <see cref="StockEntry" />.</summary>
public sealed class StockEntryDocument
{
    /// <summary>The list the entry is in.</summary>
    public string List { get; set; } = "";

    /// <summary>The listing's key.</summary>
    public string Key { get; set; } = "";

    /// <summary>What the listing is.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public ListingKind Kind { get; set; }

    /// <summary>How many are left to buy.</summary>
    public int Count { get; set; }
}

/// <summary>A stored <see cref="ChassisPieceCount" />.</summary>
public sealed class ChassisPieceDocument
{
    /// <summary>Identifier of the chassis.</summary>
    public string Chassis { get; set; } = "";

    /// <summary>Id of the variant the pieces are of, or null for the base chassis; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Variant { get; set; }

    /// <summary>How many pieces there are.</summary>
    public int Count { get; set; }

    /// <summary>The document that stores <paramref name="pieces" />.</summary>
    public static ChassisPieceDocument From(ChassisPieceCount pieces) =>
        new() { Chassis = pieces.Piece.Chassis, Variant = pieces.Piece.Variant, Count = pieces.Count };

    internal ChassisPieceCount ToCount() => new(new ChassisPiece(Chassis, Variant), Count);
}

/// <summary>A stored <see cref="UnitInstance" />.</summary>
public sealed class UnitDocument
{
    /// <summary>The unit's number in its outfit.</summary>
    public int Id { get; set; }

    /// <summary>The unit's default name.</summary>
    public string Name { get; set; } = "";

    /// <summary>The name the player gave the unit, or null for none; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Nickname { get; set; }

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

    /// <summary>The weapon groups; empty means the default grouping.</summary>
    public List<WeaponGroup> WeaponGroups { get; set; } = [];

    /// <summary>The document that stores <paramref name="unit" />.</summary>
    public static UnitDocument From(UnitInstance unit) => new()
    {
        Id = unit.Id,
        Name = unit.DefaultName,
        Nickname = unit.Nickname,
        Chassis = unit.Chassis,
        Variant = unit.Variant,
        Changes = unit.Changes.IsNone ? null : ChassisChangesDocument.From(unit.Changes),
        Condition = unit.Condition,
        Wrecked = unit.Wrecked,
        Sections = unit.Sections.Select(SectionConditionDocument.From).ToList(),
        Weapons = unit.Loadout.Weapons.ToList(),
        Modules = unit.Loadout.Modules.ToList(),
        WeaponGroups = unit.Loadout.WeaponGroups.ToList()
    };

    internal UnitInstance ToUnit() =>
        new(Id, Name, Chassis, Condition, new UnitLoadout(Weapons, Modules, WeaponGroups), Sections.Select(section => section.ToCondition()).ToList(),
            Wrecked, Variant, Changes?.ToChanges(), Nickname);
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

    /// <summary>The traits, with their names, descriptions and effects.</summary>
    public List<Trait> Traits { get; set; } = [];

    /// <summary>The document that stores <paramref name="changes" />.</summary>
    public static ChassisChangesDocument From(ChassisChanges changes) => new()
    {
        WeaponMounts = changes.WeaponMounts.ToList(),
        ModuleMounts = changes.ModuleMounts.ToList(),
        LockedWeapons = changes.Locked.Weapons.ToList(),
        LockedModules = changes.Locked.Modules.ToList(),
        Traits = changes.Traits.ToList()
    };

    internal ChassisChanges ToChanges() => new(WeaponMounts, ModuleMounts, new UnitLoadout(LockedWeapons, LockedModules, []), Traits);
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

    /// <summary>The weapon mount of each item, in the same order.</summary>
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

    internal SectionCondition ToCondition() => Mounts.Count == Items.Count
        ? new SectionCondition(Section, Structure, Armor, Items, Mounts, LockedItems)
        : throw new FormatException($"Section {Section} has {Items.Count} items but {Mounts.Count} mounts");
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

    /// <summary>The change in notoriety.</summary>
    public int NotorietyChange { get; set; }

    /// <summary>The change in standing with the target faction, or null for none.</summary>
    public OppositionChange? Opposition { get; set; }

    /// <summary>The units that deployed and what became of them.</summary>
    public List<UnitFateDocument> Units { get; set; } = [];

    /// <summary>The squadmates' pilots and what became of them, or null for none; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public List<PilotFateDocument>? Pilots { get; set; }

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
        NotorietyChange = debrief.NotorietyChange,
        Opposition = debrief.Opposition,
        Units = debrief.Units.Select(UnitFateDocument.From).ToList(),
        Pilots = debrief.Pilots.Count == 0 ? null : debrief.Pilots.Select(PilotFateDocument.From).ToList(),
        Kills = debrief.Kills.ToList(),
        Rewards = debrief.Rewards.Select(SalvageDocument.From).ToList(),
        SalvagePool = debrief.SalvagePool.Select(SalvageDocument.From).ToList(),
        Picks = debrief.Picks,
        Claimed = debrief.Claimed.ToList(),
        Closed = debrief.Closed
    };

    internal Debrief ToDebrief() => new(ContractId, ContractName, EmployerName, Ending, new CalendarDate(Day), Pay, StandingChange,
        Units.Select(fate => fate.ToFate()).ToList(), Kills, Rewards.Select(salvage => salvage.ToSalvage()).ToList(),
        SalvagePool.Select(salvage => salvage.ToSalvage()).ToList(), Picks, Claimed, Closed, Bonus,
        NotorietyChange, Opposition) { Pilots = (Pilots ?? []).Select(fate => fate.ToFate()).ToList() };
}

/// <summary>A stored <see cref="PilotFate" />.</summary>
public sealed class PilotFateDocument
{
    /// <summary>The pilot's id.</summary>
    public int PilotId { get; set; }

    /// <summary>The pilot's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>The unit they flew.</summary>
    public string Unit { get; set; } = "";

    /// <summary>What became of them.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public PilotFateKind Fate { get; set; }

    /// <summary>True if the contract earned them a skill point.</summary>
    public bool SkillPoint { get; set; }

    /// <summary>The document that stores <paramref name="fate" />.</summary>
    public static PilotFateDocument From(PilotFate fate) => new()
    {
        PilotId = fate.PilotId, Name = fate.Name, Unit = fate.Unit, Fate = fate.Fate, SkillPoint = fate.SkillPoint
    };

    internal PilotFate ToFate() => new(PilotId, Name, Unit, Fate, SkillPoint);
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

    /// <summary>For a chassis piece, id of the variant it is of, or null; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Variant { get; set; }

    /// <summary>The document that stores <paramref name="salvage" />.</summary>
    public static SalvageDocument From(Salvage salvage) => new() { Kind = salvage.Kind, Id = salvage.Id, Variant = salvage.Variant };

    internal Salvage ToSalvage() => new(Kind, Id, Variant);
}
