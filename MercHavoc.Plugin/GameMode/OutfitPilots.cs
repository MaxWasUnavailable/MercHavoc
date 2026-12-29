using System;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.GameMode;

/// <summary>What is done with the pilots of the active outfit, for the menu tabs and the debug channel.</summary>
/// <remarks>
///     Every change saves the company. Actions throw <see cref="InvalidOperationException" /> with a player-facing message
///     when not possible.
/// </remarks>
internal static class OutfitPilots
{
    private static PilotBook Book => PilotContent.Book ?? throw new InvalidOperationException("Pilots unavailable; see the log.");

    /// <summary>The unit the pilot <paramref name="pilotId" /> flies in the remembered squad, or null for none.</summary>
    public static UnitInstance? UnitOf(int pilotId)
    {
        var seats = OutfitSquad.Remembered.Pilots;
        return ActiveOutfit.Company?.Units.FirstOrDefault(unit => seats.TryGetValue(unit.Id, out var pilot) && pilot == pilotId);
    }

    /// <summary>Hires the candidate at <paramref name="index" /> of the hiring list; throws with the fee if the funds don't cover it.</summary>
    public static Pilot Hire(int index)
    {
        var company = ActiveOutfit.RunningCompany();
        var outcome = Checked(() => company.Hire(index, Book.Rules));
        if (outcome.Pilot is not { } pilot)
            throw new InvalidOperationException($"{outcome.Candidate.Name}: {MercText.Scrip(outcome.Fee)}; funds {MercText.Scrip(company.Funds)}.");

        Saved($"hired {pilot} for {outcome.Fee} Scrip");
        return pilot;
    }

    /// <summary>Lets the pilot <paramref name="pilotId" /> go.</summary>
    public static Pilot Dismiss(int pilotId)
    {
        var pilot = Checked(() => ActiveOutfit.RunningCompany().Dismiss(pilotId));
        Saved($"dismissed {pilot}");
        return pilot;
    }

    /// <summary>Spends a skill point of the pilot <paramref name="pilotId" /> on <paramref name="skill" />; throws if there is none or the skill is at its highest level.</summary>
    public static void Improve(int pilotId, PilotSkill skill)
    {
        var company = ActiveOutfit.RunningCompany();
        var refusal = Checked(() => company.Improve(pilotId, skill));
        var pilot = company.Pilots.Get(pilotId);
        if (refusal != ImproveRefusal.None)
            throw new InvalidOperationException(refusal == ImproveRefusal.NoSkillPoint
                ? $"{pilot.Name}: no skill point."
                : $"{pilot.Name}: {skill} at its highest level.");
        Saved($"raised the {skill} of {pilot} to {pilot.Skills[skill]}");
    }

    /// <summary>Gives the pilot <paramref name="pilotId" /> the callsign <paramref name="text" />, or the default one back for an empty one, and saves the company if it changed.</summary>
    public static Pilot Rename(int pilotId, string? text)
    {
        var company = ActiveOutfit.RunningCompany();
        var before = company.Pilots.Find(pilotId)?.Callsign;
        var pilot = Checked(() => company.RenamePilot(pilotId, text));
        if (pilot.Callsign != before)
            Saved($"{pilot} has the callsign '{pilot.Callsign}' in place of '{before}'");
        return pilot;
    }

    /// <summary>Adds a pilot with <paramref name="skills" /> for free; a development aid.</summary>
    public static Pilot Add(PilotSkills skills)
    {
        var pilot = ActiveOutfit.RunningCompany().AddPilot(skills, Book);
        Saved($"added {pilot} with {skills}");
        return pilot;
    }

    /// <summary>Gives the pilot <paramref name="pilotId" /> <paramref name="count" /> skill points, as far as the skills have room for them; a development aid.</summary>
    public static void Grant(int pilotId, int count)
    {
        var company = ActiveOutfit.RunningCompany();
        var granted = Checked(() => Enumerable.Range(0, count).Count(_ => company.GrantSkillPoint(pilotId)));
        Saved($"gave pilot #{pilotId} {granted} skill points");
    }

    /// <summary>Moves the pilot <paramref name="pilotId" /> to the lost, killed today in the unit they flew last or else the outfit's first; a development aid.</summary>
    public static void Lose(int pilotId)
    {
        var company = ActiveOutfit.RunningCompany();
        var unit = UnitOf(pilotId) ?? company.Units.FirstOrDefault();
        var lost = Checked(() => company.LosePilot(pilotId, unit?.ToString() ?? ""));
        Saved($"lost {lost.Pilot} in {lost.Unit}");
    }

    /// <summary>Seats the pilot <paramref name="pilotId" /> in the unit <paramref name="unitId" />, as a squadmate of the remembered squad; a development aid.</summary>
    public static void Seat(int pilotId, int unitId)
    {
        var company = ActiveOutfit.RunningCompany();
        Checked(() => (company.Pilots.Get(pilotId), company.Unit(unitId)));
        var squad = OutfitSquad.Remembered;
        var seats = squad.Pilots.Where(seat => seat.Value != pilotId && seat.Key != unitId).ToDictionary(seat => seat.Key, seat => seat.Value);
        seats[unitId] = pilotId;
        OutfitSquad.Remember(new Squad(squad.Main == unitId ? null : squad.Main, squad.Squadmates.Append(unitId).Cast<int?>(), seats));
    }

    private static T Checked<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }
    }

    private static void Saved(string done)
    {
        MercHavocPlugin.Log.Info($"Outfit '{ActiveOutfit.Name}': {done}");
        ActiveOutfit.Save();
    }
}
