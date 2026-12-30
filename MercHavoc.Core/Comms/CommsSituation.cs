using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>What a comms event finds: the contract, the mission at that moment and what the event is about.</summary>
/// <param name="Contract">The contract played.</param>
/// <param name="Contracts">The contract content, for the factions.</param>
public sealed record CommsSituation(Contract Contract, ContractContent Contracts)
{
    /// <summary>The main unit's name.</summary>
    public string? Unit { get; init; }

    /// <summary>The outfit's name.</summary>
    public string? Outfit { get; init; }

    /// <summary>The word for the standing with the employer.</summary>
    public string? Standing { get; init; }

    /// <summary>The word for the standing with the target; null if it keeps none.</summary>
    public string? TargetStanding { get; init; }

    /// <summary>The main unit's health in percent of full.</summary>
    public int? Hull { get; init; }

    /// <summary>The squadmates alive.</summary>
    public int? Squad { get; init; }

    /// <summary>The whole minutes left of the time limit; null without one.</summary>
    public int? Minutes { get; init; }

    /// <summary>True when the event's objective is a bonus one.</summary>
    public bool? Bonus { get; init; }

    /// <summary>The squad or squad pattern that arrives (<see cref="ForceSpawn.Squad" />).</summary>
    public string? Inbound { get; init; }

    /// <summary>The label of the event's objective.</summary>
    public string? Objective { get; init; }

    /// <summary>The unit name of the squadmate lost, or what the squadmate who answers an order speaks as (<see cref="CommsNames.Speaker" />).</summary>
    public string? Squadmate { get; init; }

    /// <summary>The name of the escorted unit lost or home.</summary>
    public string? Escorted { get; init; }

    /// <summary>The player-facing name of the section lost ("left arm").</summary>
    public string? Section { get; init; }

    /// <summary>The name of the enemy destroyed.</summary>
    public string? Kill { get; init; }

    /// <summary>The values per condition key matched against words: the contract's (<see cref="BriefingCondition.Facts" />) and the mission's.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Facts()
    {
        var facts = BriefingCondition.Facts(Contract, Contracts).ToDictionary(f => f.Key, f => f.Value);
        facts["standing"] = List(Standing);
        facts["targetStanding"] = List(TargetStanding);
        facts["bonus"] = List(Bonus switch { true => "yes", false => "no", null => null });
        facts["inbound"] = List(Inbound);
        return facts;
    }

    /// <summary>The value per condition key matched against numbers; null where there is none.</summary>
    public IReadOnlyDictionary<string, int?> Numbers() => new Dictionary<string, int?>
    {
        [BriefingCondition.DifficultyKey] = Contract.Difficulty, ["hull"] = Hull, ["squad"] = Squad, ["time"] = Minutes
    };

    /// <summary>This situation with <paramref name="value" /> for <paramref name="key" />, for trying lines out; null if there is no such key or value.</summary>
    public CommsSituation? With(string key, string value)
    {
        int? number = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
        var faction = Contracts.Faction(value);
        return key switch
        {
            "employer" => faction == null ? null : this with { Contract = Contract with { EmployerId = faction.Id, EmployerName = faction.Name } },
            "target" => faction == null ? null : this with { Contract = Contract with { TargetId = faction.Id, TargetName = faction.Name } },
            "template" => this with { Contract = Contract with { TemplateId = value } },
            "type" => this with { Contract = Contract with { Type = value } },
            "region" => this with { Contract = Contract with { Region = value } },
            "map" => this with { Contract = Contract with { Map = value } },
            BriefingCondition.DifficultyKey => number is { } difficulty ? this with { Contract = Contract with { Difficulty = difficulty } } : null,
            "unit" => this with { Unit = value },
            "outfit" => this with { Outfit = value },
            "standing" => this with { Standing = value },
            "targetStanding" => this with { TargetStanding = value },
            "hull" => number == null ? null : this with { Hull = number },
            "squad" => number == null ? null : this with { Squad = number },
            "time" => number == null ? null : this with { Minutes = number },
            "bonus" => value is "yes" or "no" ? this with { Bonus = value == "yes" } : null,
            "inbound" => this with { Inbound = value },
            "objective" => this with { Objective = value },
            "squadmate" => this with { Squadmate = value },
            "escorted" => this with { Escorted = value },
            "section" => this with { Section = value },
            "kill" => this with { Kill = value },
            _ => null
        };
    }

    private static IReadOnlyList<string> List(string? value) => value == null ? [] : [value];
}
