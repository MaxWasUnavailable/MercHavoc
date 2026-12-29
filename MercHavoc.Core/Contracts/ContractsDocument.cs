using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>Why a contracts document couldn't be read.</summary>
public enum ContractsReadFailure
{
    /// <summary>It was read.</summary>
    None,

    /// <summary>The slot has no contracts document.</summary>
    Missing,

    /// <summary>The document isn't valid JSON or doesn't describe contracts.</summary>
    Malformed,

    /// <summary>The document has a schema version this build doesn't read.</summary>
    UnsupportedVersion
}

/// <summary>The result of reading a contracts document.</summary>
/// <param name="Book">The contracts, or null if they couldn't be read.</param>
/// <param name="Failure">Why they couldn't be read.</param>
/// <param name="Detail">What went wrong, for the log; empty on success.</param>
public sealed record ContractsRead(ContractBook? Book, ContractsReadFailure Failure, string Detail);

/// <summary>An outfit's <see cref="ContractBook" /> as stored in <see cref="FileName" /> in the slot's folder.</summary>
public sealed class ContractsDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Contracts.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 7;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The seed of the current or next board.</summary>
    public long Seed { get; set; }

    /// <summary>The contracts on offer.</summary>
    public List<Contract> Board { get; set; } = [];

    /// <summary>The day the latest board was posted.</summary>
    public int PostedDay { get; set; } = CalendarDate.First.Day;

    /// <summary>The accepted contract, or null.</summary>
    public Contract? Accepted { get; set; }

    /// <summary>Whether the accepted contract's mission was launched.</summary>
    public bool Launched { get; set; }

    /// <summary>The key of the last encounter whose changes the contracts have, or null for none.</summary>
    public string? LastEncounter { get; set; }

    /// <summary>The offers encounters brought that aren't posted yet, each by its employer's id, or empty for anybody.</summary>
    public List<string> Promised { get; set; } = [];

    /// <summary>How the mission of the accepted contract or the one settled last ended, or null if it isn't known; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public ConclusionDocument? Concluded { get; set; }

    /// <summary>The outfit's notoriety.</summary>
    public int Notoriety { get; set; }

    /// <summary>Standing per faction id.</summary>
    public Dictionary<string, int> Standing { get; set; } = new();

    /// <summary>The day up to which standing has recovered.</summary>
    public int RecoveredDay { get; set; }

    /// <summary>Settled contracts, oldest first.</summary>
    public List<ContractRecordDocument> History { get; set; } = [];

    /// <summary>The document that stores <paramref name="book" />.</summary>
    public static ContractsDocument From(ContractBook book) => new()
    {
        Seed = book.Seed,
        Board = book.Board.ToList(),
        PostedDay = book.Posted.Day,
        Accepted = book.Accepted,
        Launched = book.Launched,
        LastEncounter = book.LastEncounter,
        Promised = book.Promised.ToList(),
        Concluded = book.Concluded == null ? null : ConclusionDocument.From(book.Concluded),
        Notoriety = book.Reputation.Notoriety,
        Standing = book.Reputation.Standings.ToDictionary(pair => pair.Key, pair => pair.Value),
        RecoveredDay = book.Reputation.Recovered.Day,
        History = book.History.Select(r => new ContractRecordDocument
        {
            ContractId = r.ContractId, Name = r.Name, EmployerId = r.EmployerId, EmployerName = r.EmployerName, Ending = r.Ending,
            Pay = r.Pay, Bonus = r.Bonus, StandingChange = r.StandingChange, NotorietyChange = r.NotorietyChange, Opposition = r.Opposition,
            Days = r.Days, Day = r.Date.Day, Front = r.Front
        }).ToList()
    };

    /// <summary>
    ///     Reads contracts from the JSON of a contracts document, with a reputation by <paramref name="rules" />; null JSON
    ///     means missing.
    /// </summary>
    public static ContractsRead Read(string? json, ReputationRules rules)
    {
        if (json == null)
            return new ContractsRead(null, ContractsReadFailure.Missing, $"There is no {FileName}");

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return new ContractsRead(null, ContractsReadFailure.Malformed, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version != CurrentSchemaVersion)
                return new ContractsRead(null, ContractsReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads version {CurrentSchemaVersion}");

            var stored = document.ToObject<ContractsDocument>()!;
            var reputation = new Reputation(rules, stored.Notoriety, stored.Standing, new CalendarDate(stored.RecoveredDay));
            var book = new ContractBook(stored.Seed, stored.Board, stored.Accepted, reputation,
                stored.History.Select(r => new ContractRecord(r.ContractId, r.Name, r.EmployerId, r.EmployerName, r.Ending, r.Pay,
                    r.StandingChange, r.Days, new CalendarDate(r.Day), r.Bonus, r.NotorietyChange, r.Opposition, r.Front)),
                stored.Concluded?.ToConclusion(), new CalendarDate(stored.PostedDay), stored.Launched, stored.LastEncounter, stored.Promised);
            return new ContractsRead(book, ContractsReadFailure.None, "");
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidCastException or FormatException)
        {
            return new ContractsRead(null, ContractsReadFailure.Malformed, e.Message);
        }
    }
}

/// <summary>A stored <see cref="ContractRecord" />.</summary>
public sealed class ContractRecordDocument
{
    /// <summary>The contract's id.</summary>
    public string ContractId { get; set; } = "";

    /// <summary>The contract's name.</summary>
    public string Name { get; set; } = "";

    /// <summary>The employer's content id.</summary>
    public string EmployerId { get; set; } = "";

    /// <summary>The employer's name.</summary>
    public string EmployerName { get; set; } = "";

    /// <summary>How its mission ended.</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public ContractEnding Ending { get; set; }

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

    /// <summary>Days the contract takes on the outfit's calendar.</summary>
    public int Days { get; set; }

    /// <summary>The day its mission ended.</summary>
    public int Day { get; set; }

    /// <summary>What it did to the front of its sector, or null for nothing.</summary>
    public FrontMove? Front { get; set; }
}
