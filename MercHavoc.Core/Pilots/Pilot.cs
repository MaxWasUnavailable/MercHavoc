using System;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Pilots;

/// <summary>Who a pilot is: what a candidate for hire shows and a pilot brings along.</summary>
/// <param name="Given">The given name.</param>
/// <param name="Family">The family name, which is the callsign until the player gives another.</param>
/// <param name="Face">The number the face is drawn from (<see cref="FaceBook.Of" />).</param>
/// <param name="Habit">Id of the habit (<see cref="HabitBook.Find" />).</param>
/// <param name="Skills">The levels of the skills.</param>
public sealed record PilotProfile(string Given, string Family, int Face, string Habit, PilotSkills Skills)
{
    /// <summary>The full name.</summary>
    public string Name => $"{Given} {Family}";
}

/// <summary>Why a pilot's skill can't be raised.</summary>
public enum ImproveRefusal
{
    /// <summary>It can.</summary>
    None,

    /// <summary>The pilot has no skill point.</summary>
    NoSkillPoint,

    /// <summary>The skill is at its highest level.</summary>
    HighestLevel
}

/// <summary>
///     A pilot of the outfit, who flies one of its units as a squadmate. Completed contracts earn skill points, each of
///     which raises one skill by a level when the player spends it.
/// </summary>
public sealed class Pilot
{
    /// <summary>
    ///     A pilot numbered <paramref name="id" />, with the callsign the player gave as <paramref name="nickname" />, the
    ///     <paramref name="contracts" /> flown, the ones completed since the last skill point as <paramref name="progress" />
    ///     and the <paramref name="skillPoints" /> not spent.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A count is negative.</exception>
    public Pilot(int id, PilotProfile profile, CalendarDate hired, string? nickname = null, int contracts = 0, int progress = 0, int skillPoints = 0)
    {
        if (new[] { contracts, progress, skillPoints }.Min() < 0)
            throw new ArgumentOutOfRangeException(nameof(contracts), $"Pilot {id} has a count below 0");
        Id = id;
        Profile = profile;
        Hired = hired;
        Nickname = UnitNickname.Normalize(nickname, DefaultCallsign);
        Contracts = contracts;
        Progress = progress;
        SkillPoints = skillPoints;
    }

    /// <summary>The pilot's number in the outfit, never reused.</summary>
    public int Id { get; }

    /// <summary>Who the pilot is.</summary>
    public PilotProfile Profile { get; private set; }

    /// <summary>The full name, which never changes.</summary>
    public string Name => Profile.Name;

    /// <summary>The full name with the player's callsign in quotes after the given name, if there is one: Ines "Dusty" Okafor.</summary>
    public string NameWithCallsign => Nickname == null ? Name : $"{Profile.Given} \"{Nickname}\" {Profile.Family}";

    /// <summary>The levels of the skills.</summary>
    public PilotSkills Skills => Profile.Skills;

    /// <summary>What the pilot is called in the field: the player's callsign, or <see cref="DefaultCallsign" /> without one.</summary>
    public string Callsign => Nickname ?? DefaultCallsign;

    /// <summary>The callsign the pilot came with: the family name.</summary>
    public string DefaultCallsign => Profile.Family;

    /// <summary>The callsign the player gave, or null for none.</summary>
    public string? Nickname { get; private set; }

    /// <summary>The day the pilot joined.</summary>
    public CalendarDate Hired { get; }

    /// <summary>The contracts flown, however they ended.</summary>
    public int Contracts { get; private set; }

    /// <summary>The contracts completed since the last skill point.</summary>
    public int Progress { get; private set; }

    /// <summary>The skill points not spent.</summary>
    public int SkillPoints { get; private set; }

    /// <summary>Why <paramref name="skill" /> can't be raised now, or <see cref="ImproveRefusal.None" />.</summary>
    public ImproveRefusal Refusal(PilotSkill skill) =>
        SkillPoints < 1 ? ImproveRefusal.NoSkillPoint
        : Skills[skill] >= PilotSkills.MaxLevel ? ImproveRefusal.HighestLevel
        : ImproveRefusal.None;

    /// <summary>Gives the pilot the callsign <paramref name="text" /> by the <see cref="UnitNickname" /> rules; an empty one restores the default.</summary>
    internal void Rename(string? text) => Nickname = UnitNickname.Normalize(text, DefaultCallsign);

    /// <summary>Spends a skill point on <paramref name="skill" />; refused, changing nothing, as <see cref="Refusal" /> tells.</summary>
    internal ImproveRefusal Improve(PilotSkill skill)
    {
        var refusal = Refusal(skill);
        if (refusal != ImproveRefusal.None)
            return refusal;
        Profile = Profile with { Skills = Skills.Raised(skill) };
        SkillPoints--;
        return refusal;
    }

    /// <summary>Gives the pilot a skill point; false, changing nothing, if the skills can't be raised by more than the points not spent.</summary>
    internal bool GrantSkillPoint()
    {
        if (Skills.Points + SkillPoints >= PilotSkills.MaxPoints)
            return false;
        SkillPoints++;
        return true;
    }

    /// <summary>
    ///     True if a contract flown now would earn a skill point (<see cref="RecordContract" />). A completed one is a step to
    ///     the next, which takes <see cref="PilotRules.ContractsFor" /> of the pilot's points and the skill points not spent;
    ///     there is none beyond what the skills can still be raised by.
    /// </summary>
    internal bool EarnsSkillPoint(bool completed, PilotRules rules) =>
        completed && Skills.Points + SkillPoints is var points and < PilotSkills.MaxPoints && Progress + 1 >= rules.ContractsFor(points);

    /// <summary>Counts a contract the pilot flew, with the skill point it earns (<see cref="EarnsSkillPoint" />).</summary>
    /// <returns>True if it earned one.</returns>
    internal bool RecordContract(bool completed, PilotRules rules)
    {
        var earned = EarnsSkillPoint(completed, rules);
        Contracts++;
        if (earned)
        {
            Progress = 0;
            SkillPoints++;
        }
        else if (completed && Skills.Points + SkillPoints < PilotSkills.MaxPoints)
        {
            Progress++;
        }

        return earned;
    }

    /// <inheritdoc />
    public override string ToString() => $"#{Id} {Name}";
}
