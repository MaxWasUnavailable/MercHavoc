using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.UI;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The running contract's safe exit notice (<see cref="SafeExitNotice" />) on the mission HUD (<see cref="HudNotices" />),
///     checked once a second while the mission is played. The enemies (<see cref="EnemySpawns" />) are read only once the
///     ending and the objectives let the escape menu's Exit complete the contract.
/// </summary>
internal sealed class SafeExit(Contract contract, ILogger logger)
{
    private const float CheckSeconds = 1f;

    private readonly SafeExitNotice _notice = new();
    private bool _applies = SafeExitNotice.Applies(contract);
    private float _nextCheck;
    private string? _shown;

    /// <summary>The notice's state, for <c>dump-state</c>.</summary>
    public string Status() => !_applies ? "not for this contract" : _shown == null ? "not shown" : $"shown: {_shown}";

    /// <summary>
    ///     Checks, at most once a second, whether the escape menu's Exit completes the contract with what
    ///     <paramref name="tracker" /> recorded and the mission's <paramref name="objectives" />.
    /// </summary>
    public void Update(MissionTracker tracker, Func<IReadOnlyList<MissionObjective>> objectives)
    {
        if (!_applies || Time.time < _nextCheck)
            return;
        _nextCheck = Time.time + CheckSeconds;
        try
        {
            var byId = objectives().GroupBy(o => o.MissionObjectiveData.name).ToList();
            var completed = ContractRun.CompletedIds(byId);
            Apply(_notice.Update(tracker.ExitCompletes(contract, completed, EnemySpawns.Current)), byId);
        }
        catch (Exception e)
        {
            _applies = false;
            logger.Error($"Contract '{contract.Name}': could not check whether the mission can be left safely; no notice is shown", e);
        }
    }

    private void Apply(SafeExitChange change, IReadOnlyList<IGrouping<string, MissionObjective>> byId)
    {
        switch (change)
        {
            case SafeExitChange.Show:
                var settled = byId.Where(g => g.All(o => o.State == MissionObjective.ObjectiveState.completed) ||
                                              g.Any(o => o.State == MissionObjective.ObjectiveState.failed))
                    .Select(g => g.Key).ToList();
                _shown = SafeExitNotice.Text(MissionTemplates.HudObjectives(contract), settled);
                HudNotices.Show(_shown);
                logger.Info($"Contract '{contract.Name}': the mission can be left safely ({_shown})");
                break;
            case SafeExitChange.Withdraw:
                HudNotices.Withdraw(_shown!);
                _shown = null;
                logger.Info($"Contract '{contract.Name}': the mission can no longer be left safely");
                break;
        }
    }
}
