using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.Worlds;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The Strategic Map as the contract board, while missions run only as contracts
///     (<see cref="ContractOnlyMissions.Applies" />): the sectors with who holds them and the board's offers, as pins on the map
///     and as a list beside it (<see cref="ContractMapView" />). Details of the selected one opens its contract over the map
///     (<see cref="ContractWindow" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler._locationSpecific))]
[RequiresMember(typeof(MissionPanelHandler), nameof(MissionPanelHandler._content))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._gridRenderer))]
[RequiresMember(typeof(SelectedLocationLineRenderers), nameof(SelectedLocationLineRenderers.UpdateLineLocation))]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._escapeMenuManager))]
internal static class ContractBoardMap
{
    internal const string FeatureName = "Contract board map";

    private static ILogger _logger = null!;
    private static ContractMapView? _view;
    private static MissionPanelHandler? _popup;
    private static ContractWindow? _window;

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
    public static IReadOnlyList<OfferPin> Pins => _view != null ? _view.Pins : [];

    /// <summary>The offers of the list shown, as sorted, or none.</summary>
    public static IEnumerable<BoardOffer> Offers => _view != null ? _view.Offers : [];

    /// <summary>The map's crosshair, whose rect the map covers, or null when the menu shows no strategic map.</summary>
    public static SelectedLocationLineRenderers? Crosshair => _view != null ? _view.Crosshair : null;

    /// <summary>The id of the contract selected on the map, or null.</summary>
    public static string? SelectedId => _view != null ? _view.SelectedId : null;

    /// <summary>Whether the contract window covers the map.</summary>
    public static bool WindowOpen => _window != null && _window.IsOpen;

    /// <summary>Selects the offer with the id <paramref name="contractId" />, or none for null.</summary>
    /// <exception cref="InvalidOperationException">The menu shows no strategic map.</exception>
    public static void Select(string? contractId)
    {
        if (_view == null)
            throw new InvalidOperationException("There is no strategic map here.");
        _view.Select(contractId);
    }

    /// <summary>Opens the window with the contract with the id <paramref name="contractId" />; a failure shows under the list.</summary>
    internal static void ShowDetails(string contractId) => Try(() => Open(contractId));

    /// <summary>
    ///     Goes on with the accepted contract: the walker moves on to it, or on arrival the squad selection opens. A trip on
    ///     which the funds don't cover an upkeep is asked about in the contract's window first.
    /// </summary>
    internal static void GoOn() => Try(() =>
    {
        var journey = OutfitWorld.Journey ?? throw new InvalidOperationException("No contract is accepted.");
        if (journey.HasArrived(ActiveOutfit.Company!.Date))
            SquadSelection.Begin();
        else if (OutfitContracts.BankruptingUpkeep(journey.ContractId) == null)
            Travel();
        else
            Open(journey.ContractId).AskToGoOn();
    });

    /// <summary>Lets the walker on the map move on to the accepted contract.</summary>
    internal static void Travel()
    {
        if (_view != null)
            _view.Travel();
    }

    /// <summary>Shows the map anew after the accepted contract changed, with the walker standing still.</summary>
    internal static void Halt()
    {
        if (_view != null)
            _view.Halt();
    }

    private static ContractWindow Open(string contractId)
    {
        if (_window == null)
            _window = _popup == null
                ? throw new InvalidOperationException("The contract can't be shown.")
                : ContractWindow.Create((RectTransform)_popup._content.transform, GridOf(_popup));
        _window.Open(contractId);
        return _window;
    }

    private static void Try(Action action)
    {
        var refusal = MenuAction.Run(action, _logger);
        if (refusal != null && _view != null)
            _view.ShowNotice(refusal);
    }

    /// <summary>Shows <paramref name="message" /> on the open contract window, or else under the list; false when neither shows.</summary>
    internal static bool ShowNotice(string message)
    {
        if (WindowOpen)
        {
            _window!.Refuse(message);
            return true;
        }

        return _view != null && _view.isActiveAndEnabled && _view.ShowNotice(message);
    }

    /// <summary>Lets the map take input, or not while the contract window covers it.</summary>
    internal static void SetInteractable(bool interactable)
    {
        if (_view != null)
            _view.Interactable = interactable;
    }

    /// <summary>Gives the input back to the map, and the focus to its list when the map is what shows now.</summary>
    internal static void OnWindowClosed()
    {
        SetInteractable(true);
        if (_view != null && _view.isActiveAndEnabled)
            _view.Focus();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        _view = null;
        _popup = null;
        _window = null;
        if (scene.name != SessionFlow.HubScene || !Applies)
            return;

        try
        {
            Install(scene);
        }
        catch (Exception e)
        {
            _logger.Error("Failed to set up the contract board on the strategic map; it shows no sectors or offers", e);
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
            _logger.Warn($"The strategic map has no {(note == null ? "region notes" : "crosshair (SelectedLocationLineRenderers)")}; it shows no sectors or offers");
            return;
        }

        _popup = transforms.Select(t => t.GetComponent<MissionPanelHandler>()).FirstOrDefault(p => p != null && p._locationSpecific && p._content != null);
        if (_popup == null)
            _logger.Warn("The strategic map has no region popup; contracts can't be opened there");
        _view = ContractMapView.Create(note, crosshair);
    }

    private static UnityEngine.UI.Extensions.UIGridRenderer? GridOf(MissionPanelHandler popup)
    {
        var panel = popup.GetComponentInChildren<MissionInformationPanel>(true);
        return panel == null ? null : panel._gridRenderer;
    }

    private static string Describe()
    {
        if (_view == null)
            return !Applies ? "off" : SessionFlow.InHub ? "not installed" : "not in the main game menu";

        var pins = string.Join(", ", _view.Pins.Select(p => p.Contract.Map));
        var vanilla = Object.FindObjectsByType<MissionSelector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
        return $"pins [{pins}]; vanilla mission buttons {vanilla}; selected {SelectedId ?? "none"}; window {(WindowOpen ? "open" : "closed")}";
    }
}
