using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Bases;

/// <summary>A strike of the base.</summary>
/// <param name="Name">Its name for the player, that of the entry it comes from.</param>
/// <param name="Effect">What it does.</param>
public sealed record FireMission(string Name, FireMissionEffect Effect);

/// <summary>The strikes the outfit's base gives a contract.</summary>
public static class FireMissions
{
    /// <summary>The game's support slots, one for each strike.</summary>
    public const int Slots = 4;

    /// <summary>The strikes for <paramref name="contract" />, each called once: none in a duel, which nothing else enters.</summary>
    public static IReadOnlyList<FireMission> For(OutfitBase outfitBase, Contract contract) =>
        contract.Type == ContractTemplate.DuelType
            ? []
            : outfitBase.Sections.Select(section => outfitBase.EntryIn(section.Id)).OfType<BaseEntry>()
                .SelectMany(entry => entry.Effects.OfType<FireMissionEffect>().Select(effect => new FireMission(entry.Label, effect)))
                .Take(Slots).ToList();
}
