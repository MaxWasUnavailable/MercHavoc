using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The mission HUD's notice that the escape menu's Exit completes the running contract
///     (<see cref="MissionTracker.ExitCompletes" />), with the bonus objectives still open, which leaving gives up. A
///     contract whose extraction or delivery has to be reached gets none (<see cref="Applies" />).
/// </summary>
public static class SafeExitNotice
{
    private const string Line = "Safe to exit mission";

    /// <summary>
    ///     True when <paramref name="contract" /> gets the notice: it has a force of its own and no required objective takes
    ///     the player's unit to the extraction (a reach near it or an escort to it) or to a delivery point (a recover).
    /// </summary>
    public static bool Applies(Contract contract) =>
        contract.Force != null && !contract.Objectives.Any(o => o.Required && o.Spec is
            { Kind: ObjectiveKind.Recover } or { Kind: ObjectiveKind.Reach, Place.Kind: ForcePlacementKind.NearExtraction } or
            { Kind: ObjectiveKind.Escort, Escort.Destination.Kind: ForcePlacementKind.NearExtraction });

    /// <summary>
    ///     The notice's text: "Safe to exit mission", with the bonus objectives of <paramref name="objectives" /> (labelled as
    ///     the HUD names them) that aren't in <paramref name="settled" /> (completed or failed, by id): the only one by name,
    ///     as "(bonus open: A)", several by their number, as "(2 bonuses open)".
    /// </summary>
    public static string Text(IEnumerable<ContractObjective> objectives, IReadOnlyCollection<string> settled)
    {
        var open = objectives.Where(o => !o.Required && !settled.Contains(o.Id)).Select(o => o.Label).ToList();
        return open.Count switch
        {
            0 => Line,
            1 => $"{Line} (bonus open: {open[0]})",
            _ => $"{Line} ({open.Count} bonuses open)"
        };
    }
}
