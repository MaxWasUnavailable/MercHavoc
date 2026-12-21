using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using Newtonsoft.Json;

namespace MercHavoc.Core.Reputations;

/// <summary>
///     A parsed reputation content file: JSON with a <c>schemaVersion</c>, <c>notoriety</c> (its <c>max</c>, the
///     difficulty <c>ceilings</c> and a contract's <c>stakes</c>), <c>standing</c> (its <c>cap</c>, the
///     <c>marketAccess</c> threshold, the <c>failureFactors</c> and the <c>bands</c>) and the <c>easySlot</c>. A mission type
///     without a failure factor has 1. A band without a <c>pay</c> factor has 1, and one without a <c>hostility</c> none.
///     Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class ReputationFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    /// <summary>The hostilities by their name in content.</summary>
    internal static readonly IReadOnlyDictionary<string, Hostility> HostilityNames = new Dictionary<string, Hostility>
    {
        ["reinforcements"] = Hostility.Reinforcements, ["kill-squad"] = Hostility.KillSquad
    };

    private ReputationFile(ReputationRules? rules, IReadOnlyList<string> errors)
    {
        Rules = rules;
        Errors = errors;
    }

    /// <summary>The rules, or null if the file has problems.</summary>
    public ReputationRules? Rules { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses a reputation file, for the reputation kept with <paramref name="factions" />. Problems are reported in
    ///     <see cref="Errors" />, never thrown.
    /// </summary>
    public static ReputationFile Parse(string json, IReadOnlyList<Faction> factions)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid reputation file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid reputation file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported reputation file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Notoriety is not { } notoriety)
            return Failed("notoriety is missing");
        if (file.Standing is not { } standing)
            return Failed("standing is missing");
        if (file.EasySlot is not { Notoriety: { } easyNotoriety } easy)
            return Failed("easySlot or its notoriety is missing");

        var errors = new List<string>();
        CheckNotoriety(notoriety, errors);
        CheckStanding(standing, errors);
        if (easy.BelowCeiling < 0 || easy.FromCeiling <= easy.BelowCeiling)
            errors.Add("easySlot.belowCeiling can't be negative and must be below fromCeiling");
        if (IsNegative(easyNotoriety) || easy.MaxStandingGain < 0)
            errors.Add("easySlot: notoriety and maxStandingGain can't be negative");

        return errors.Count > 0
            ? new ReputationFile(null, errors)
            : new ReputationFile(new ReputationRules(
                new NotorietyRules(notoriety.Max, notoriety.Ceilings, notoriety.Stakes),
                new StandingRules(standing.Cap, standing.MarketAccess, standing.FailureFactors,
                    standing.Bands.Select(ToBand).ToList(), standing.MarketPreview ?? 0),
                new EasySlotRules(easy.FromCeiling, easy.BelowCeiling, easyNotoriety, easy.MaxStandingGain), factions), []);
    }

    private static StandingBand ToBand(BandDto dto) =>
        new(dto.Name, dto.From, dto.Offers, dto.Pay, dto.Hostility == null ? Hostility.None : HostilityNames[dto.Hostility]);

    private static void CheckNotoriety(NotorietyDto notoriety, List<string> errors)
    {
        var ceilings = notoriety.Ceilings;
        if (ceilings.Count == 0 || ceilings[0].From != 0)
            errors.Add("notoriety.ceilings must start from 0");
        if (ceilings.Zip(ceilings.Skip(1), (a, b) => a.From < b.From && a.Difficulty < b.Difficulty).Any(rises => !rises))
            errors.Add("notoriety.ceilings must rise, in notoriety and in difficulty");
        if (ceilings.Any(c => c.From > notoriety.Max))
            errors.Add("notoriety.ceilings can't start above notoriety.max");
        if (ceilings.Any(c => c.Difficulty is < 1 or > 10))
            errors.Add("notoriety.ceilings: a difficulty must be from 1 to 10");
        if (notoriety.Stakes.Count == 0 || notoriety.Stakes.Any(IsNegative))
            errors.Add("notoriety.stakes can't be empty or negative");
    }

    private static void CheckStanding(StandingDto standing, List<string> errors)
    {
        if (standing.Cap < 1 || Math.Abs(standing.MarketAccess) > standing.Cap)
            errors.Add("standing.cap must be at least 1 and marketAccess within it");
        if (standing.MarketPreview == null)
            errors.Add("standing.marketPreview is missing");
        else if (Math.Abs(standing.MarketPreview.Value) > standing.Cap || standing.MarketPreview > standing.MarketAccess)
            errors.Add("standing.marketPreview must be within the cap and at most marketAccess");
        foreach (var (type, factor) in standing.FailureFactors.Select(pair => (pair.Key, pair.Value)))
        {
            if (!ContractTemplate.MissionTypes.Contains(type))
                errors.Add($"standing.failureFactors: unknown mission type '{type}'; expected {string.Join(", ", ContractTemplate.MissionTypes)}");
            if (factor <= 0)
                errors.Add($"standing.failureFactors: the factor of '{type}' must be positive");
        }

        var bands = standing.Bands;
        if (bands.Count == 0 || bands[0].From != -standing.Cap)
            errors.Add("standing.bands must start from the lowest standing");
        if (bands.Zip(bands.Skip(1), (a, b) => a.From < b.From).Any(rises => !rises))
            errors.Add("standing.bands must rise");
        if (bands.Any(b => b.From > standing.Cap))
            errors.Add("standing.bands can't start above standing.cap");
        errors.AddRange(bands.GroupBy(b => b.Name).Where(g => g.Count() > 1).Select(g => $"standing.bands: the name '{g.Key}' is used twice"));
        foreach (var band in bands)
        {
            var where = $"standing.bands '{band.Name}'";
            if (string.IsNullOrWhiteSpace(band.Name))
                errors.Add($"{where}: the name is missing");
            if (band.Offers.Any(weight => weight < 0) || band.Offers.All(weight => weight == 0))
                errors.Add($"{where}: offers needs weights, none negative and one above 0");
            if (band.Pay <= 0)
                errors.Add($"{where}: pay must be positive");
            if (band.Hostility != null && !HostilityNames.ContainsKey(band.Hostility))
                errors.Add($"{where}: unknown hostility '{band.Hostility}'; expected {string.Join(" or ", HostilityNames.Keys)}");
        }
    }

    private static bool IsNegative(NotorietyStakes stakes) => stakes.Completed < 0 || stakes.Failed < 0;

    private static ReputationFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public NotorietyDto? Notoriety { get; set; }
        public StandingDto? Standing { get; set; }
        public EasySlotDto? EasySlot { get; set; }
    }

    private sealed class NotorietyDto
    {
        public int Max { get; set; }
        public List<CeilingStep> Ceilings { get; set; } = [];
        public List<NotorietyStakes> Stakes { get; set; } = [];
    }

    private sealed class StandingDto
    {
        public int Cap { get; set; }
        public int MarketAccess { get; set; }
        public int? MarketPreview { get; set; }
        public Dictionary<string, double> FailureFactors { get; set; } = [];
        public List<BandDto> Bands { get; set; } = [];
    }

    private sealed class BandDto
    {
        public string Name { get; set; } = "";
        public int From { get; set; }
        public List<int> Offers { get; set; } = [];
        public double Pay { get; set; } = 1;
        public string? Hostility { get; set; }
    }

    private sealed class EasySlotDto
    {
        public int FromCeiling { get; set; }
        public int BelowCeiling { get; set; }
        public NotorietyStakes? Notoriety { get; set; }
        public int MaxStandingGain { get; set; }
    }
}
