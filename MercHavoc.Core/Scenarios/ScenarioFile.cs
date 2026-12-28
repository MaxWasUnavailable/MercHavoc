using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Units;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Scenarios;

/// <summary>
///     A parsed starting scenario content file: JSON with a <c>schemaVersion</c> and a list of <c>scenarios</c>. A
///     unit is either a <c>variant</c>, which gives its chassis and loadout, or a <c>chassis</c> with its own loadout;
///     it may list the modded items it needs in <c>requires</c>, and may leave out its name when it names a variant. An
///     entry of <c>units</c>, <c>gear</c> or <c>damaged</c> (sections of the base that start damaged, none if left out) is
///     fixed or a pick, <c>{ "pick": n, "from": [ ... ], "repeats": false }</c>, which draws n of its options when an outfit
///     is founded (<see cref="ScenarioPick{T}" />): a unit option is a variant id or a unit; a gear option is an item id or
///     an item with a <c>count</c> (1 when left out); each of these may set a <c>weight</c> (1 when left out). Without
///     repeats a pick needs at least n options. A damaged section is one of <see cref="BaseCatalog.SectionIds" />, named
///     once and never drawn with repeats. An entry of <c>pilots</c> (none if left out) has the levels of a founding pilot's
///     <c>gunnery</c>, <c>piloting</c> and <c>tactics</c>, each 1 when left out. Comments are allowed and unknown fields are
///     errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class ScenarioFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializer Serializer =
        JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });

    private static readonly JsonLoadSettings IgnoreComments = new() { CommentHandling = CommentHandling.Ignore };

    // Stands in for a unit whose JSON can't be read, which is already an error.
    private static readonly UnitSpec Unreadable = new("", "", 1, [], []);

    private ScenarioFile(IReadOnlyList<StartingScenario> scenarios, IReadOnlyList<string> errors)
    {
        Scenarios = scenarios;
        Errors = errors;
    }

    /// <summary>The well-formed scenarios, in file order.</summary>
    public IReadOnlyList<StartingScenario> Scenarios { get; }

    /// <summary>Problems found in the file; a scenario with problems is left out of <see cref="Scenarios" />.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a scenario file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static ScenarioFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JToken.Parse(json, IgnoreComments).ToObject<FileDto>(Serializer);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid scenario file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid scenario file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported scenario file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var scenarios = new List<StartingScenario>();
        var ids = new HashSet<string>();
        foreach (var (dto, index) in (file.Scenarios ?? []).Select((dto, index) => (dto, index)))
        {
            var scenarioErrors = new List<string>();
            var scenario = ToScenario(dto, index, scenarioErrors);
            if (scenario != null && !ids.Add(scenario.Id))
                scenarioErrors.Add($"Scenario '{scenario.Id}': the id is used more than once");

            errors.AddRange(scenarioErrors);
            if (scenario != null && scenarioErrors.Count == 0)
                scenarios.Add(scenario);
        }

        if (scenarios.Count == 0 && errors.Count == 0)
            errors.Add("The scenario file has no scenarios");
        return new ScenarioFile(scenarios, errors);
    }

    private static ScenarioFile Failed(string error) => new([], [error]);

    private static StartingScenario? ToScenario(ScenarioDto? dto, int index, List<string> errors)
    {
        if (dto == null)
        {
            errors.Add($"Scenario #{index + 1} is empty");
            return null;
        }

        var id = dto.Id ?? "";
        var where = $"Scenario '{(id == "" ? $"#{index + 1}" : id)}'";
        if (!ContentId.IsValid(id))
            errors.Add($"{where}: {ContentId.Rule}");
        if (string.IsNullOrWhiteSpace(dto.Name))
            errors.Add($"{where}: the name is missing");
        if (dto.StartingFunds < 0)
            errors.Add($"{where}: startingFunds can't be negative");
        if (dto.Units == null || dto.Units.Count == 0)
            errors.Add($"{where}: there are no units");

        var units = (dto.Units ?? []).Select((entry, i) => IsPick(entry)
                ? ToPick(entry!, $"{where}, unit pick #{i + 1}", errors, ToUnitOption)
                : ScenarioPick<UnitSpec>.Fixed(ToFixedUnit(entry, where, i, errors)))
            .ToList();
        var gear = (dto.Gear ?? []).Select((entry, i) => IsPick(entry)
                ? ToPick(entry!, $"{where}, gear pick #{i + 1}", errors, ToGearOption)
                : ScenarioPick<GearStock>.Fixed(ToFixedGear(entry, $"{where}, gear #{i + 1}", errors)))
            .ToList();
        return new StartingScenario(id, dto.Name ?? "", dto.Blurb ?? "", dto.StartingFunds, units, gear, ToDamaged(dto.Damaged ?? [], where, errors),
            (dto.Pilots ?? []).Select((pilot, i) => ToPilot(pilot ?? new PilotDto(), $"{where}, pilot #{i + 1}", errors)).ToList());
    }

    private static PilotSkills ToPilot(PilotDto dto, string where, List<string> errors)
    {
        if (new[] { dto.Gunnery, dto.Piloting, dto.Tactics }.All(PilotSkills.IsLevel))
            return new PilotSkills(dto.Gunnery, dto.Piloting, dto.Tactics);
        errors.Add($"{where}: gunnery, piloting and tactics must be from {PilotSkills.MinLevel} to {PilotSkills.MaxLevel}");
        return PilotSkills.Lowest;
    }

    // Each section can be damaged once, so none is named by two entries and no pick repeats.
    private static IReadOnlyList<ScenarioPick<string>> ToDamaged(IReadOnlyList<JToken?> entries, string where, List<string> errors)
    {
        var damaged = entries.Select((entry, i) => IsPick(entry)
                ? ToPick(entry!, $"{where}, damaged pick #{i + 1}", errors,
                    (option, pick, j, problems) => new PickOption<string>(ToSection(option, $"{pick}, option #{j + 1}", problems)))
                : ScenarioPick<string>.Fixed(ToSection(entry, $"{where}, damaged #{i + 1}", errors)))
            .ToList();
        foreach (var i in Enumerable.Range(0, damaged.Count).Where(i => damaged[i].Repeats))
            errors.Add($"{where}, damaged pick #{i + 1}: a section can't be drawn twice; leave out repeats");
        foreach (var twice in damaged.SelectMany(entry => entry.Options).GroupBy(option => option.Value).Where(group => group.Count() > 1))
            errors.Add($"{where}: the damaged section '{twice.Key}' is named twice");
        return damaged;
    }

    private static string ToSection(JToken? entry, string where, List<string> errors)
    {
        var id = (entry?.Type == JTokenType.String ? entry.Value<string>() : entry?.ToString(Formatting.None)) ?? "";
        if (!BaseCatalog.SectionIds.Contains(id))
            errors.Add($"{where}: there is no section '{id}'; expected one of {string.Join(", ", BaseCatalog.SectionIds)}");
        return id;
    }

    private static bool IsPick(JToken? entry) =>
        entry is JObject entryObject && entryObject.Properties().Any(p => string.Equals(p.Name, "pick", StringComparison.OrdinalIgnoreCase));

    private static ScenarioPick<T> ToPick<T>(JToken entry, string where, List<string> errors,
        Func<JToken?, string, int, List<string>, PickOption<T>> toOption)
    {
        if (ToObject<PickDto>(entry, where, errors) is not { } dto)
            return new ScenarioPick<T>(1, []);

        var from = dto.From ?? [];
        if (dto.Pick < 1)
            errors.Add($"{where}: pick must be at least 1");
        if (from.Count == 0)
            errors.Add($"{where}: from has no options");
        else if (!dto.Repeats && from.Count < dto.Pick)
            errors.Add($"{where}: drawing {dto.Pick} without repeats needs at least {dto.Pick} options; from has {from.Count}");

        var options = from.Select((option, i) => toOption(option, where, i, errors)).ToList();
        foreach (var i in Enumerable.Range(0, options.Count).Where(i => options[i].Weight < 1))
            errors.Add($"{where}, option #{i + 1}: weight must be at least 1");
        return new ScenarioPick<T>(dto.Pick, options, dto.Repeats);
    }

    private static UnitSpec ToFixedUnit(JToken? entry, string scenarioWhere, int index, List<string> errors)
    {
        var dto = IsAbsent(entry) ? new UnitDto() : ToObject<UnitDto>(entry!, $"{scenarioWhere}, unit #{index + 1}", errors);
        if (dto == null)
            return Unreadable;

        var where = !string.IsNullOrWhiteSpace(dto.Name) ? $"{scenarioWhere}, unit '{dto.Name}'" : $"{scenarioWhere}, unit #{index + 1}";
        return ToUnit(dto, where, errors);
    }

    // A unit option is a variant id, or a unit that may leave out its name when it names a variant.
    private static PickOption<UnitSpec> ToUnitOption(JToken? option, string pickWhere, int index, List<string> errors)
    {
        if (option?.Type == JTokenType.String)
        {
            var variant = option.Value<string>() ?? "";
            if (string.IsNullOrWhiteSpace(variant))
                errors.Add($"{pickWhere}, option #{index + 1}: the variant is blank");
            return new PickOption<UnitSpec>(new UnitSpec("", "", 1, [], [], variant));
        }

        if (option is not JObject)
            errors.Add($"{pickWhere}, option #{index + 1}: expected a variant id or a unit");
        if (option is not JObject || ToObject<UnitOptionDto>(option, $"{pickWhere}, option #{index + 1}", errors) is not { } dto)
            return new PickOption<UnitSpec>(Unreadable);

        var where = !string.IsNullOrWhiteSpace(dto.Name) ? $"{pickWhere}, option '{dto.Name}'" : $"{pickWhere}, option #{index + 1}";
        return new PickOption<UnitSpec>(ToUnit(dto, where, errors), dto.Weight);
    }

    // A unit may leave out its name when it names a variant; it is then named after the variant.
    private static UnitSpec ToUnit(UnitDto dto, string where, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) && dto.Variant == null)
            errors.Add($"{where}: the name is missing; only a unit of a variant may leave it out");
        if (dto.Variant != null && string.IsNullOrWhiteSpace(dto.Variant))
            errors.Add($"{where}: the variant is blank; leave it out instead");
        if (dto.Variant == null && string.IsNullOrWhiteSpace(dto.Chassis))
            errors.Add($"{where}: the chassis is missing");
        if (dto.Variant != null && LoadoutJson.Any(dto.Weapons, dto.Modules))
            errors.Add($"{where}: a unit of a variant takes its loadout from the variant; leave out weapons and modules");
        if (dto.Condition is not (> 0 and <= 1))
            errors.Add($"{where}: condition must be above 0 and at most 1");

        errors.AddRange(ModRequirement.Problems(dto.Requires, where, dto.Chassis));
        var (loadout, _) = LoadoutJson.ToLoadout(dto.Weapons, dto.Modules, where, errors);
        return new UnitSpec(dto.Name ?? "", dto.Chassis ?? "", dto.Condition, loadout.Weapons, loadout.Modules, dto.Variant,
            Requires: (dto.Requires ?? []).Select(r => r ?? "").ToList());
    }

    private static GearStock ToFixedGear(JToken? entry, string where, List<string> errors)
    {
        var dto = IsAbsent(entry) ? new GearDto() : ToObject<GearDto>(entry!, where, errors);
        if (dto != null && (string.IsNullOrWhiteSpace(dto.Item) || dto.Count < 1))
            errors.Add($"{where}: each entry needs an item and a count of at least 1");
        return new GearStock(dto?.Item ?? "", dto?.Count ?? 0);
    }

    // A gear option is an item id, or an item with a count.
    private static PickOption<GearStock> ToGearOption(JToken? option, string pickWhere, int index, List<string> errors)
    {
        var where = $"{pickWhere}, option #{index + 1}";
        if (option?.Type == JTokenType.String)
        {
            var item = option.Value<string>() ?? "";
            if (string.IsNullOrWhiteSpace(item))
                errors.Add($"{where}: the item is blank");
            return new PickOption<GearStock>(new GearStock(item, 1));
        }

        var dto = option is JObject ? ToObject<GearOptionDto>(option, where, errors) : null;
        if (option is not JObject)
            errors.Add($"{where}: expected an item id or an item with a count");
        else if (dto != null && (string.IsNullOrWhiteSpace(dto.Item) || dto.Count < 1))
            errors.Add($"{where}: an option needs an item and a count of at least 1");
        dto ??= new GearOptionDto();
        return new PickOption<GearStock>(new GearStock(dto.Item ?? "", dto.Count), dto.Weight);
    }

    private static bool IsAbsent(JToken? token) => token == null || token.Type == JTokenType.Null;

    private static T? ToObject<T>(JToken token, string where, List<string> errors) where T : class
    {
        try
        {
            return token.ToObject<T>(Serializer);
        }
        catch (JsonException e)
        {
            errors.Add($"{where}: {e.Message}");
            return null;
        }
    }

    // The file's JSON shape. Field names match case-insensitively. An omitted condition means undamaged and an omitted
    // list is empty; the mapping above reports omitted required fields. Unit and gear entries are read one by one, so
    // each can be fixed or a pick.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<ScenarioDto?>? Scenarios { get; set; }
    }

    private sealed class ScenarioDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Blurb { get; set; }
        public int StartingFunds { get; set; }
        public List<JToken?>? Units { get; set; }
        public List<JToken?>? Gear { get; set; }
        public List<JToken?>? Damaged { get; set; }
        public List<PilotDto?>? Pilots { get; set; }
    }

    private sealed class PilotDto
    {
        public int Gunnery { get; set; } = PilotSkills.MinLevel;
        public int Piloting { get; set; } = PilotSkills.MinLevel;
        public int Tactics { get; set; } = PilotSkills.MinLevel;
    }

    private class UnitDto
    {
        public string? Name { get; set; }
        public string? Variant { get; set; }
        public string? Chassis { get; set; }
        public double Condition { get; set; } = 1;
        public List<LoadoutJson.WeaponDto?>? Weapons { get; set; }
        public List<LoadoutJson.ModuleDto?>? Modules { get; set; }
        public List<string?>? Requires { get; set; }
    }

    private sealed class UnitOptionDto : UnitDto
    {
        public int Weight { get; set; } = 1;
    }

    private sealed class GearDto
    {
        public string? Item { get; set; }
        public int Count { get; set; }
    }

    private sealed class GearOptionDto
    {
        public string? Item { get; set; }
        public int Count { get; set; } = 1;
        public int Weight { get; set; } = 1;
    }

    private sealed class PickDto
    {
        public int Pick { get; set; }
        public List<JToken?>? From { get; set; }
        public bool Repeats { get; set; }
    }
}
