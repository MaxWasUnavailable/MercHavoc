using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Core.Economy;

/// <summary>
///     A parsed economy content file: JSON with a <c>schemaVersion</c>, the <c>monthlyUpkeep</c> rates, the
///     <c>refit</c> rates and the <c>repair</c> rates. Comments are allowed and unknown fields are errors, so a misspelt
///     field doesn't silently fall back to a default.
/// </summary>
public sealed class EconomyFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 2;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private EconomyFile(UpkeepRates? upkeep, RefitRates? refit, RepairRates? repair, IReadOnlyList<string> errors)
    {
        Upkeep = upkeep;
        Refit = refit;
        Repair = repair;
        Errors = errors;
    }

    /// <summary>The upkeep rates, or null if the file has problems.</summary>
    public UpkeepRates? Upkeep { get; }

    /// <summary>The refit rates, or null if the file has problems.</summary>
    public RefitRates? Refit { get; }

    /// <summary>The repair rates, or null if the file has problems.</summary>
    public RepairRates? Repair { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses an economy file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static EconomyFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid economy file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid economy file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported economy file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.MonthlyUpkeep is not { } upkeep)
            return Failed("monthlyUpkeep is missing");
        if (file.Refit is not { } refit)
            return Failed("refit is missing");
        if (file.Repair is not { } repair)
            return Failed("repair is missing");

        var errors = new List<string>();
        if (upkeep.Base < 0)
            errors.Add("monthlyUpkeep.base can't be negative");
        if (upkeep.PerUnit < 0)
            errors.Add("monthlyUpkeep.perUnit can't be negative");
        if (upkeep.PerPilotPoint < 0)
            errors.Add("monthlyUpkeep.perPilotPoint can't be negative");
        var chassis = upkeep.Chassis ?? new Dictionary<string, int>();
        errors.AddRange(chassis.Where(rate => rate.Value < 0).Select(rate => $"monthlyUpkeep.chassis '{rate.Key}' can't be negative"));
        if (refit.Days < 0)
            errors.Add("refit.days can't be negative");
        if (refit.CostPerItem < 0)
            errors.Add("refit.costPerItem can't be negative");
        errors.AddRange(new (string Name, int Value)[]
            {
                ("sectionCost", repair.SectionCost), ("armorCost", repair.ArmorCost), ("damagedSectionDays", repair.DamagedSectionDays),
                ("destroyedSectionDays", repair.DestroyedSectionDays), ("hullCost", repair.HullCost), ("hullDays", repair.HullDays)
            }
            .Where(rate => rate.Value < 0)
            .Select(rate => $"repair.{rate.Name} can't be negative"));
        if (repair.LockedItemShare < 0)
            errors.Add("repair.lockedItemShare can't be negative");

        return errors.Count > 0
            ? new EconomyFile(null, null, null, errors)
            : new EconomyFile(new UpkeepRates(upkeep.Base, upkeep.PerUnit, chassis, upkeep.PerPilotPoint),
                new RefitRates(refit.Days, refit.CostPerItem), new RepairRates(repair.SectionCost, repair.ArmorCost, repair.DamagedSectionDays, repair.DestroyedSectionDays, repair.HullCost, repair.HullDays,
                    repair.LockedItemShare), []);
    }

    private static EconomyFile Failed(string error) => new(null, null, null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public UpkeepDto? MonthlyUpkeep { get; set; }
        public RefitDto? Refit { get; set; }
        public RepairDto? Repair { get; set; }
    }

    private sealed class UpkeepDto
    {
        public int Base { get; set; }
        public int PerUnit { get; set; }
        public int PerPilotPoint { get; set; }
        public Dictionary<string, int>? Chassis { get; set; }
    }

    private sealed class RefitDto
    {
        public int Days { get; set; }
        public int CostPerItem { get; set; }
    }

    private sealed class RepairDto
    {
        public int SectionCost { get; set; }
        public int ArmorCost { get; set; }
        public int DamagedSectionDays { get; set; }
        public int DestroyedSectionDays { get; set; }
        public int HullCost { get; set; }
        public int HullDays { get; set; }
        public double LockedItemShare { get; set; }
    }
}
