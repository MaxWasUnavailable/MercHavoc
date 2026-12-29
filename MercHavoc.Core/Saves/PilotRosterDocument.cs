using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using Newtonsoft.Json;

namespace MercHavoc.Core.Saves;

/// <summary>A stored <see cref="PilotRoster" />.</summary>
public sealed class PilotRosterDocument
{
    /// <summary>The pilots, in the order they joined.</summary>
    public List<PilotDocument> Pilots { get; set; } = [];

    /// <summary>The id the next pilot gets.</summary>
    public int NextId { get; set; } = 1;

    /// <summary>The pilots killed, in the order they were.</summary>
    public List<LostPilotDocument> Lost { get; set; } = [];

    /// <summary>The number of the market restock the candidates were drawn at, or 0 if they never were.</summary>
    public int HiringRestock { get; set; }

    /// <summary>The candidates for hire, in the order they were drawn.</summary>
    public List<PilotProfileDocument> Candidates { get; set; } = [];

    /// <summary>The document that stores <paramref name="roster" />.</summary>
    public static PilotRosterDocument From(PilotRoster roster) => new()
    {
        Pilots = roster.Pilots.Select(PilotDocument.From).ToList(),
        NextId = roster.NextId,
        Lost = roster.Lost.Select(lost => new LostPilotDocument { Pilot = PilotDocument.From(lost.Pilot), Day = lost.Date.Day, Unit = lost.Unit }).ToList(),
        HiringRestock = roster.Hiring.RestockNumber,
        Candidates = roster.Hiring.Candidates.Select(PilotProfileDocument.From).ToList()
    };

    internal PilotRoster ToRoster() => new(Pilots.Select(pilot => pilot.ToPilot()), NextId,
        Lost.Select(lost => new LostPilot(lost.Pilot.ToPilot(), new CalendarDate(lost.Day), lost.Unit)),
        new HiringList(HiringRestock, Candidates.Select(candidate => candidate.ToProfile())));
}

/// <summary>A stored <see cref="PilotProfile" />.</summary>
public sealed class PilotProfileDocument
{
    /// <summary>The given name.</summary>
    public string Given { get; set; } = "";

    /// <summary>The family name.</summary>
    public string Family { get; set; } = "";

    /// <summary>The number the face is drawn from.</summary>
    public int Face { get; set; }

    /// <summary>Id of the habit.</summary>
    public string Habit { get; set; } = "";

    /// <summary>The level of gunnery.</summary>
    public int Gunnery { get; set; } = PilotSkills.MinLevel;

    /// <summary>The level of piloting.</summary>
    public int Piloting { get; set; } = PilotSkills.MinLevel;

    /// <summary>The level of tactics.</summary>
    public int Tactics { get; set; } = PilotSkills.MinLevel;

    /// <summary>The document that stores <paramref name="profile" />.</summary>
    public static PilotProfileDocument From(PilotProfile profile) => new()
    {
        Given = profile.Given,
        Family = profile.Family,
        Face = profile.Face,
        Habit = profile.Habit,
        Gunnery = profile.Skills.Gunnery,
        Piloting = profile.Skills.Piloting,
        Tactics = profile.Skills.Tactics
    };

    internal PilotProfile ToProfile() => new(Given, Family, Face, Habit, new PilotSkills(Gunnery, Piloting, Tactics));
}

/// <summary>A stored <see cref="Pilot" />.</summary>
public sealed class PilotDocument
{
    /// <summary>The pilot's number in the outfit.</summary>
    public int Id { get; set; }

    /// <summary>Who the pilot is.</summary>
    public PilotProfileDocument Profile { get; set; } = new();

    /// <summary>The callsign the player gave, or null for none; left out of the JSON when null.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string? Nickname { get; set; }

    /// <summary>The day number the pilot joined.</summary>
    public int Hired { get; set; }

    /// <summary>The contracts flown.</summary>
    public int Contracts { get; set; }

    /// <summary>The contracts completed since the last skill point.</summary>
    public int Progress { get; set; }

    /// <summary>The skill points not spent.</summary>
    public int SkillPoints { get; set; }

    /// <summary>The document that stores <paramref name="pilot" />.</summary>
    public static PilotDocument From(Pilot pilot) => new()
    {
        Id = pilot.Id,
        Profile = PilotProfileDocument.From(pilot.Profile),
        Nickname = pilot.Nickname,
        Hired = pilot.Hired.Day,
        Contracts = pilot.Contracts,
        Progress = pilot.Progress,
        SkillPoints = pilot.SkillPoints
    };

    internal Pilot ToPilot() => new(Id, Profile.ToProfile(), new CalendarDate(Hired), Nickname, Contracts, Progress, SkillPoints);
}

/// <summary>A stored <see cref="LostPilot" />.</summary>
public sealed class LostPilotDocument
{
    /// <summary>The pilot as they last were.</summary>
    public PilotDocument Pilot { get; set; } = new();

    /// <summary>The day number they were killed.</summary>
    public int Day { get; set; }

    /// <summary>The unit they flew.</summary>
    public string Unit { get; set; } = "";
}
