using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>What the safe exit notice does after an update (<see cref="SafeExitNotice.Update" />).</summary>
public enum SafeExitChange
{
    /// <summary>Nothing changes.</summary>
    None,

    /// <summary>Show the notice.</summary>
    Show,

    /// <summary>Take the notice down.</summary>
    Withdraw
}

/// <summary>
///     The mission HUD's notice that the escape menu's Exit completes the running contract
///     (<see cref="MissionTracker.ExitCompletes" />): shown as Exit starts to complete it, withdrawn when it stops (an enemy
///     on the way again) and shown again when it completes it once more. A contract whose extraction or delivery has to be
///     reached gets none (<see cref="Applies" />). The notice names the hidden bonus objectives still open, which leaving
///     gives up; the other bonus objectives keep Exit from completing the contract until they are done, but for the
///     pieces beyond a share (<see cref="Contract.Rest" />).
/// </summary>
public sealed class SafeExitNotice
{
    private const string Line = "Safe to exit mission";

    /// <summary>True while the notice counts as shown.</summary>
    public bool Shown { get; private set; }

    /// <summary>
    ///     True when <paramref name="contract" /> gets the notice: it has a force of its own and no required objective takes
    ///     the player's unit to the extraction (a reach near it or an escort to it) or to a delivery point (a recover).
    /// </summary>
    public static bool Applies(Contract contract) =>
        contract.Force != null && !contract.Objectives.Any(o => o.Required && o.Spec is
            { Kind: ObjectiveKind.Recover } or { Kind: ObjectiveKind.Reach, Place.Kind: ForcePlacementKind.NearExtraction } or
            { Kind: ObjectiveKind.Escort, Escort.Destination.Kind: ForcePlacementKind.NearExtraction });

    /// <summary>Advances with whether the escape menu's Exit completes the contract now; returns what the notice does.</summary>
    public SafeExitChange Update(bool exitCompletes)
    {
        if (exitCompletes == Shown)
            return SafeExitChange.None;
        Shown = exitCompletes;
        return exitCompletes ? SafeExitChange.Show : SafeExitChange.Withdraw;
    }

    /// <summary>
    ///     The notice's text: "Safe to exit mission", with the hidden objectives of <paramref name="objectives" /> (labelled as
    ///     the HUD names them) that aren't in <paramref name="settled" /> (completed or failed, by id) as "(bonus open: A, B)".
    /// </summary>
    public static string Text(IEnumerable<ContractObjective> objectives, IReadOnlyCollection<string> settled)
    {
        var open = objectives.Where(o => o.Hidden && !settled.Contains(o.Id)).Select(o => o.Label).ToList();
        return open.Count == 0 ? Line : $"{Line} (bonus open: {string.Join(", ", open)})";
    }
}
