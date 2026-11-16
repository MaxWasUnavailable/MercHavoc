using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Moves between the title screen and an outfit or vanilla session. A session starts from the title screen through
///     the game's own Continue loader, which shows the loading scene before the scene that creates the data managers.
///     Merc mode is entered once that load is under way, before any manager exists, and the load is turned back to the
///     title if it can't be. Returning to the title tears the managers down and leaves merc mode, so the next session
///     loads them afresh.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
[Feature(MercMode.FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel.loader))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._continueButton))]
internal static class SessionFlow
{
    internal const string TitleScene = "OpeningScreen";
    internal const string HubScene = "MainGameMenu";

    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static GameObject? _openingManagersToKeep;
    private static Slot? _pendingSlot;
    private static Company? _pendingCompany;

    public static bool OnTitleScreen => SceneManager.GetActiveScene().name == TitleScene;

    public static bool InHub => SceneManager.GetActiveScene().name == HubScene;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static IReadOnlyList<Slot> Slots() => _store.List();

    /// <summary>
    ///     Creates an outfit slot founded with the starting scenario <paramref name="scenarioId" /> (the default for
    ///     null) and starts it.
    /// </summary>
    public static Slot NewOutfit(string name, string? scenarioId = null)
    {
        RequireSessionStartable();
        RequireFeatures();
        if (!OutfitName.TryParse(name, out var outfitName))
            throw new InvalidOperationException($"Enter an outfit name of 1 to {OutfitName.MaxLength} characters.");

        var scenario = StartingScenarios.Resolve(scenarioId);
        var slot = _store.Create(outfitName!, scenario.Id, StartingScenarios.FoundingDocuments(scenario));

        _logger.Info($"Founded outfit '{slot.Metadata.Name}' in slot '{slot.Id}' with starting scenario '{scenario.Id}'");
        Continue(slot.Id);
        return slot;
    }

    /// <summary>
    ///     Starts the title screen's Continue load for <paramref name="slotId" />; merc mode is entered once the load is
    ///     under way. An outfit whose company can't be read, or that has ended, can't be continued.
    /// </summary>
    public static void Continue(SlotId slotId)
    {
        RequireSessionStartable();
        RequireFeatures();
        var slot = FindSlot(slotId);
        var company = PlayableCompany(slot, "continued");
        var loader = TitleContinueLoader()
                     ?? throw new InvalidOperationException("The title screen's Continue loader was not found.");

        _pendingSlot = slot;
        _pendingCompany = company;
        try
        {
            loader.LoadScene();
        }
        catch
        {
            _pendingSlot = null;
            _pendingCompany = null;
            throw;
        }

        _logger.Info($"Loading outfit '{slot.Metadata.Name}'");
    }

    /// <summary>Retires an outfit: it stays listed but can't be continued.</summary>
    public static void Retire(SlotId slotId)
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Outfits can only be retired from the title screen.");
        if (_pendingSlot != null)
            throw new InvalidOperationException("An outfit is loading; outfits can't be retired now.");
        var slot = FindSlot(slotId);
        var company = PlayableCompany(slot, "retired");
        company.Retire();
        _store.WriteCompany(slot.Id, company);
        _logger.Info($"Retired outfit '{slot.Metadata.Name}' on {company.Date} with {company.Funds} Scrip");
    }

    /// <summary>Deletes an outfit slot. The active slot can't be deleted.</summary>
    public static void Delete(SlotId slotId)
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Outfits can only be deleted from the title screen.");
        if (_pendingSlot != null)
            throw new InvalidOperationException("An outfit is loading; outfits can't be deleted now.");
        if (MercMode.State.Slot == slotId)
            throw new InvalidOperationException($"Slot '{slotId}' is active and can't be deleted.");
        if (!_store.Delete(slotId))
            throw new InvalidOperationException($"There is no outfit slot '{slotId}'.");

        _logger.Info($"Deleted outfit slot '{slotId}'");
    }

    /// <summary>
    ///     Refits the outfit's selected unit with what is fitted, saves the session's documents and the outfit's company
    ///     (merc mode only; vanilla saves on its own schedule),
    ///     tears down the data managers, leaves merc mode and loads the title screen.
    /// </summary>
    public static void ReturnToTitle()
    {
        if (!InHub)
            throw new InvalidOperationException("Returning to the title screen is only possible from the main game menu.");

        if (MercMode.State.IsActive)
        {
            UnitBay.CommitSafely();
            DataManagers.SaveDocuments();
            ActiveOutfit.Save();
        }

        LeaveToTitle();
    }

    private static void LeaveToTitle()
    {
        var roots = DataManagers.TearDown();
        if (!MercMode.TryExit())
            throw new InvalidOperationException("Merc mode could not be left; see the log.");

        ActiveOutfit.Stop();
        var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
        _openingManagersToKeep = sceneLoadManager != null ? sceneLoadManager.transform.root.gameObject : null;
        _logger.Info($"Returning to the title screen; tore down {roots} data manager root(s)");
        SceneManager.LoadScene(TitleScene);
    }

    private static void RequireSessionStartable()
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Outfits can only be started from the title screen.");
        if (_pendingSlot != null)
            throw new InvalidOperationException("An outfit is already loading.");
        if (DataManagers.AnyActive)
            throw new InvalidOperationException("Game data is still loaded; return to the title screen first.");
    }

    // An outfit is founded or continued only while the features it can't be played without are enabled.
    private static void RequireFeatures()
    {
        if (!MercMode.IsAvailable)
            throw new InvalidOperationException("Merc mode is unavailable; see the log.");
        if (!UnitBay.IsAvailable)
            throw new InvalidOperationException("Unit instances are unavailable; see the log.");
    }

    private static Slot FindSlot(SlotId slotId) =>
        _store.List().FirstOrDefault(s => s.Id == slotId) ?? throw new InvalidOperationException($"There is no outfit slot '{slotId}'.");

    // The slot's company if the outfit can be played on. A company that is missing or can't be read is refused before
    // a load starts, so a session never runs on a misread company.
    private static Company PlayableCompany(Slot slot, string action)
    {
        if (slot.CanContinue)
            return slot.Company.Company!;

        var failed = slot.Company.Failure != CompanyReadFailure.None;
        if (failed)
            _logger.Error($"Outfit '{slot.Metadata.Name}': {CompanyDocument.FileName} can't be read: {slot.Company.Detail}");
        throw new InvalidOperationException($"Outfit '{slot.Metadata.Name}' can't be {action}: {slot.Status}{(failed ? "; see the log" : "")}.");
    }

    private static SceneLoadHandler? TitleContinueLoader()
    {
        var panel = Object.FindObjectsByType<OpeningScreenButtonPanel>(FindObjectsSortMode.None)
            .FirstOrDefault(p => p._continueButton != null && p.loader != null);
        return panel != null ? panel.loader : null;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == TitleScene)
        {
            _pendingSlot = null;
            _pendingCompany = null;
            RemoveDuplicateOpeningManagers();
        }
        else if (_pendingSlot != null)
        {
            EnterPendingSlot();
        }
    }

    // Runs when the first scene of a Continue load has loaded. In the vanilla flow that is the loading scene, so no
    // data manager exists yet and all of them will load from the slot. If merc mode can't be entered, the managers must
    // not load from the vanilla save on the outfit's behalf: the pending scene switch is cancelled and the game returns
    // to the title.
    private static void EnterPendingSlot()
    {
        var slot = _pendingSlot!;
        var company = _pendingCompany;
        _pendingSlot = null;
        _pendingCompany = null;

        if (!MercMode.TryEnter(slot.Id.Value))
        {
            _logger.Error($"Could not enter merc mode for outfit '{slot.Metadata.Name}'; returning to the title screen");
            var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
            if (sceneLoadManager != null)
                sceneLoadManager.CancelInvoke();
            LeaveToTitle();
            return;
        }

        ActiveOutfit.Start(slot, company!);
        try
        {
            _store.MarkPlayed(slot.Id);
        }
        catch (Exception e)
        {
            _logger.Warn($"Could not update slot '{slot.Id}' metadata: {e.Message}");
        }
    }

    // The title scene creates the game's persistent opening managers (scene loading, Steam, settings). The game never
    // reloads it, so after a return to the title the fresh copies are disabled before they start and the originals
    // stay in charge.
    private static void RemoveDuplicateOpeningManagers()
    {
        if (_openingManagersToKeep == null)
            return;

        var duplicates = Object.FindObjectsByType<SceneLoadManager>(FindObjectsSortMode.None)
            .Select(manager => manager.transform.root.gameObject)
            .Where(root => root != _openingManagersToKeep)
            .Distinct()
            .ToList();
        foreach (var root in duplicates)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }

        _openingManagersToKeep = null;
        _logger.Info($"Title screen reloaded; removed {duplicates.Count} duplicate opening manager root(s)");
    }
}
