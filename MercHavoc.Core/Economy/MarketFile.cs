using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Economy;

/// <summary>
///     A parsed market content file: JSON with a <c>schemaVersion</c>, the Scrip value of each research resource
///     (<c>resourceValues</c>), a price factor per kind of item (<c>kindFactors</c>: vehicle, equipment, module), the
///     rounding step (<c>roundTo</c>), the share of the price the market pays (<c>sellFraction</c>) and fixed
///     <c>prices</c> per item. Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently
///     fall back to a default.
/// </summary>
public sealed class MarketFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private MarketFile(PricingRules? rules, IReadOnlyList<string> errors)
    {
        Rules = rules;
        Errors = errors;
    }

    /// <summary>The pricing rules, or null if the file has problems.</summary>
    public PricingRules? Rules { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a market file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static MarketFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid market file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid market file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported market file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var values = file.ResourceValues ?? new Dictionary<string, int>();
        errors.AddRange(values.Where(value => value.Value < 0).Select(value => $"resourceValues '{value.Key}' can't be negative"));

        var factors = new Dictionary<ContentKind, double>();
        foreach (var factor in file.KindFactors ?? new Dictionary<string, double>())
        {
            if (!Enum.TryParse<ContentKind>(factor.Key, true, out var kind) || !Enum.IsDefined(typeof(ContentKind), kind))
                errors.Add($"kindFactors '{factor.Key}' isn't a kind of item; expected vehicle, equipment or module");
            else if (factor.Value < 0)
                errors.Add($"kindFactors '{factor.Key}' can't be negative");
            else
                factors[kind] = factor.Value;
        }

        if (file.RoundTo < 1)
            errors.Add("roundTo must be at least 1");
        if (file.SellFraction is < 0 or > 1)
            errors.Add("sellFraction must be between 0 and 1");
        var prices = file.Prices ?? new Dictionary<string, int>();
        errors.AddRange(prices.Where(price => price.Value < 0).Select(price => $"prices '{price.Key}' can't be negative"));

        return errors.Count > 0
            ? new MarketFile(null, errors)
            : new MarketFile(new PricingRules(values, factors, file.RoundTo, file.SellFraction, prices), []);
    }

    private static MarketFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public Dictionary<string, int>? ResourceValues { get; set; }
        public Dictionary<string, double>? KindFactors { get; set; }
        public int RoundTo { get; set; }
        public double SellFraction { get; set; }
        public Dictionary<string, int>? Prices { get; set; }
    }
}
