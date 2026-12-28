using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Forces;
using MercHavoc.Tests.Reputations;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Comms;

/// <summary>
///     Shared comms settings over the contracts of <see cref="ContractFixtures.WithRaiders" />, whose raiders are "the
///     raiders" for short. Every event is certain, has no wait and no urgency, and goes stale after a minute.
/// </summary>
internal static class CommsFixtures
{
    public static readonly ContractContent Contracts = ContractFixtures.Parse(ContractFixtures.WithRaiders,
        FactionFixtures.HumanFactions(json => json.Replace("\"name\": \"Scrap raiders\"", "\"name\": \"Scrap raiders\", \"short\": \"the raiders\""))).Content!;

    public static readonly CommsVocabulary Vocabulary = new(Contracts, ReputationFixtures.Rules.Standing,
        ForceRecipeFixtures.Content(), null, [new string('x', 20)]);

    private static readonly IReadOnlyDictionary<string, string> Thresholds = new Dictionary<string, string>(
        CommsEvent.All.Where(e => e.IsAnswer).ToDictionary(e => e.Name, _ => "\"apartSeconds\": 12"))
    {
        ["quiet"] = "\"afterSeconds\": 75", ["first-contact"] = "\"distance\": 80", ["hull-low"] = "\"below\": 50",
        ["hull-critical"] = "\"below\": 20", ["time-short"] = "\"seconds\": 120"
    };

    public static readonly string Settings = $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "speakers": {
            "ops": { "name": "<Base> Ops", "color": "#102030" },
            "bay": { "name": "<Base> Bay", "color": "#203040" },
            "squad": { "name": "<Squad> {squadmate}", "color": "#304050" },
            "client": { "name": "{employer}", "color": "#2A2A2A" }
          },
          "contacts": { "militia": { "name": "<Militia> Sgt.", "color": "#243A1C" } },
          "events": {
            {{string.Join(",\n    ", CommsEvent.All.Select(e => $"\"{e.Name}\": {Rules(e.Name)}"))}}
          }
        }
        """;

    private static string Rules(string name, string rules = "\"staleSeconds\": 60") =>
        Thresholds.TryGetValue(name, out var threshold) ? $"{{ {rules}, {threshold} }}" : $"{{ {rules} }}";

    /// <summary><paramref name="settings" /> with <paramref name="rules" />, in JSON and without its threshold, for <paramref name="event" />.</summary>
    public static string With(string settings, CommsEvent @event, string rules) =>
        settings.Replace($"\"{@event.Name}\": {Rules(@event.Name)}", $"\"{@event.Name}\": {Rules(@event.Name, rules)}");

    /// <summary><paramref name="contract" />, or <see cref="Contract" />, with a main unit and an outfit.</summary>
    public static CommsSituation Situation(Contract? contract = null) => new(contract ?? Contract, Contracts) { Unit = "Creaker", Outfit = "Dust Dogs" };

    /// <summary>A contract of the militia against the raiders.</summary>
    public static Contract Contract => ContractFixtures.Contract() with { TargetId = "raiders", TargetName = "Scrap raiders" };

    public static CommsFile Parse(string text, string? settings = null) => Parse([("fight.md", text)], settings);

    public static CommsFile Parse(IEnumerable<(string Name, string Text)> files, string? settings = null) =>
        CommsFile.Parse(files, settings ?? Settings, Vocabulary);

    /// <summary>The content of <paramref name="text" />, which has no problems.</summary>
    public static CommsContent Content(string text, string? settings = null)
    {
        var file = Parse(text, settings);
        return file.Errors.Count == 0 ? file.Content! : throw new InvalidOperationException(string.Join("\n", file.Errors));
    }

    /// <summary>The shipped comms files, read against <paramref name="contracts" /> or the shipped ones.</summary>
    public static CommsFile Shipped(ContractContent? contracts = null)
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Content");
        contracts ??= ContractFixtures.Shipped().Content!;
        var forces = ForceFile.Parse(File.ReadAllText(Path.Combine(folder, "forces.json")), contracts).Content!;
        var vocabulary = new CommsVocabulary(contracts, ReputationFixtures.Shipped().Rules!.Standing, ForceRecipeFixtures.Shipped(contracts).Content!, forces,
            VariantFixtures.ShippedBook().All.Select(v => v.ShortName).ToList());
        var files = Directory.GetFiles(Path.Combine(folder, "comms"), "*.md").OrderBy(p => p).Select(p => (Path.GetFileName(p), File.ReadAllText(p)));
        return CommsFile.Parse(files, File.ReadAllText(Path.Combine(folder, "comms", "comms.json")), vocabulary);
    }
}
