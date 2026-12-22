using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The Strategic Map as the contract board, while missions run only as contracts
///     (<see cref="ContractOnlyMissions.Applies" />): each region note (<see cref="LocationNote" />) shows how many
///     contracts are played on its missions and is dimmed and unclickable without any, and each map with contracts gets
///     a pin with their count (<see cref="ContractMapView" />). A region's popup lists its contracts
///     (<see cref="ContractPopup" />); a pin opens its region's popup with its first contract selected.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._missions))]
[RequiresMember(typeof(LocationNote), nameof(LocationNote._content))]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler._locationSpecific))]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler.BuildMapPanel))]
[RequiresMember(typeof(SelectedLocationLineRenderers), nameof(SelectedLocationLineRenderers.UpdateLineLocation))]
internal static class ContractBoardMap
{
    internal const string FeatureName = "Contract board map";

    private static ILogger _logger = null!;
    private static ContractMapView? _view;

    internal static ILogger Logger => _logger;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("contract-map", Describe);
        if (!Features.IsEnabled(typeof(ContractBoardMap)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; the strategic map lists the game's missions, which don't launch");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>True while the strategic map is the contract board.</summary>
    public static bool Applies => ContractOnlyMissions.Applies && Features.IsEnabled(typeof(ContractBoardMap));

    /// <summary>The pins of the map shown, or none.</summary>
    public static IReadOnlyList<ContractPin> Pins => _view != null ? _view.Pins : [];

    /// <summary>The name of the region that lists <paramref name="missions" /> as the map shows it, or null for a list no region has.</summary>
    internal static string? RegionName(List<MissionData> missions)
    {
        var note = _view == null ? null : _view.Notes.FirstOrDefault(n => n._missions == missions);
        var label = note == null ? null : note._content.GetComponentInChildren<TMP_Text>(true);
        return label == null ? null : label.text;
    }

    /// <summary>Lets the map take input, or not while the contract window covers it.</summary>
    internal static void SetInteractable(bool interactable)
    {
        if (_view != null)
            _view.Interactable = interactable;
    }

    /// <summary>Moves the map's crosshair to the map of <paramref name="mission" />.</summary>
    internal static void Point(MissionData? mission)
    {
        if (_view != null && _view.Crosshair != null && mission != null && mission.MapData != null)
            _view.Crosshair.UpdateLineLocation(mission.MapData.MapLocation.x, mission.MapData.MapLocation.y);
    }

    /// <summary>Opens the region popup of pin <paramref name="index" /> with the pin's first contract selected.</summary>
    /// <exception cref="InvalidOperationException">The map shows no such pin.</exception>
    public static void OpenPin(int index)
    {
        if (_view == null || index < 0 || index >= _view.Pins.Count)
            throw new InvalidOperationException($"The map shows {Pins.Count} pin(s).");
        Open(_view.Pins[index]);
    }

    internal static void Open(ContractPin pin)
    {
        var board = OutfitContracts.Board();
        var first = board[pin.Contracts[0]];
        ContractPopup.Preselect(first.Id);
        var note = _view == null ? null : _view.Notes.FirstOrDefault(n => n._missions.Any(m => m != null && m.name == first.Mission));
        if (note != null)
        {
            note.HandleButtonClick();
            return;
        }

        // A map no region lists opens the popup with the missions of its own contracts.
        var popup = _view == null ? null : _view.Popup;
        if (popup == null)
            throw new InvalidOperationException("The strategic map has no region popup.");
        popup.BuildMapPanel(pin.Contracts.Select(i => MissionTemplates.Find(board[i].Mission)).OfType<MissionData>().Distinct().ToList());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        _view = null;
        ContractPopup.Reset();
        if (scene.name != SessionFlow.HubScene || !Applies)
            return;

        try
        {
            Install(scene);
        }
        catch (Exception e)
        {
            _logger.Error("Failed to set up the contract board on the strategic map; its regions show no counts or pins", e);
        }
    }

    private static void Install(Scene scene)
    {
        var transforms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToList();
        // The map holds a second, inactive set of region notes; the shown set is the one whose container is active.
        var notes = transforms.Select(t => t.GetComponent<LocationNote>())
            .Where(n => n != null && n._content != null && n.transform.parent != null && n.transform.parent.gameObject.activeSelf)
            .ToList();
        // The crosshair of the notes' own map view; the tab holds a second, inactive one.
        var crosshair = notes.Count == 0 ? null : notes[0].transform.parent.parent.GetComponentInChildren<SelectedLocationLineRenderers>(true);
        if (crosshair == null || notes.Count == 0)
        {
            _logger.Warn($"The strategic map has no {(crosshair == null ? "crosshair (SelectedLocationLineRenderers)" : "region notes")}; it shows no contract counts or pins");
            return;
        }

        ListMissions(notes);
        var popup = transforms.Select(t => t.GetComponent<MissionPanelHandler>()).FirstOrDefault(p => p != null && p._locationSpecific);
        _view = ContractMapView.Create(notes, crosshair, popup);
    }

    // Lists the templates' missions that no region lists in the region of the listed mission nearest on the map.
    private static void ListMissions(List<LocationNote> notes)
    {
        var listed = notes.SelectMany(n => n._missions.Where(m => m != null && m.MapData != null).Select(m => (Note: n, Mission: m))).ToList();
        var places = listed.Select(l => (l.Note, Place(l.Mission))).ToList();
        var names = new HashSet<string>(listed.Select(l => l.Mission.name));
        foreach (var name in (ContractRules.Content?.Templates ?? []).Select(t => t.Mission).Where(names.Add))
        {
            var mission = MissionTemplates.Find(name);
            if (mission == null || mission.MapData == null || ContractMap.RegionOf(Place(mission), places) is not { } note)
                continue;
            note._missions.Add(mission);
            _logger.Info($"Listed mission '{name}' in region '{note.name}'");
        }
    }

    private static MapPoint Place(MissionData mission) => new(mission.MapData.MapLocation.x, mission.MapData.MapLocation.y);

    private static string Describe()
    {
        if (_view == null)
            return !Applies ? "off" : SessionFlow.InHub ? "not installed" : "not in the main game menu";

        var regions = string.Join(", ", _view.RegionCounts.Select(r => $"{r.Key} {r.Value}"));
        var pins = string.Join(", ", _view.Pins.Select(p => $"{p.Map} {p.Contracts.Count}{(p.Position == p.Location ? "" : " (moved)")}"));
        var vanilla = Object.FindObjectsByType<MissionSelector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
        return $"regions [{regions}]; pins [{pins}]; vanilla mission buttons {vanilla}; selected {ContractPopup.SelectedId ?? "none"}";
    }
}
