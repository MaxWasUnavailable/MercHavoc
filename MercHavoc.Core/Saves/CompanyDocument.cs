using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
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
///     An outfit's <see cref="Company" /> as stored in <c>Company.json</c> in the slot's folder. Version 6 holds the
///     calendar day, the units with their ids, loadouts and section conditions, the next unit id, the selected unit,
///     the stock, the ledger (entries may reference what they settle, such as a contract), the jobs in work and how the
///     outfit ended. Older versions are migrated on read: version 5 has no section conditions, so its units are
///     undamaged; version 4 also has no jobs and numbers the next unit after its highest id; version 3 also has no
///     ledger references; version 2 (units without ids, gear) numbers the units from 1 in roster order and stocks the
///     gear; version 1 (funds without a ledger) is read as founded on day 1 with its funds as starting funds.
/// </summary>
public sealed class CompanyDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Company.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 6;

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

    /// <summary>The ledger entries, oldest first.</summary>
    public List<LedgerEntryDocument> Ledger { get; set; } = [];

    /// <summary>The jobs in work, in completion order.</summary>
    public List<JobDocument> Jobs { get; set; } = [];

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
        Ledger = company.Ledger.Entries
            .Select(entry => new LedgerEntryDocument { Day = entry.Date.Day, Kind = entry.Kind, Amount = entry.Amount, Description = entry.Description, Reference = entry.Reference })
            .ToList(),
        Jobs = company.Timeline.Jobs.Select(JobDocument.From).ToList(),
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
                // Versions 3 to 5 are version 6 without section conditions; 3 and 4 also lack jobs and the next unit id.
                3 or 4 or 5 or CurrentSchemaVersion => new CompanyRead(document.ToObject<CompanyDocument>()!.ToCompany(), CompanyReadFailure.None, ""),
                _ => CompanyRead.Failed(CompanyReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads versions 1 to {CurrentSchemaVersion}")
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
        ToEnd(End));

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

    /// <summary>Structural integrity as a fraction of full.</summary>
    public double Condition { get; set; } = 1;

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
        Condition = unit.Condition,
        Sections = unit.Sections.Select(SectionConditionDocument.From).ToList(),
        Weapons = unit.Loadout.Weapons.ToList(),
        Modules = unit.Loadout.Modules.ToList(),
        Supports = unit.Loadout.Supports.ToList(),
        WeaponGroups = unit.Loadout.WeaponGroups.ToList()
    };

    internal UnitInstance ToUnit() =>
        new(Id, Name, Chassis, Condition, new UnitLoadout(Weapons, Modules, Supports, WeaponGroups), Sections.Select(section => section.ToCondition()).ToList());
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

    /// <summary>The document that stores <paramref name="condition" />.</summary>
    public static SectionConditionDocument From(SectionCondition condition) => new()
    {
        Section = condition.Section,
        Structure = condition.Structure,
        Armor = condition.Armor,
        Items = condition.Items.ToList()
    };

    internal SectionCondition ToCondition() => new(Section, Structure, Armor, Items);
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
    Refit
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
        _ => throw new ArgumentException($"Jobs of type {job.GetType().Name} can't be stored", nameof(job))
    };

    internal ScheduledJob ToJob() => Kind switch
    {
        JobKind.Refit => new RefitJob(Unit, new CalendarDate(StartDay), new CalendarDate(CompletesDay), new LoadoutChange(Fitted, Removed)),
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
