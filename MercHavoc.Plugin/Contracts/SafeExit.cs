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
            var outcomes = ContractRun.Outcomes(objectives().GroupBy(o => o.MissionObjectiveData.name));
            Apply(_notice.Update(tracker.ExitCompletes(contract, outcomes, EnemySpawns.Current)), outcomes);
        }
        catch (Exception e)
        {
            _applies = false;
            if (_shown != null)
                HudNotices.Withdraw(_shown);
            _shown = null;
            logger.Error($"Contract '{contract.Name}': could not check whether the mission can be left safely; no notice is shown", e);
        }
    }

    private void Apply(SafeExitChange change, ObjectiveOutcomes outcomes)
    {
        switch (change)
        {
            case SafeExitChange.Show:
                _shown = SafeExitNotice.Text(MissionTemplates.HudObjectives(contract), [..outcomes.Completed, ..outcomes.Failed]);
                HudNotices.Hold(_shown);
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
