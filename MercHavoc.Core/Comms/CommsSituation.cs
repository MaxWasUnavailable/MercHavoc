using System.Collections.Generic;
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

    /// <summary>The name of the squadmate lost.</summary>
    public string? Squadmate { get; init; }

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

    private static IReadOnlyList<string> List(string? value) => value == null ? [] : [value];
}
