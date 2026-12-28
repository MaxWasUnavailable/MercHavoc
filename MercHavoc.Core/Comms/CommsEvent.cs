using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Squads;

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

    /// <summary>The squad is ordered to follow.</summary>
    public static readonly CommsEvent OrderFollow = Answer("order-follow");

    /// <summary>The squad is ordered to engage.</summary>
    public static readonly CommsEvent OrderEngage = Answer("order-engage");

    /// <summary>The squad is ordered to hold.</summary>
    public static readonly CommsEvent OrderHold = Answer("order-hold");

    /// <summary>The squad is ordered to take a position.</summary>
    public static readonly CommsEvent OrderTakePosition = Answer("order-take-position");

    /// <summary>The squad is ordered to flank an enemy.</summary>
    public static readonly CommsEvent OrderFlank = Answer("order-flank");

    /// <summary>The squad is ordered to focus its fire on an enemy.</summary>
    public static readonly CommsEvent OrderFocusFire = Answer("order-focus-fire");

    /// <summary>The squad is ordered to guard a unit or a site.</summary>
    public static readonly CommsEvent OrderGuard = Answer("order-guard");

    /// <summary>The squad is told to fight aggressively.</summary>
    public static readonly CommsEvent StanceAggressive = Answer("stance-aggressive");

    /// <summary>The squad is told to fight defensively.</summary>
    public static readonly CommsEvent StanceDefensive = Answer("stance-defensive");

    /// <summary>The squad is told to fight evasively.</summary>
    public static readonly CommsEvent StanceEvasive = Answer("stance-evasive");

    /// <summary>Every event.</summary>
    public static readonly IReadOnlyList<CommsEvent> All =
    [
        Deployed, Quiet, FirstContact, FirstKill, Inbound, HullLow, HullCritical, SectionLost, SquadmateLost, ObjectiveDone, ObjectiveFailed,
        SiteLost, EscortedLost, EscortedHome, TimeShort, Completed, Failed, EscortMoving, EscortArmor, EscortHalf, EscortCritical,
        OrderFollow, OrderEngage, OrderHold, OrderTakePosition, OrderFlank, OrderFocusFire, OrderGuard, StanceAggressive, StanceDefensive, StanceEvasive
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

    /// <summary>
    ///     True for a squadmate's answer to an order: its lines come round again within a mission, only the newest answer waits
    ///     for the box, and none is given until its threshold has passed since the last one said, whatever that one answered.
    /// </summary>
    public bool IsAnswer { get; init; }

    /// <summary>The event answered when <paramref name="item" /> is given.</summary>
    public static CommsEvent AnswerTo(WheelItem item) => item.Order switch
    {
        SquadOrder.Follow => OrderFollow,
        SquadOrder.Engage => OrderEngage,
        SquadOrder.Hold => OrderHold,
        SquadOrder.TakePosition => OrderTakePosition,
        SquadOrder.Flank => OrderFlank,
        SquadOrder.FocusFire => OrderFocusFire,
        SquadOrder.Guard => OrderGuard,
        _ => item.Stance switch
        {
            SquadStance.Aggressive => StanceAggressive,
            SquadStance.Defensive => StanceDefensive,
            _ => StanceEvasive
        }
    };

    private static CommsEvent Answer(string name) => new(name) { Placeholders = ["squadmate"], Threshold = "apartSeconds", MaxLength = 40, IsAnswer = true };

    /// <summary>The event called <paramref name="name" />, or null.</summary>
    public static CommsEvent? Find(string name) => All.FirstOrDefault(e => e.Name == name);
}
