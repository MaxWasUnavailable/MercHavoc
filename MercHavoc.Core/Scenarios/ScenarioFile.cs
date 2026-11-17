using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Core.Scenarios;

/// <summary>
///     A parsed starting scenario content file: JSON with a <c>schemaVersion</c> and a list of <c>scenarios</c>. A
///     unit is either a <c>variant</c>, which gives its chassis and loadout, or a <c>chassis</c> with its own loadout;
///     it may list the modded items it needs in <c>requires</c>.
///     Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class ScenarioFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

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
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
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

        var units = (dto.Units ?? []).Select((unit, i) => ToUnit(unit ?? new UnitDto(), where, i, errors)).ToList();
        var gear = (dto.Gear ?? []).Select((stock, i) => ToGear(stock, $"{where}, gear #{i + 1}", errors)).ToList();
        return new StartingScenario(id, dto.Name ?? "", dto.Blurb ?? "", dto.StartingFunds, units, gear);
    }

    private static UnitSpec ToUnit(UnitDto dto, string scenarioWhere, int index, List<string> errors)
    {
        var named = !string.IsNullOrWhiteSpace(dto.Name);
        var where = named ? $"{scenarioWhere}, unit '{dto.Name}'" : $"{scenarioWhere}, unit #{index + 1}";
        if (!named)
            errors.Add($"{where}: the name is missing");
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

    private static GearStock ToGear(GearDto? dto, string where, List<string> errors)
    {
        dto ??= new GearDto();
        if (string.IsNullOrWhiteSpace(dto.Item) || dto.Count < 1)
            errors.Add($"{where}: each entry needs an item and a count of at least 1");
        return new GearStock(dto.Item ?? "", dto.Count);
    }

    // The file's JSON shape. Field names match case-insensitively. An omitted condition means undamaged and an omitted
    // list is empty; the mapping above reports omitted required fields.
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
        public List<UnitDto?>? Units { get; set; }
        public List<GearDto?>? Gear { get; set; }
    }

    private sealed class UnitDto
    {
        public string? Name { get; set; }
        public string? Variant { get; set; }
        public string? Chassis { get; set; }
        public double Condition { get; set; } = 1;
        public List<LoadoutJson.WeaponDto?>? Weapons { get; set; }
        public List<LoadoutJson.ModuleDto?>? Modules { get; set; }
        public List<string?>? Requires { get; set; }
    }

    private sealed class GearDto
    {
        public string? Item { get; set; }
        public int Count { get; set; }
    }
}
