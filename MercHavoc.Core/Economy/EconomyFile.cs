using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Economy;

/// <summary>
///     A parsed economy content file: JSON with a <c>schemaVersion</c> and the <c>monthlyUpkeep</c> rates. Comments are
///     allowed and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class EconomyFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private EconomyFile(UpkeepRates? upkeep, IReadOnlyList<string> errors)
    {
        Upkeep = upkeep;
        Errors = errors;
    }

    /// <summary>The upkeep rates, or null if the file has problems.</summary>
    public UpkeepRates? Upkeep { get; }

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

        var errors = new List<string>();
        if (upkeep.Base < 0)
            errors.Add("monthlyUpkeep.base can't be negative");
        if (upkeep.PerUnit < 0)
            errors.Add("monthlyUpkeep.perUnit can't be negative");
        var chassis = upkeep.Chassis ?? new Dictionary<string, int>();
        errors.AddRange(chassis.Where(rate => rate.Value < 0).Select(rate => $"monthlyUpkeep.chassis '{rate.Key}' can't be negative"));

        return errors.Count > 0 ? new EconomyFile(null, errors) : new EconomyFile(new UpkeepRates(upkeep.Base, upkeep.PerUnit, chassis), []);
    }

    private static EconomyFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public UpkeepDto? MonthlyUpkeep { get; set; }
    }

    private sealed class UpkeepDto
    {
        public int Base { get; set; }
        public int PerUnit { get; set; }
        public Dictionary<string, int>? Chassis { get; set; }
    }
}
