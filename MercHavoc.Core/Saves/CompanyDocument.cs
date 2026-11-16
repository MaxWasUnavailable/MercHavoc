using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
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
///     An outfit's <see cref="Company" /> as stored in <c>Company.json</c> in the slot's folder. Version 2 holds the
///     calendar day, the ledger and how the outfit ended; version 1 documents (funds without a ledger) are migrated on
///     read, as founded on day 1 with their funds as starting funds.
/// </summary>
public sealed class CompanyDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Company.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 2;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; set; } = "";

    /// <summary>Today's day number on the outfit's calendar.</summary>
    public int Day { get; set; }

    /// <summary>The outfit's units; the first is the one it fields first.</summary>
    public List<UnitSpec> Units { get; set; } = [];

    /// <summary>Items in stock beyond what the units carry.</summary>
    public List<GearStock> Gear { get; set; } = [];

    /// <summary>The ledger entries, oldest first.</summary>
    public List<LedgerEntryDocument> Ledger { get; set; } = [];

    /// <summary>How the outfit ended, or null while it is running.</summary>
    public OutfitEndDocument? End { get; set; }

    /// <summary>The document that stores <paramref name="company" />.</summary>
    public static CompanyDocument From(Company company) => new()
    {
        ScenarioId = company.ScenarioId,
        Day = company.Date.Day,
        Units = company.Units.ToList(),
        Gear = company.Gear.ToList(),
        Ledger = company.Ledger.Entries
            .Select(entry => new LedgerEntryDocument { Day = entry.Date.Day, Kind = entry.Kind, Amount = entry.Amount, Description = entry.Description })
            .ToList(),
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
                CurrentSchemaVersion => new CompanyRead(document.ToObject<CompanyDocument>()!.ToCompany(), CompanyReadFailure.None, ""),
                _ => CompanyRead.Failed(CompanyReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads versions 1 to {CurrentSchemaVersion}")
            };
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException)
        {
            return CompanyRead.Failed(CompanyReadFailure.Malformed, e.Message);
        }
    }

    private Company ToCompany() => new(
        ScenarioId,
        new CalendarDate(Day),
        Units,
        Gear,
        new Ledger(Ledger.Select(entry => new LedgerEntry(new CalendarDate(entry.Day), entry.Kind, entry.Amount, entry.Description))),
        End == null ? null : new OutfitEnd(End.Reason, new CalendarDate(End.Day)));

    // Version 1: the founding funds, roster and gear, without a calendar or ledger.
    private sealed class Version1
    {
        public string ScenarioId { get; set; } = "";
        public int Funds { get; set; }
        public List<UnitSpec> Units { get; set; } = [];
        public List<GearStock> Gear { get; set; } = [];

        public Company Migrate() => Company.Found(new StartingScenario(ScenarioId, "", "", Funds, Units, Gear));
    }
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
