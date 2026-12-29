using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Core.Debriefs;

/// <summary>What became of a pilot in a debrief.</summary>
public enum PilotFateKind
{
    /// <summary>Their unit came back.</summary>
    Returned,

    /// <summary>Their unit was destroyed, and they got out unhurt.</summary>
    BailedOut,

    /// <summary>They were killed in their unit.</summary>
    Killed
}

/// <summary>A pilot who flew a squadmate, and what became of them.</summary>
/// <param name="PilotId">The pilot's id.</param>
/// <param name="Name">The pilot's name.</param>
/// <param name="Unit">The unit they flew, as it was shown then.</param>
/// <param name="Fate">What became of them.</param>
/// <param name="SkillPoint">True if the contract earned them a skill point.</param>
public sealed record PilotFate(int PilotId, string Name, string Unit, PilotFateKind Fate, bool SkillPoint = false);

/// <summary>
///     What a contract does to the pilots who flew in it. The pilot of a destroyed unit, whatever became of the unit
///     afterwards, is killed by the chance of <see cref="PilotRules.KilledChance" />, else bails out unhurt; the others
///     return. Each contract flown counts, and a completed one is a step to the next skill point of a pilot who lives.
/// </summary>
/// <remarks>Each pilot's roll is a sequence of its own, seeded from the contract and the pilot, so it is the same however often and in whatever order it is made.</remarks>
internal static class PilotFates
{
    /// <summary>What became of the pilots <paramref name="outcome" /> names, in squad order, those no longer in <paramref name="company" /> left out. Nothing changes.</summary>
    public static IReadOnlyList<PilotFate> Roll(Company company, ContractRecord record, MissionOutcome outcome, PilotBook book) =>
        outcome.Squadmates
            .Select(squadmate => (squadmate.Destroyed, Unit: company.Units.FirstOrDefault(unit => unit.Id == squadmate.UnitId),
                Pilot: squadmate.Pilot is { } id ? company.Pilots.Find(id) : null))
            .Where(flown => flown is { Unit: not null, Pilot: not null })
            .Select(flown =>
            {
                var pilot = flown.Pilot!;
                var fate = !flown.Destroyed ? PilotFateKind.Returned : IsKilled(pilot, record, book) ? PilotFateKind.Killed : PilotFateKind.BailedOut;
                return new PilotFate(pilot.Id, pilot.Name, flown.Unit!.ToString(), fate,
                    fate != PilotFateKind.Killed && pilot.EarnsSkillPoint(record.Success, book.Rules));
            })
            .ToList();

    /// <summary>Counts the contract for each pilot of <paramref name="fates" /> and moves the killed to the lost of <paramref name="company" />.</summary>
    public static void Apply(Company company, ContractRecord record, IEnumerable<PilotFate> fates, PilotBook book)
    {
        foreach (var fate in fates)
        {
            var killed = fate.Fate == PilotFateKind.Killed;
            company.Pilots.Get(fate.PilotId).RecordContract(record.Success && !killed, book.Rules);
            if (killed)
                company.LosePilot(fate.PilotId, fate.Unit);
        }
    }

    private static bool IsKilled(Pilot pilot, ContractRecord record, PilotBook book) =>
        SeededRandom.From($"{record.ContractId} pilot {pilot.Id}").Chance(book.Rules.KilledChance(record.Success, book.Habits.Find(pilot.Profile.Habit)));
}
