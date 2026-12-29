using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Reputations;

/// <summary>A change in standing with a contract's opposing faction.</summary>
/// <param name="FactionId">The faction's content id.</param>
/// <param name="Name">The faction's name.</param>
/// <param name="Change">The change.</param>
public sealed record OppositionChange(string FactionId, string Name, int Change);

/// <summary>What a settled contract changes about the outfit's reputation.</summary>
/// <param name="Standing">The change in standing with the employer.</param>
/// <param name="Notoriety">The change in notoriety.</param>
/// <param name="Opposition">The change in standing with the opposing faction, or null for none.</param>
public sealed record ReputationChange(int Standing, int Notoriety, OppositionChange? Opposition);

/// <summary>
///     An outfit's reputation by the <see cref="ReputationRules" />: its notoriety, which caps the difficulty it is
///     offered, and its standing per faction, capped either way. Every query answers for any faction.
/// </summary>
public sealed class Reputation
{
    private readonly Dictionary<string, int> _standings;

    /// <summary>Restores a reputation from its parts; scores out of range are brought into it.</summary>
    /// <param name="rules">The reputation content.</param>
    /// <param name="notoriety">The outfit's notoriety.</param>
    /// <param name="standings">Standing per faction id.</param>
    /// <param name="recovered">The day up to which standing has recovered.</param>
    public Reputation(ReputationRules rules, int notoriety, IReadOnlyDictionary<string, int> standings, CalendarDate recovered)
    {
        Rules = rules;
        Notoriety = ClampNotoriety(notoriety);
        _standings = standings.ToDictionary(pair => pair.Key, pair => ClampStanding(pair.Value));
        Recovered = recovered;
    }

    /// <summary>The reputation content.</summary>
    public ReputationRules Rules { get; }

    /// <summary>The outfit's notoriety, from 0.</summary>
    public int Notoriety { get; private set; }

    /// <summary>Standing per faction id; a faction not listed has 0.</summary>
    public IReadOnlyDictionary<string, int> Standings => _standings;

    /// <summary>The day up to which standing has recovered (<see cref="Recover" />).</summary>
    public CalendarDate Recovered { get; private set; }

    /// <summary>The highest difficulty the outfit is offered.</summary>
    public int Ceiling => Rules.Notoriety.CeilingAt(Notoriety);

    /// <summary>The reputation of a new outfit.</summary>
    public static Reputation New(ReputationRules rules) => new(rules, 0, new Dictionary<string, int>(), CalendarDate.First);

    /// <summary>The outfit's standing with <paramref name="factionId" />.</summary>
    public int StandingWith(string factionId) => _standings.TryGetValue(factionId, out var standing) ? standing : 0;

    /// <summary>The band of the outfit's standing with <paramref name="factionId" />.</summary>
    public StandingBand BandWith(string factionId) => Rules.Standing.BandAt(StandingWith(factionId));

    /// <summary>
    ///     What <paramref name="factionId" /> sends on top of its force as the opposing force; nothing when it keeps no
    ///     standing as one.
    /// </summary>
    public Hostility HostilityOf(string factionId) => Rules.Faction(factionId)?.Opposition == null ? Hostility.None : BandWith(factionId).Hostility;

    /// <summary>True when the market stock that belongs to <paramref name="factionId" /> is shown to the outfit, open or locked.</summary>
    public bool SeesMarketStock(string factionId) => StandingWith(factionId) >= Rules.Standing.MarketPreview;

    /// <summary>True when the market stock that belongs to <paramref name="factionId" /> is open to the outfit.</summary>
    public bool HasMarketAccess(string factionId) => StandingWith(factionId) >= Rules.Standing.MarketAccess;

    /// <summary>The stakes of <paramref name="contract" /> when posted now, as the board's easy contract if <paramref name="easy" />.</summary>
    public ContractStakes StakesOf(Contract contract, bool easy = false)
    {
        var employment = Rules.Faction(contract.EmployerId)?.Employment;
        var opposition = Rules.Faction(contract.TargetId)?.Opposition;
        var notoriety = easy ? Rules.EasySlot.Notoriety : Rules.Notoriety.StakesOf(contract.Difficulty, Ceiling);
        var gain = Math.Min(employment?.StandingGain ?? 0, easy ? Rules.EasySlot.MaxStandingGain : int.MaxValue);
        return new ContractStakes(
            gain, employment == null ? 0 : Rules.Standing.FailureLoss(gain, contract.Type),
            notoriety.Completed, notoriety.Failed,
            opposition?.StandingLoss ?? 0, opposition?.FailedStandingLoss ?? 0);
    }

    /// <summary>What settling <paramref name="contract" /> would change by its stakes, within the scores' range. Nothing changes.</summary>
    public ReputationChange Preview(Contract contract, bool completed)
    {
        var stakes = contract.Stakes;
        var opposition = StandingChange(contract.TargetId, -(completed ? stakes.OppositionLoss : stakes.FailedOppositionLoss));
        return new ReputationChange(
            StandingChange(contract.EmployerId, completed ? stakes.StandingGain : -stakes.StandingLoss),
            ClampNotoriety(Notoriety + (completed ? stakes.NotorietyGain : -stakes.NotorietyLoss)) - Notoriety,
            opposition == 0 ? null : new OppositionChange(contract.TargetId, contract.TargetName, opposition));
    }

    /// <summary>Settles <paramref name="contract" />: changes the scores by its <see cref="Preview" />, and returns it.</summary>
    public ReputationChange Settle(Contract contract, bool completed)
    {
        var change = Preview(contract, completed);
        Notoriety += change.Notoriety;
        _standings[contract.EmployerId] = StandingWith(contract.EmployerId) + change.Standing;
        if (change.Opposition is { } opposition)
            _standings[opposition.FactionId] = StandingWith(opposition.FactionId) + opposition.Change;
        return change;
    }

    /// <summary>
    ///     Lets standing recover up to <paramref name="today" />: with a faction that has recovery days, a standing below 0
    ///     rises by 1 each time as many calendar days have passed, counted from the founding day. Returns true if any
    ///     standing changed.
    /// </summary>
    public bool Recover(CalendarDate today)
    {
        if (today.Day <= Recovered.Day)
            return false;

        var changed = false;
        foreach (var faction in Rules.Factions)
        {
            if (faction.Opposition?.RecoveryDays is not { } days || StandingWith(faction.Id) >= 0)
                continue;
            var steps = (today.Day - 1) / days - (Recovered.Day - 1) / days;
            if (steps == 0)
                continue;
            _standings[faction.Id] = Math.Min(0, StandingWith(faction.Id) + steps);
            changed = true;
        }

        Recovered = today;
        return changed;
    }

    /// <summary>Sets the notoriety, within its range, for testing.</summary>
    public void SetNotoriety(int notoriety) => Notoriety = ClampNotoriety(notoriety);

    /// <summary>Sets the standing with <paramref name="factionId" />, within its range, for testing.</summary>
    public void SetStanding(string factionId, int standing) => _standings[factionId] = ClampStanding(standing);

    /// <summary>Changes the standing with <paramref name="factionId" /> by <paramref name="change" />, within its cap.</summary>
    public void ChangeStanding(string factionId, int change) => SetStanding(factionId, StandingWith(factionId) + change);

    /// <summary>What is left of <paramref name="change" /> to the standing with <paramref name="factionId" /> within its cap. Nothing changes.</summary>
    public int StandingChange(string factionId, int change) => ClampStanding(StandingWith(factionId) + change) - StandingWith(factionId);

    private int ClampNotoriety(int notoriety) => Math.Clamp(notoriety, 0, Rules.Notoriety.Max);

    private int ClampStanding(int standing) => Math.Clamp(standing, -Rules.Standing.Cap, Rules.Standing.Cap);
}
