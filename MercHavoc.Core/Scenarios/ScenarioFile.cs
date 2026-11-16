using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Core.Scenarios;

/// <summary>
///     A parsed starting scenario content file: JSON with a <c>schemaVersion</c> and a list of <c>scenarios</c>.
///     Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
public sealed class ScenarioFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>The number of weapon mounts a loadout can address.</summary>
    public const int MaxWeaponMounts = 16;

    private static readonly Regex ValidId = new(@"^[a-z0-9]+(-[a-z0-9]+)*\z");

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
        if (!ValidId.IsMatch(id))
            errors.Add($"{where}: the id must be lowercase letters and digits separated by single '-'");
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
        if (string.IsNullOrWhiteSpace(dto.Chassis))
            errors.Add($"{where}: the chassis is missing");
        if (dto.Condition is not (> 0 and <= 1))
            errors.Add($"{where}: condition must be above 0 and at most 1");

        var weapons = (dto.Weapons ?? []).Select(w => w ?? new WeaponDto()).ToList();
        foreach (var weapon in weapons)
            if (weapon.Mount is < 0 or >= MaxWeaponMounts || string.IsNullOrWhiteSpace(weapon.Item))
                errors.Add($"{where}: each weapon needs an item and a mount from 0 to {MaxWeaponMounts - 1}");
        foreach (var mount in weapons.GroupBy(w => w.Mount).Where(g => g.Count() > 1))
            errors.Add($"{where}: weapon mount {mount.Key} is used more than once");

        var modules = (dto.Modules ?? []).Select(m => m ?? new ModuleDto()).ToList();
        foreach (var module in modules)
            if (module.Mount < 0 || module.Slot < 0 || string.IsNullOrWhiteSpace(module.Item))
                errors.Add($"{where}: each module needs an item, a mount and a slot");

        return new UnitSpec(
            dto.Name ?? "",
            dto.Chassis ?? "",
            dto.Condition,
            weapons.Select(w => new WeaponFit(w.Mount, w.Item ?? "")).ToList(),
            modules.Select(m => new ModuleFit(m.Mount, m.Slot, m.Item ?? "")).ToList());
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
        public string? Chassis { get; set; }
        public double Condition { get; set; } = 1;
        public List<WeaponDto?>? Weapons { get; set; }
        public List<ModuleDto?>? Modules { get; set; }
    }

    private sealed class WeaponDto
    {
        public int Mount { get; set; } = -1;
        public string? Item { get; set; }
    }

    private sealed class ModuleDto
    {
        public int Mount { get; set; } = -1;
        public int Slot { get; set; } = -1;
        public string? Item { get; set; }
    }

    private sealed class GearDto
    {
        public string? Item { get; set; }
        public int Count { get; set; }
    }
}
