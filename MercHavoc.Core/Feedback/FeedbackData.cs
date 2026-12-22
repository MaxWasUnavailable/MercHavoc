using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Feedback;

/// <summary>
///     The JSON block of a <see cref="FeedbackReport" />: the build, the installed mods and the running outfit as data, with a
///     schema version. One line per property of the outfit, and one per element of a list.
/// </summary>
internal sealed class FeedbackData
{
    /// <summary>The version of the block's form.</summary>
    public const int SchemaVersion = 2;

    private readonly FeedbackInput _input;
    private readonly ReportText _text;

    private FeedbackData(FeedbackInput input, ReportText text)
    {
        _input = input;
        _text = text;
    }

    /// <summary>The block of <paramref name="input" />, its text made fit by <paramref name="text" />.</summary>
    public static string Write(FeedbackInput input, ReportText text) => Lines(new FeedbackData(input, text).Root());

    /// <summary>Where <paramref name="objective" /> stands in the mission, or null when the scene doesn't have it.</summary>
    public static ObjectiveProgress? Progress(MissionSnapshot snapshot, ContractObjective objective) =>
        snapshot.Objectives.FirstOrDefault(status => status.Id == objective.Id)?.Progress;

    /// <summary>The objectives of <paramref name="contract" /> the player knows of: hidden ones once they have started in the mission.</summary>
    public static IEnumerable<ContractObjective> Known(Contract contract, MissionSnapshot? snapshot) =>
        contract.Objectives.Where(o => !o.Hidden || (snapshot != null && Progress(snapshot, o) is not (null or ObjectiveProgress.Inactive)));

    /// <summary>BepInEx's message <paramref name="problem" /> about <paramref name="plugin" />, without the plugin's name and version.</summary>
    public static string Problem(ReportedPlugin plugin, string problem) => problem.Replace($"[{plugin.Name} {plugin.Version}] ", "");

    private JObject Root()
    {
        var build = _input.Build;
        var root = new JObject
        {
            ["schemaVersion"] = SchemaVersion,
            ["category"] = _input.Category.ToString(),
            ["written"] = _input.Written.ToString("s", CultureInfo.InvariantCulture),
            ["mod"] = _text.Clean(build.Mod),
            ["game"] = _text.Clean(build.Game),
            ["gameBuild"] = _text.Clean(build.GameBuild),
            ["features"] = build.Features,
            ["disabledFeatures"] = List(build.Disabled, f => new JObject { ["name"] = _text.Clean(f.Name), ["missing"] = List(f.Missing, m => _text.Clean(m)) })
        };
        if (build.Plugins is { } plugins)
            root["mods"] = List(plugins, Plugin);
        if (_input.Outfit is not { } outfit)
            return root;

        root["outfit"] = Outfit(outfit);
        root["ledger"] = List(LedgerTotals.Of(outfit.Company.Ledger), t => new JObject { ["kind"] = t.Kind.ToString(), ["count"] = t.Count, ["amount"] = t.Amount });
        root["units"] = List(outfit.Company.Units, unit => Unit(outfit.Company, unit));
        root["stock"] = List(outfit.Company.Stock.Items, item => Item(item.Item, item.Count));
        root["pieces"] = List(outfit.Company.ChassisPieces.Items, p => Item(p.Piece.Chassis, p.Count, p.Piece.Variant));
        if (outfit.Contracts is { } book)
        {
            root["reputation"] = new JObject { ["notoriety"] = book.Reputation.Notoriety, ["ceiling"] = book.Reputation.Ceiling };
            root["standings"] = List(book.Reputation.Standings.OrderBy(s => s.Key, StringComparer.Ordinal),
                s => new JObject { ["faction"] = _text.Clean(s.Key), ["standing"] = s.Value });
            root["boardSeed"] = Seed(book.Seed);
            if (book.History.LastOrDefault() is { } last)
                root["lastContract"] = LastContract(last);
            if (outfit.Company.Debrief is { } debrief && debrief.ContractId == book.History.LastOrDefault()?.ContractId)
                root["lastDebrief"] = new JObject
                {
                    ["units"] = List(debrief.Units, fate => new JObject
                    {
                        ["id"] = fate.UnitId, ["fate"] = fate.Fate.ToString(), ["lost"] = List(fate.ItemsLost, i => _text.Clean(i)), ["kept"] = List(fate.ItemsKept, i => _text.Clean(i))
                    }),
                    ["kills"] = List(debrief.Kills, kill => _text.Clean(kill)),
                    ["picks"] = debrief.Picks,
                    ["pool"] = debrief.SalvagePool.Count,
                    ["claimed"] = debrief.Claimed.Count,
                    ["closed"] = debrief.Closed
                };
        }

        if ((outfit.Mission?.Contract ?? outfit.Contracts?.Accepted) is { } contract)
        {
            root["contract"] = Contract(contract);
            root["objectives"] = List(Known(contract, outfit.Mission?.Snapshot), objective => new JObject
            {
                ["id"] = _text.Clean(objective.Id),
                ["label"] = _text.Clean(objective.Label),
                ["kind"] = objective.Spec?.Kind.ToString(),
                ["required"] = objective.Required,
                ["progress"] = outfit.Mission?.Snapshot is { } snapshot ? Progress(snapshot, objective)?.ToString() : null
            });
        }

        if (outfit.Mission is { } mission)
            root["mission"] = Mission(mission);
        return root;
    }

    private JObject Plugin(ReportedPlugin plugin) => new()
    {
        ["id"] = plugin.Id == null ? null : _text.Clean(plugin.Id),
        ["name"] = _text.Clean(plugin.Name),
        ["version"] = _text.Clean(plugin.Version),
        ["loaded"] = plugin.Loaded,
        ["problems"] = List(plugin.Problems, problem => _text.Clean(Problem(plugin, problem)))
    };

    private JObject Outfit(FeedbackOutfit outfit)
    {
        var company = outfit.Company;
        var units = UnitCount.Of(company);
        var json = new JObject
        {
            ["name"] = ReportText.Name(outfit.Name),
            ["scenario"] = _text.Clean(company.ScenarioId),
            ["foundingSeed"] = Seed(company.FoundingSeed),
            ["day"] = company.Date.Day,
            ["funds"] = company.Funds,
            ["end"] = company.End?.Reason.ToString(),
            ["unitsOwned"] = units.Owned,
            ["unitsLost"] = units.Lost,
            ["unitsSold"] = units.Sold
        };
        if (outfit.Contracts is not { } book)
            return json;
        var contracts = ContractCount.Of(book);
        json["contractsSettled"] = contracts.Settled;
        json["contractsCompleted"] = contracts.Completed;
        json["contractsFailed"] = contracts.Failed;
        json["contractsAbandoned"] = contracts.Abandoned;
        return json;
    }

    private JObject Unit(Company company, UnitInstance unit)
    {
        var state = company.StateOf(unit);
        return new JObject
        {
            ["id"] = unit.Id,
            ["name"] = ReportText.Name(unit.Name),
            ["chassis"] = _text.Clean(unit.Chassis),
            ["chassisName"] = ItemName(unit.Chassis),
            ["variant"] = unit.Variant == null ? null : _text.Clean(unit.Variant),
            ["condition"] = Rounded(unit.Condition),
            ["state"] = state.Readiness.ToString(),
            ["inWorkUntil"] = state.Job?.Completes.Day,
            ["sections"] = List(unit.Sections, s => new JObject { ["section"] = _text.Clean(s.Section), ["structure"] = Rounded(s.Structure), ["armor"] = Rounded(s.Armor) }),
            ["weapons"] = List(unit.Loadout.Weapons, w => Fit(w.Mount, w.Item)),
            ["modules"] = List(unit.Loadout.Modules, m =>
            {
                var fit = Fit(m.Mount, m.Item);
                fit["slot"] = m.Slot;
                return fit;
            })
        };
    }

    private JObject Fit(int mount, string item) => new() { ["mount"] = mount, ["item"] = _text.Clean(item), ["name"] = ItemName(item) };

    private JObject Item(string item, int count, string? variant = null)
    {
        var json = new JObject { ["item"] = _text.Clean(item), ["name"] = ItemName(item), ["count"] = count };
        if (variant != null)
            json["variant"] = _text.Clean(variant);
        return json;
    }

    private JObject LastContract(ContractRecord record) => new()
    {
        ["id"] = _text.Clean(record.ContractId),
        ["name"] = _text.Clean(record.Name),
        ["employer"] = _text.Clean(record.EmployerId),
        ["ending"] = record.Ending.ToString(),
        ["day"] = record.Date.Day,
        ["days"] = record.Days,
        ["pay"] = record.Pay,
        ["bonus"] = record.Bonus,
        ["standing"] = record.StandingChange,
        ["notoriety"] = record.NotorietyChange,
        ["opposition"] = record.Opposition is { } opposition ? new JObject { ["faction"] = _text.Clean(opposition.FactionId), ["change"] = opposition.Change } : null
    };

    private JObject Contract(Contract contract) => new()
    {
        ["id"] = _text.Clean(contract.Id),
        ["template"] = _text.Clean(contract.TemplateId),
        ["type"] = contract.Type == null ? null : _text.Clean(contract.Type),
        ["employer"] = _text.Clean(contract.EmployerId),
        ["target"] = _text.Clean(contract.TargetId),
        ["mission"] = _text.Clean(contract.Mission),
        ["turned"] = contract.Turned,
        ["difficulty"] = contract.Difficulty,
        ["timeLimit"] = contract.TimeLimitSeconds,
        ["days"] = contract.Days,
        ["pay"] = contract.Pay,
        ["bonusPerObjective"] = contract.BonusPerObjective,
        ["payPerPiece"] = contract.PayPerPiece,
        ["salvageShare"] = contract.SalvageSharePercent,
        ["maxSquadmates"] = contract.MaxSquadmates,
        ["twist"] = contract.Twist is { } twist ? _text.Clean(twist.Id) : null,
        ["hostility"] = contract.Hostility.ToString(),
        ["force"] = contract.Force is { } force ? _text.Clean(force.Id) : null,
        ["recipe"] = contract.Force?.Origin is { } origin ? _text.Clean(origin.Recipe) : null
    };

    private JObject Mission(FeedbackMission mission)
    {
        var json = new JObject
        {
            ["ending"] = mission.Ending?.ToString(),
            ["secondsLeft"] = mission.SecondsLeft is { } left ? Rounded(left) : null,
            ["kills"] = mission.Kills,
            ["mainUnit"] = mission.MainUnitId,
            ["squadmates"] = List(mission.Squadmates, id => id),
            ["arriving"] = mission.Arriving == null ? null : List(mission.Arriving, name => _text.Clean(name))
        };
        if (mission.Snapshot is not { } snapshot)
            return json;
        json["seconds"] = Rounded(snapshot.Time);
        json["group"] = snapshot.Group;
        json["extraction"] = snapshot.ExtractionAvailable;
        json["enemies"] = snapshot.Enemies;
        json["forceFielded"] = snapshot.ForceFielded;
        json["forceDestroyed"] = snapshot.ForceDestroyed;
        json["forceLiving"] = snapshot.ForceLiving;
        json["health"] = snapshot.HealthPercent is { } health ? Rounded(health) : null;
        json["squadmatesAlive"] = snapshot.SquadmatesAlive;
        json["squadmatesLost"] = snapshot.SquadmatesLost;
        return json;
    }

    private string ItemName(string item) => _text.Clean(_input.Names(item));

    private static double Rounded(double value) => Math.Round(value, 3);

    // As text: not every JSON reader keeps 64-bit numbers.
    private static string Seed(long seed) => seed.ToString(CultureInfo.InvariantCulture);

    private static JArray List<T>(IEnumerable<T> values, Func<T, JToken?> json) => new(values.Select(json));

    private static string Lines(JObject root) =>
        "{\n" + string.Join(",\n", root.Properties().Select(p => $"  {JsonConvert.ToString(p.Name)}: {Value(p.Value)}")) + "\n}";

    private static string Value(JToken value) =>
        value is JArray { Count: > 0 } list && list.All(element => element is JObject)
            ? "[\n" + string.Join(",\n", list.Select(element => $"    {element.ToString(Formatting.None)}")) + "\n  ]"
            : value.ToString(Formatting.None);
}
