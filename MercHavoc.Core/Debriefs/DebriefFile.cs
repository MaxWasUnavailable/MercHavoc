using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Items;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Debriefs;

/// <summary>
///     A parsed debrief content file: JSON with a <c>schemaVersion</c>, the <c>losses</c> rules (recovery chances on a
///     completed and a failed contract, a wreck's condition, item survival chances), the <c>salvage</c> rules (pieces
///     per chassis, a stripped unit's condition, the contract reward table, the chassis pieces an enemy vehicle's wreck
///     leaves), the <c>corelessUnits</c>' names by object name and the <c>lootTables</c> by HIVE core name. A
///     loot entry names an <c>item</c> or a <c>chassisPiece</c> by the game's identifier, or neither for nothing, with
///     a <c>weight</c>, and may list the modded items it needs in <c>requires</c>; it can't name an item variant. Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall
///     back to a default.
/// </summary>
public sealed class DebriefFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private DebriefFile(DebriefRules? rules, IReadOnlyList<string> errors)
    {
        Rules = rules;
        Errors = errors;
    }

    /// <summary>The rules, or null if the file has problems.</summary>
    public DebriefRules? Rules { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a debrief file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static DebriefFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid debrief file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid debrief file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported debrief file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Losses is not { RecoveryChance: { } recovery } losses)
            return Failed("losses is missing, or its recoveryChance is");
        if (file.Salvage is not { } salvage)
            return Failed("salvage is missing");

        var errors = new List<string>();
        void Fraction(string name, double value)
        {
            if (value is < 0 or > 1)
                errors.Add($"{name} must be between 0 and 1");
        }

        Fraction("losses.recoveryChance.completed", recovery.Completed);
        Fraction("losses.recoveryChance.failed", recovery.Failed);
        Fraction("losses.itemSurvival", losses.ItemSurvival);
        Fraction("losses.sectionItemSurvival", losses.SectionItemSurvival);
        if (losses.WreckCondition is <= 0 or > 1)
            errors.Add("losses.wreckCondition must be above 0 and at most 1");
        if (salvage.StrippedCondition is <= 0 or > 1)
            errors.Add("salvage.strippedCondition must be above 0 and at most 1");
        if (salvage.PiecesPerChassis < 1)
            errors.Add("salvage.piecesPerChassis must be at least 1");
        if (salvage.WreckPieces == null)
            errors.Add("salvage.wreckPieces is missing");
        else if (salvage.WreckPieces < 0)
            errors.Add("salvage.wreckPieces must be at least 0");
        var pieces = salvage.ChassisPieces ?? new Dictionary<string, int>();
        errors.AddRange(pieces.Where(p => p.Value < 1).Select(p => $"salvage.chassisPieces '{p.Key}' must be at least 1"));

        var units = file.CorelessUnits ?? new Dictionary<string, string>();
        errors.AddRange(units.Where(u => string.IsNullOrWhiteSpace(u.Value)).Select(u => $"corelessUnits '{u.Key}' has no name"));

        var reward = Entries("salvage.contractReward", salvage.ContractReward, errors);
        var tables = (file.LootTables ?? new Dictionary<string, List<EntryDto>?>())
            .ToDictionary(t => t.Key, t => Entries($"lootTables '{t.Key}'", t.Value, errors));

        return errors.Count > 0
            ? new DebriefFile(null, errors)
            : new DebriefFile(new DebriefRules(
                new LossRules(recovery.Completed, recovery.Failed, losses.WreckCondition, losses.ItemSurvival, losses.SectionItemSurvival),
                new SalvageRules(salvage.PiecesPerChassis, pieces, salvage.StrippedCondition, reward, salvage.WreckPieces ?? 0),
                new LootTables(tables)) { CorelessUnits = units }, []);
    }

    private static IReadOnlyList<LootEntry> Entries(string where, List<EntryDto>? entries, List<string> errors)
    {
        var parsed = new List<LootEntry>();
        foreach (var (entry, index) in (entries ?? []).Select((entry, index) => (entry, index)))
        {
            if (entry.Item != null && entry.ChassisPiece != null)
                errors.Add($"{where} entry {index} names both an item and a chassis piece");
            else if (ItemKey.IsKey(entry.Item))
                errors.Add($"{where} entry {index}: '{entry.Item}' is an item variant; loot can't name item variants");
            else if (entry.Weight < 1)
                errors.Add($"{where} entry {index} must have a weight of at least 1");
            else if (ModRequirement.Problems(entry.Requires, $"{where} entry {index}", entry.Item, entry.ChassisPiece) is { Count: > 0 } problems)
                errors.AddRange(problems);
            else
                parsed.Add(new LootEntry(
                    entry.Item != null ? new Salvage(SalvageKind.Item, entry.Item)
                    : entry.ChassisPiece != null ? new Salvage(SalvageKind.ChassisPiece, entry.ChassisPiece)
                    : null,
                    entry.Weight, entry.Requires?.Select(r => r ?? "").ToList()));
        }

        return parsed;
    }

    private static DebriefFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public LossesDto? Losses { get; set; }
        public SalvageDto? Salvage { get; set; }
        public Dictionary<string, string>? CorelessUnits { get; set; }
        public Dictionary<string, List<EntryDto>?>? LootTables { get; set; }
    }

    private sealed class LossesDto
    {
        public RecoveryDto? RecoveryChance { get; set; }
        public double WreckCondition { get; set; }
        public double ItemSurvival { get; set; }
        public double SectionItemSurvival { get; set; }
    }

    private sealed class RecoveryDto
    {
        public double Completed { get; set; }
        public double Failed { get; set; }
    }

    private sealed class SalvageDto
    {
        public int PiecesPerChassis { get; set; }
        public Dictionary<string, int>? ChassisPieces { get; set; }
        public double StrippedCondition { get; set; }
        public List<EntryDto>? ContractReward { get; set; }
        public int? WreckPieces { get; set; }
    }

    private sealed class EntryDto
    {
        public string? Item { get; set; }
        public string? ChassisPiece { get; set; }
        public int Weight { get; set; }
        public List<string?>? Requires { get; set; }
    }
}
