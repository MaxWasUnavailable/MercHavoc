using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Moves between the title screen and an outfit's session. A session starts from the title screen through the
///     game's own Continue loader, which shows the loading scene before the scene that creates the data managers. The
///     outfit's session (<see cref="OutfitSession" />) starts once that load is under way, before any manager exists,
///     and the load is turned back to the title if it can't. The session ends when the title screen loads, however it
///     was left (Exit to Title, the ended-outfit window or <c>merc title</c>, all through <see cref="ReturnToTitle" />):
///     the outfit is saved, the managers are torn down and the session ends, so the next session loads them afresh from
///     its own slot.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
[Feature(OutfitSession.FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel.loader))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._continueButton))]
internal static class SessionFlow
{
    internal const string TitleScene = "OpeningScreen";
    internal const string HubScene = "MainGameMenu";

    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static GameObject? _openingManagers;
    private static Slot? _pendingSlot;
    private static Company? _pendingCompany;

    public static bool OnTitleScreen => SceneManager.GetActiveScene().name == TitleScene;

    public static bool InHub => SceneManager.GetActiveScene().name == HubScene;

    /// <summary>True from a Continue load's start until the outfit's session starts or the load fails.</summary>
    public static bool Loading => _pendingSlot != null;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.quitting += OnQuitting;
        RememberOpeningManagers();
    }

    /// <summary>Raised after an outfit is retired or deleted.</summary>
    public static event Action? SlotsChanged;

    public static IReadOnlyList<Slot> Slots() => _store.List();

    /// <summary>
    ///     Creates an outfit slot founded with the starting scenario <paramref name="scenarioId" /> (the default for
    ///     null) and <paramref name="settings" /> (the defaults for null), its picks drawn from a new seed, without starting
    ///     it. The draw is logged with its seed.
    /// </summary>
    public static FoundedOutfit Found(string name, string? scenarioId = null, OutfitSettings? settings = null)
    {
        RequireSessionStartable();
        RequireFeatures();
        if (!OutfitName.TryParse(name, out var outfitName))
            throw new InvalidOperationException($"Enter an outfit name of 1 to {OutfitName.MaxLength} characters.");

        var scenario = StartingScenarios.Resolve(scenarioId);
        var seed = DateTime.UtcNow.Ticks;
        settings ??= OutfitSettingsContent.Catalog.Defaults();
        OutfitSettingsContent.Catalog.Complete(settings);
        var company = StartingScenarios.Found(scenario, seed, settings);
        var slot = _store.Create(outfitName!, scenario.Id, new Dictionary<string, object> { [CompanyDocument.FileName] = CompanyDocument.From(company) });
        var founded = new FoundedOutfit(slot, scenario, scenario.Roll(seed), company);

        var drawn = scenario.HasPicks ? $"; its picks drew {string.Join(", ", founded.Picks)}" : "";
        var chosen = string.Join(", ", settings.Values.Select(value => $"{value.Key}={value.Value}"));
        _logger.Info($"Founded outfit '{slot.Metadata.Name}' in slot '{slot.Id}' with starting scenario '{scenario.Id}', seed {seed}{drawn}; settings {chosen}");
        return founded;
    }

    /// <summary>
    ///     Starts the title screen's Continue load for <paramref name="slotId" />; the outfit's session starts once the
    ///     load is under way. An outfit whose company can't be read, or that has ended, can't be continued.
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

    /// <summary>Continues the most recently played outfit that can be continued and returns its slot.</summary>
    public static Slot ContinueLatest()
    {
        var slot = Slot.ToContinue(_store.List()) ?? throw new InvalidOperationException("There is no outfit to continue.");
        Continue(slot.Id);
        return slot;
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
        SlotsChanged?.Invoke();
    }

    /// <summary>Deletes an outfit slot. The active slot can't be deleted.</summary>
    public static void Delete(SlotId slotId)
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Outfits can only be deleted from the title screen.");
        if (_pendingSlot != null)
            throw new InvalidOperationException("An outfit is loading; outfits can't be deleted now.");
        if (OutfitSession.Slot == slotId)
            throw new InvalidOperationException($"Slot '{slotId}' is active and can't be deleted.");
        if (!_store.Delete(slotId))
            throw new InvalidOperationException($"There is no outfit slot '{slotId}'.");

        _logger.Info($"Deleted outfit slot '{slotId}'");
        SlotsChanged?.Invoke();
    }

    /// <summary>Loads the title screen from the main game menu, which ends the outfit's session.</summary>
    public static void ReturnToTitle()
    {
        if (!InHub)
            throw new InvalidOperationException("Returning to the title screen is only possible from the main game menu.");

        LoadTitle();
    }

    private static void LoadTitle()
    {
        _logger.Info("Returning to the title screen");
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
        if (!OutfitSession.IsAvailable)
            throw new InvalidOperationException("Outfits can't be loaded; see the log.");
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
            EndSession();
        }
        else if (_pendingSlot != null)
        {
            EnterPendingSlot();
        }
    }

    // Runs when the first scene of a Continue load has loaded. In the vanilla flow that is the loading scene, so no
    // data manager exists yet and all of them will load from the slot. If the session can't start, the managers must
    // not load at all: the pending scene switch is cancelled and the game returns to the title.
    private static void EnterPendingSlot()
    {
        var slot = _pendingSlot!;
        var company = _pendingCompany;
        _pendingSlot = null;
        _pendingCompany = null;

        if (!OutfitSession.TryStart(slot.Id.Value))
        {
            _logger.Error($"Could not start the session of outfit '{slot.Metadata.Name}'; returning to the title screen");
            var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
            if (sceneLoadManager != null)
                sceneLoadManager.CancelInvoke();
            LoadTitle();
            return;
        }

        ActiveOutfit.Start(slot, company!);
        ActiveOutfit.MarkPlayed(slot);
    }

    // Ends the outfit's session as the title screen loads, before its buttons are set up: saves the session while the
    // managers and the slot root are still there, then tears the managers down and ends the session, so the next
    // session can start even when the save failed. The first title load at startup has no session to end.
    private static void EndSession()
    {
        SaveSession();
        var roots = DataManagers.TearDown();
        if (!OutfitSession.TryEnd())
            _logger.Error("The outfit session could not be ended; no outfit can be started until the game is restarted");
        ActiveOutfit.Stop();
        NativeTemplates.Clear();
        if (roots > 0)
            _logger.Info($"Left the outfit's session; tore down {roots} data manager root(s)");
    }

    // Quitting the game from the main game menu (the escape menu's Quit Game, or closing the window) saves the session
    // as leaving it does. A mission's progress isn't saved on quitting: its contract settles only when it ends.
    private static void OnQuitting()
    {
        if (InHub)
            SaveSession();
    }

    // Cancels a pending refit and saves the session's documents and the company into the slot. Nothing is saved
    // without a session, as there is no save root; a failure is logged, never thrown.
    private static void SaveSession()
    {
        if (!OutfitSession.IsActive)
            return;

        try
        {
            UnitBay.RevertSafely();
            DataManagers.SaveDocuments();
            ActiveOutfit.Save();
        }
        catch (Exception e)
        {
            _logger.Error($"Could not save outfit '{ActiveOutfit.Name}'", e);
        }
    }

    // The title scene creates the game's persistent opening managers (scene loading, Steam, settings) on a
    // DontDestroyOnLoad root without checking for an existing one. The first root stays in charge; the copies a later
    // title load creates are disabled before they start.
    private static void RememberOpeningManagers()
    {
        if (_openingManagers != null)
            return;
        var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
        if (sceneLoadManager != null)
            _openingManagers = sceneLoadManager.transform.root.gameObject;
    }

    private static void RemoveDuplicateOpeningManagers()
    {
        RememberOpeningManagers();
        var duplicates = Object.FindObjectsByType<SceneLoadManager>(FindObjectsSortMode.None)
            .Select(manager => manager.transform.root.gameObject)
            .Where(root => root != _openingManagers)
            .Distinct()
            .ToList();
        foreach (var root in duplicates)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }

        if (duplicates.Count > 0)
            _logger.Info($"Title screen reloaded; removed {duplicates.Count} duplicate opening manager root(s)");
    }
}

/// <summary>An outfit just founded: its slot, its starting scenario and its start as drawn, with its company's pilots.</summary>
internal sealed class FoundedOutfit(Slot slot, StartingScenario scenario, ScenarioRoll roll, Company company)
{
    public Slot Slot { get; } = slot;

    public StartingScenario Scenario { get; } = scenario;

    /// <summary>The outfit's start as drawn, with what the picks drew.</summary>
    public ScenarioStart Start { get; } = ScenarioStart.Drawn(roll, company.Pilots.Pilots);

    /// <summary>What the picks drew, one line per unit, item or damaged section; empty for a scenario without picks.</summary>
    public IReadOnlyList<string> Picks { get; } = StartingScenarios.DescribePicks(roll);
}
