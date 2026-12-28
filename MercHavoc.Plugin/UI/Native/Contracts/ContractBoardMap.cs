using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Worlds;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The Strategic Map as the contract board, while missions run only as contracts
///     (<see cref="ContractOnlyMissions.Applies" />): the sectors with who holds them and how many contracts are played in
///     each, and a pin with the count on each map with contracts (<see cref="ContractMapView" />). A click on a sector's label
///     opens the popup that lists its contracts (<see cref="ContractPopup" />); one on a pin opens the popup of its sector with
///     its first contract selected.
/// </summary>
[Feature(FeatureName)]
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

    /// <summary>The sector <paramref name="contract" /> is played in, or null when its map has no place.</summary>
    internal static Sector? SectorOf(Contract contract) => OutfitWorld.World.SectorOf(contract.Map, contract.Layout);

    /// <summary>Lets the map take input, or not while the contract window covers it.</summary>
    internal static void SetInteractable(bool interactable)
    {
        if (_view != null)
            _view.Interactable = interactable;
    }

    /// <summary>Moves the map's crosshair to the map of <paramref name="contract" />.</summary>
    internal static void Point(Contract contract)
    {
        if (_view != null && _view.Crosshair != null && OutfitWorld.World.PlaceOf(contract.Map, contract.Layout) is { } place)
            _view.Crosshair.UpdateLineLocation((float)place.At.X, (float)place.At.Y);
    }

    /// <summary>Shows the sector with <paramref name="id" /> in <paramref name="state" /> until the menu is left, for testing.</summary>
    /// <exception cref="InvalidOperationException">The menu shows no strategic map.</exception>
    public static void Preview(string id, SectorState state)
    {
        if (_view == null)
            throw new InvalidOperationException("There is no strategic map here.");
        _view.Preview(id, state);
    }

    /// <summary>Opens the popup of pin <paramref name="index" />'s sector with the pin's first contract selected.</summary>
    /// <exception cref="InvalidOperationException">The map shows no such pin.</exception>
    public static void OpenPin(int index)
    {
        if (index < 0 || index >= Pins.Count)
            throw new InvalidOperationException($"The map shows {Pins.Count} pin(s).");
        Open(Pins[index]);
    }

    internal static void Open(ContractPin pin)
    {
        var first = OutfitContracts.Board()[pin.Contracts[0]];
        Open(SectorOf(first)!, first.Id);
    }

    /// <summary>Opens the popup with the contracts in <paramref name="sector" />, the one with id <paramref name="selected" /> or the first selected.</summary>
    /// <exception cref="InvalidOperationException">The map has no popup.</exception>
    internal static void Open(Sector sector, string? selected = null)
    {
        var popup = _view == null ? null : _view.Popup;
        if (popup == null)
            throw new InvalidOperationException("The strategic map has no region popup.");
        ContractPopup.Prepare(sector, selected);
        popup.BuildMapPanel(OutfitContracts.Board().Where(c => SectorOf(c) == sector).Select(c => MissionTemplates.Find(c.Mission)).OfType<MissionData>().Distinct().ToList());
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
            _logger.Error("Failed to set up the contract board on the strategic map; it shows no sectors or pins", e);
        }
    }

    private static void Install(Scene scene)
    {
        var transforms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToList();
        // The map holds a second, inactive set of region notes; the shown set is the one whose container is active.
        var note = transforms.Select(t => t.GetComponent<LocationNote>())
            .FirstOrDefault(n => n != null && n._content != null && n.transform.parent != null && n.transform.parent.gameObject.activeSelf);
        // The crosshair of the notes' own map view; the tab holds a second, inactive one.
        var crosshair = note == null ? null : note.transform.parent.parent.GetComponentInChildren<SelectedLocationLineRenderers>(true);
        if (note == null || crosshair == null)
        {
            _logger.Warn($"The strategic map has no {(note == null ? "region notes" : "crosshair (SelectedLocationLineRenderers)")}; it shows no sectors or pins");
            return;
        }

        var popup = transforms.Select(t => t.GetComponent<MissionPanelHandler>()).FirstOrDefault(p => p != null && p._locationSpecific);
        _view = ContractMapView.Create(note, crosshair, popup);
    }

    private static string Describe()
    {
        if (_view == null)
            return !Applies ? "off" : SessionFlow.InHub ? "not installed" : "not in the main game menu";

        var sectors = string.Join(", ", _view.Contracts.Select(r => $"{r.Key} {r.Value}"));
        var pins = string.Join(", ", _view.Pins.Select(p => $"{p.Map} {p.Contracts.Count}{(p.Position == p.Location ? "" : " (moved)")}"));
        var vanilla = Object.FindObjectsByType<MissionSelector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
        return $"sectors [{sectors}]; pins [{pins}]; vanilla mission buttons {vanilla}; selected {ContractPopup.SelectedId ?? "none"}";
    }
}
