using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Comms;

/// <summary>A moment of a mission that comms lines are said on.</summary>
/// <param name="Name">Its name in the content.</param>
public sealed record CommsEvent(string Name)
{
    /// <summary>The squad is down and under control.</summary>
    public static readonly CommsEvent Deployed = new("deployed");

    /// <summary>Nothing has happened for a while.</summary>
    public static readonly CommsEvent Quiet = new("quiet") { Threshold = "afterSeconds" };

    /// <summary>The first enemy is near.</summary>
    public static readonly CommsEvent FirstContact = new("first-contact") { Threshold = "distance" };

    /// <summary>The first enemy is destroyed.</summary>
    public static readonly CommsEvent FirstKill = new("first-kill") { Placeholders = ["kill"] };

    /// <summary>Reinforcements of the enemy force arrive.</summary>
    public static readonly CommsEvent Inbound = new("inbound") { Conditions = ["inbound"] };

    /// <summary>The main unit's health is low.</summary>
    public static readonly CommsEvent HullLow = new("hull-low") { Threshold = "below" };

    /// <summary>The main unit's health is critical.</summary>
    public static readonly CommsEvent HullCritical = new("hull-critical") { Threshold = "below", Overtakes = [HullLow] };

    /// <summary>A section of the main unit is destroyed.</summary>
    public static readonly CommsEvent SectionLost = new("section-lost") { Placeholders = ["section"] };

    /// <summary>A squadmate is destroyed.</summary>
    public static readonly CommsEvent SquadmateLost = new("squadmate-lost") { Placeholders = ["squadmate"] };

    /// <summary>An objective is completed.</summary>
    public static readonly CommsEvent ObjectiveDone = new("objective-done") { Placeholders = ["objective"], Conditions = ["bonus"] };

    /// <summary>An objective is failed.</summary>
    public static readonly CommsEvent ObjectiveFailed = new("objective-failed") { Placeholders = ["objective"], Conditions = ["bonus"] };

    /// <summary>A site to protect is destroyed.</summary>
    public static readonly CommsEvent SiteLost = new("site-lost");

    /// <summary>A unit the outfit escorts is destroyed.</summary>
    public static readonly CommsEvent EscortedLost = new("escorted-lost") { Placeholders = ["escorted"] };

    /// <summary>A unit the outfit escorts is home.</summary>
    public static readonly CommsEvent EscortedHome = new("escorted-home") { Placeholders = ["escorted"] };

    /// <summary>The time limit is close.</summary>
    public static readonly CommsEvent TimeShort = new("time-short") { Threshold = "seconds" };

    /// <summary>The mission is failed.</summary>
    public static readonly CommsEvent Failed = new("failed") { MaxLength = 50 };

    /// <summary>An escorted vehicle sets off.</summary>
    public static readonly CommsEvent EscortMoving = new("escort-moving");

    /// <summary>An escorted vehicle's armor is gone.</summary>
    public static readonly CommsEvent EscortArmor = new("escort-armor") { Overtakes = [EscortMoving] };

    /// <summary>An escorted vehicle is down to half.</summary>
    public static readonly CommsEvent EscortHalf = new("escort-half") { Overtakes = [EscortMoving, EscortArmor] };

    /// <summary>An escorted vehicle is about to be lost.</summary>
    public static readonly CommsEvent EscortCritical = new("escort-critical") { Overtakes = [EscortMoving, EscortArmor, EscortHalf] };

    /// <summary>The mission is completed and the extraction open.</summary>
    public static readonly CommsEvent Completed = new("completed")
    {
        Overtakes = [ObjectiveDone, TimeShort, EscortMoving, EscortArmor, EscortHalf, EscortCritical, EscortedHome]
    };

    /// <summary>Every event.</summary>
    public static readonly IReadOnlyList<CommsEvent> All =
    [
        Deployed, Quiet, FirstContact, FirstKill, Inbound, HullLow, HullCritical, SectionLost, SquadmateLost, ObjectiveDone, ObjectiveFailed,
        SiteLost, EscortedLost, EscortedHome, TimeShort, Completed, Failed, EscortMoving, EscortArmor, EscortHalf, EscortCritical
    ];

    /// <summary>The placeholders only lines of events that list them can use.</summary>
    public IReadOnlyList<string> Placeholders { get; init; } = [];

    /// <summary>The condition keys only lines of events that list them can use.</summary>
    public IReadOnlyList<string> Conditions { get; init; } = [];

    /// <summary>The events whose waiting lines are out of date once this one has happened.</summary>
    public IReadOnlyList<CommsEvent> Overtakes { get; init; } = [];

    /// <summary>The name in the settings of the threshold it is raised at, or null if it has none.</summary>
    public string? Threshold { get; init; }

    /// <summary>The most characters a message under it can have; the end screen follows shortly after <see cref="Failed" />.</summary>
    public int MaxLength { get; init; } = 110;

    /// <summary>The event called <paramref name="name" />, or null.</summary>
    public static CommsEvent? Find(string name) => All.FirstOrDefault(e => e.Name == name);
}
