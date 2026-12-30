using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using Units.ComponentSystem;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Comms;

/// <summary>
///     The comms lines of the running contract's mission: notes the mission's events in a <see cref="CommsFeed" />, feeds it
///     the mission (<see cref="MissionWatch" />) four times a second while it is played (<see cref="ContractRun.Playing" />), and
///     puts the lines it says in the box (<see cref="CommsBox" />). An escorted vehicle's events are the game's silenced
///     reports of it (<see cref="NoteSilenced" />). The line in the box goes once the main unit is destroyed or the mission's
///     end screen shows.
/// </summary>
/// <remarks>
///     The picker lives as long as the game, so what was said is remembered across missions and outfits, and not across
///     game sessions. An error ends the comms of its mission.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objGroupIndex))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal sealed class MissionComms : MonoBehaviour
{
    /// <summary>The self-check feature of the comms.</summary>
    public const string FeatureName = "Comms";

    // Seconds between ticks.
    private const float TickInterval = 0.25f;

    // The game's reports of an escorted vehicle, by asset name.
    private static readonly IReadOnlyDictionary<string, CommsEvent> Reports = new Dictionary<string, CommsEvent>
    {
        ["Escort_Start_Tortoise"] = CommsEvent.EscortMoving,
        ["Escort_Damaged_Armor_Tortoise"] = CommsEvent.EscortArmor,
        ["Escort_Damaged_Bloodied_Tortoise"] = CommsEvent.EscortHalf,
        ["Escort_Damaged_Critical_Tortoise"] = CommsEvent.EscortCritical
    };

    private static ILogger _logger = null!;
    private static CommsPicker? _picker;
    private static CommsFeed? _feed;

    // The situation all events of the mission share; null while none is followed.
    private static CommsSituation? _mission;
    private static string _said = "nothing";

    // True once a missing box was logged in the mission.
    private static bool _boxWarned;

    private float _nextTick;

    /// <summary>True if comms can be said.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(MissionComms)) && ContractRun.Available;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("comms", Describe);
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; missions have no comms");
            return;
        }

        ContractRun.MissionStarted += OnMissionStarted;
        ContractRun.Destroyed += kill => Note(CommsEvent.FirstKill, s => s with { Kill = CommsNames.Kill(kill, UnitVariants.Parsed) });
        ContractRun.Ended += OnEnded;
        ForceDirector.Reinforced += squad => Note(CommsEvent.Inbound, s => s with { Inbound = squad });
        ProtectTarget.SiteLost += () => Note(CommsEvent.SiteLost);
        EscortGroup.Lost += name => Note(CommsEvent.EscortedLost, s => s with { Escorted = name });
        EscortGroup.Arrived += name => Note(CommsEvent.EscortedHome, s => s with { Escorted = name });
        SectionDamage.SectionDestroyed += (vehicle, section) =>
        {
            if (vehicle.Role == VehicleRole.Player)
                Note(CommsEvent.SectionLost, s => s with { Section = SectionNames.Display(section.SectionName) });
        };
        AiVehicles.Damaged += vehicle =>
        {
            if (vehicle.Side == UnitSide.Player)
                _feed?.Stir();
        };
        AiVehicles.Destroyed += OnVehicleDestroyed;
        PlayerHealthManager.OnPlayerDeath += OnPlayerDeath;
        SquadOrders.Given += OnOrderGiven;

        var host = new GameObject("MercHavoc.MissionComms") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<MissionComms>();
    }

    /// <summary>What became of this mission's events, or of the last mission's.</summary>
    public static IReadOnlyList<CommsLogEntry> Log => _picker?.Log ?? [];

    /// <summary>The events of the mission whose line waits, and when they were raised.</summary>
    public static IReadOnlyList<(double Raised, CommsEvent Event)> Waiting => _picker?.Waiting ?? [];

    /// <summary>Takes a line of the game's that was silenced, by asset name.</summary>
    internal static void NoteSilenced(string line)
    {
        if (Reports.TryGetValue(line, out var @event))
            Note(@event);
    }

    /// <summary>Raises <paramref name="event" /> in the running mission whatever its chance, with its situation changed by <paramref name="change" />.</summary>
    /// <exception cref="InvalidOperationException">No mission with comms is being played.</exception>
    public static void Fire(CommsEvent @event, Func<CommsSituation, CommsSituation> change)
    {
        if (_picker == null || Situation() is not { } situation)
            throw new InvalidOperationException("No contract mission with comms is being played.");
        _picker.Raise(@event, change(situation), Time.timeSinceLevelLoad, certain: true);
    }

    /// <summary>Says <paramref name="line" /> now, over the one in the box; false without a box in the scene.</summary>
    public static bool Say(CommsSpoken line)
    {
        CommsBox.Stop();
        if (!CommsBox.Say(line))
            return false;
        _said = Text(line);
        _logger.Info($"Comms {line.Line.Event.Name} ({line.Line.Source}): {_said}");
        return true;
    }

    /// <summary>The running mission's situation now, or null without a mission with comms being played.</summary>
    public static CommsSituation? Situation() => _mission != null && ContractRun.Playing ? CommsFeed.SituationAt(Moment(_mission)) : null;

    /// <summary>The situation of <paramref name="contract" /> outside its mission, for trying lines out; null without the contract content.</summary>
    public static CommsSituation? Situation(Contract contract)
    {
        if (ContractRules.Content is not { } contracts)
            return null;
        var reputation = OutfitContracts.Book().Reputation;
        var main = ContractRun.Deployed?.Main ?? ActiveOutfit.Company?.Units.FirstOrDefault()?.Id;
        return new CommsSituation(contract, contracts)
        {
            Unit = main is { } id && ActiveOutfit.Company?.Unit(id) is { } unit ? CommsNames.Unit(unit, UnitVariants.Parsed) : null,
            Outfit = ActiveOutfit.Name,
            Standing = reputation.BandWith(contract.EmployerId).Name,
            TargetStanding = reputation.Rules.Faction(contract.TargetId)?.Opposition == null ? null : reputation.BandWith(contract.TargetId).Name
        };
    }

    /// <summary>The line as said: <c>name: text</c> per message.</summary>
    public static string Text(CommsSpoken line) => string.Join(" / ", line.Messages.Select(m => $"{m.Name}: {m.Text}"));

    /// <summary>Takes the comms content as it is loaded.</summary>
    public static void UseContent()
    {
        if (CommsLibrary.Content is not { } content)
            return;
        if (_picker == null)
        {
            _picker = new CommsPicker(content, new SeededRandom(DateTime.UtcNow.Ticks));
            _feed = new CommsFeed(_picker);
        }

        _picker.Content = content;
    }

    private static void OnMissionStarted(Contract contract)
    {
        _mission = null;
        _boxWarned = false;
        try
        {
            UseContent();
            _feed?.StartMission();
            _mission = _feed == null ? null : Situation(contract);
            if (_mission == null)
                _logger.Warn("The mission has no comms: there is no comms content");
        }
        catch (Exception e)
        {
            _logger.Error("The mission has no comms", e);
        }
    }

    private static void OnEnded(ContractEnding ending)
    {
        if (ending == ContractEnding.Completed)
            Note(CommsEvent.Completed);
        else if (ending is ContractEnding.ObjectiveFailed or ContractEnding.TimeLimitExpired)
            Note(CommsEvent.Failed);
    }

    private static void OnVehicleDestroyed(AiVehicle vehicle)
    {
        var squadmate = SquadDeployment.Deployed.FirstOrDefault(d => d.Ally == vehicle);
        if (squadmate.Ally != null)
            Note(CommsEvent.SquadmateLost, s => s with { Squadmate = ActiveOutfit.Company is { } company ? CommsNames.Unit(company.Unit(squadmate.UnitId), UnitVariants.Parsed) : null });
    }

    // One of those who took the order answers it.
    private static void OnOrderGiven(WheelItem given, IReadOnlyList<(int UnitId, AiVehicle Ally)> by)
    {
        if (ActiveOutfit.Company is not { } company)
            return;
        var unitId = by[UnityEngine.Random.Range(0, by.Count)].UnitId;
        var name = CommsNames.Speaker(company.Unit(unitId), SquadDeployment.CrewOf(unitId)?.Pilot, UnitVariants.Parsed);
        Note(CommsEvent.AnswerTo(given), s => s with { Squadmate = name });
    }

    private static void OnPlayerDeath()
    {
        if (_mission == null)
            return;
        _feed?.End(Time.timeSinceLevelLoad);
        CommsBox.Stop();
    }

    private static void Note(CommsEvent @event, Func<CommsSituation, CommsSituation>? about = null)
    {
        if (_mission != null)
            _feed?.Note(@event, about);
    }

    private void Update()
    {
        if (_mission == null)
            return;
        if (!ContractRun.Playing)
        {
            _mission = null;
            _feed?.End(Time.timeSinceLevelLoad);
            CommsBox.Stop();
            return;
        }

        if (Time.time < _nextTick)
            return;
        _nextTick = Time.time + TickInterval;
        try
        {
            var moment = Moment(_mission);
            if (moment.InControl && !_boxWarned && !CommsBox.IsPresent)
            {
                _boxWarned = true;
                _logger.Warn("The mission has no comms box; lines that find none are dropped");
            }

            if (_feed!.Tick(moment) is { } line && !Say(line))
                _logger.Warn($"Comms {line.Line.Event.Name} ({line.Line.Source}) found no box");
        }
        catch (Exception e)
        {
            _mission = null;
            _logger.Error("The comms failed; the mission has none from here", e);
        }
    }

    private static CommsMoment Moment(CommsSituation mission)
    {
        var health = MissionWatch.Health();
        return new CommsMoment(mission, MissionWatch.Snapshot(mission.Contract))
        {
            InControl = health != null && !SquadDrop.HoldsInput,
            Durability = health == null ? null : health._currentHealth + health._currentArmor + health._currentShield,
            NearestEnemy = NearestEnemy,
            SecondsLeft = ContractRun.RemainingSeconds,
            BoxBusy = CommsBox.IsBusy || !CommsBox.IsPresent
        };
    }

    private static double? NearestEnemy()
    {
        if (PlayerUnit.Position() is not { } player)
            return null;
        double? nearest = null;
        foreach (var enemy in EnemyUnits.Living())
        {
            var distance = Vector2.Distance(player, enemy.Position);
            if (!(distance >= nearest))
                nearest = distance;
        }

        return nearest;
    }

    private static string Describe()
    {
        if (!IsAvailable)
            return "disabled";
        if (CommsLibrary.Content is not { } content)
            return $"no content, {CommsLibrary.Problems.Count} problem(s)";
        var outcomes = Log.GroupBy(e => e.Outcome).Select(g => $"{g.Count()} {g.Key}").DefaultIfEmpty("none");
        return $"{content.Lines.Count} line(s), {CommsLibrary.Problems.Count} problem(s); {(_mission == null ? "no mission" : "in a mission")}, " +
               $"box {(CommsBox.IsBusy ? "busy" : "free")}; events: {string.Join(", ", outcomes)}; last said: {_said}";
    }
}
