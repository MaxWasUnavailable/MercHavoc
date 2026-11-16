using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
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

    /// <summary>
    ///     The current <see cref="SchemaVersion" />. Version 2 adds <see cref="Contract.Force" />; a version 1 document reads
    ///     as contracts without a force. Version 3 adds <see cref="ContractObjective.Spec" />; an earlier document reads as
    ///     contracts with the mission's own objectives only. Version 4 adds <see cref="ContractForce.Origin" />; an earlier
    ///     document reads as contracts with hand-written forces.
    /// </summary>
    public const int CurrentSchemaVersion = 4;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The seed of the current or next board.</summary>
    public long Seed { get; set; }

    /// <summary>The contracts on offer.</summary>
    public List<Contract> Board { get; set; } = [];

    /// <summary>The accepted contract, or null.</summary>
    public Contract? Accepted { get; set; }

    /// <summary>Standing per employer id.</summary>
    public Dictionary<string, int> Standing { get; set; } = new();

    /// <summary>Settled contracts, oldest first.</summary>
    public List<ContractRecordDocument> History { get; set; } = [];

    /// <summary>The document that stores <paramref name="book" />.</summary>
    public static ContractsDocument From(ContractBook book) => new()
    {
        Seed = book.Seed,
        Board = book.Board.ToList(),
        Accepted = book.Accepted,
        Standing = book.Standing.ToDictionary(pair => pair.Key, pair => pair.Value),
        History = book.History.Select(r => new ContractRecordDocument
        {
            ContractId = r.ContractId, Name = r.Name, EmployerId = r.EmployerId, EmployerName = r.EmployerName, Ending = r.Ending,
            Pay = r.Pay, Bonus = r.Bonus, StandingChange = r.StandingChange, Days = r.Days, Day = r.Date.Day
        }).ToList()
    };

    /// <summary>Reads contracts from the JSON of a contracts document; null JSON means missing.</summary>
    public static ContractsRead Read(string? json)
    {
        if (json == null)
            return new ContractsRead(null, ContractsReadFailure.Missing, $"There is no {FileName}");

        try
        {
            if (JToken.Parse(json) is not JObject document)
                return new ContractsRead(null, ContractsReadFailure.Malformed, "The document isn't a JSON object");

            var version = document.Value<int?>(nameof(SchemaVersion)) ?? 0;
            if (version is < 1 or > CurrentSchemaVersion)
                return new ContractsRead(null, ContractsReadFailure.UnsupportedVersion,
                    $"The document has schema version {version}; this build reads versions 1 to {CurrentSchemaVersion}");

            var stored = document.ToObject<ContractsDocument>()!;
            var book = new ContractBook(stored.Seed, stored.Board, stored.Accepted, stored.Standing,
                stored.History.Select(r => new ContractRecord(r.ContractId, r.Name, r.EmployerId, r.EmployerName, r.Ending, r.Pay,
                    r.StandingChange, r.Days, new CalendarDate(r.Day), r.Bonus)));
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

    /// <summary>Days the contract takes on the outfit's calendar.</summary>
    public int Days { get; set; }

    /// <summary>The day its mission ended.</summary>
    public int Day { get; set; }
}
