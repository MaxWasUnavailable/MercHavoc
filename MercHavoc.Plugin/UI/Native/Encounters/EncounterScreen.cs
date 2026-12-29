using System;
using System.Collections.Generic;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Encounters;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Contracts;
using MercHavoc.Plugin.UI.Native.Hub;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.Worlds;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Bay = MercHavoc.Plugin.Units.UnitBay;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Encounters;

/// <summary>
///     The encounter window: a <see cref="ModalScreen" /> over the main game menu, opened while an encounter waits for a
///     choice (<see cref="OutfitEncounters.View" />), over the map on a trip and over the Timeline while the outfit waits, so
///     one that waited in the save shows as the menu has loaded. It closes with the button under what came of the choice,
///     and by itself when the choice is made elsewhere. The page under it stays as it is until then.
/// </summary>
/// <remarks>
///     <para>
///         Escape opens the game's menu in front of it. A choice is made with the pointer, with its number, or with the arrow
///         keys or the gamepad's stick and Submit; nothing has the focus until one of them moves it. Presses in the first
///         moment after the page changed do nothing, as they were meant for what showed before.
///     </para>
///     <para>
///         If it can't open or be built, the encounter is dropped without a choice and no more come up until the game is
///         restarted, as nothing else can be done while one waits. If that can't be written, it goes on waiting and is tried
///         again when the menu next loads.
///     </para>
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._escapeMenuManager))]
internal sealed class EncounterScreen : ModalScreen
{
    internal const string FeatureName = "Encounter window";
    private const float SettleSeconds = 0.35f;
    private const string PageFailed = "The encounter can't be shown; see the log.";

    // Over the map beside the list of offers, and in the middle over the Timeline, in the same size.
    private static readonly Vector2 OnMapMin = new(0.1875f, 0.36f);
    private static readonly Vector2 OnMapMax = new(0.6641f, 0.87f);
    private static readonly Vector2 OnTimelineMin = new(0.2617f, 0.245f);
    private static readonly Vector2 OnTimelineMax = new(0.7383f, 0.755f);

    private static ILogger _logger = null!;
    private static EncounterScreen? _open;
    private static bool _arrived;

    // One that was dropped but still waits, as that couldn't be written.
    private static WaitingEncounter? _dropped;

    private EncounterView _encounter = null!;
    private AnsweredEncounter? _answered;
    private IReadOnlyList<Button> _choices = [];
    private Button? _close;
    private float _settled;
    private bool _changed;

    /// <summary>True while the window covers the main game menu.</summary>
    public static bool IsOpen => _open != null;

    protected override bool KeepsRefusalLine => false;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("encounter-window", () => _open == null ? "closed" : _open._answered == null ? "choices" : "outcome");
        if (!Features.IsEnabled(typeof(EncounterScreen)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; no encounters come up, and one that waits is answered with 'merc encounter answer <n>'");
            return;
        }

        OutfitEncounters.RollsInPlay = true;
        MenuTabs.Installed += () => (_arrived, _dropped) = (true, null);
        var host = new GameObject("MercHavoc.EncounterWatch") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<Watch>();
    }

    private static void ShowIfWaiting()
    {
        if (_open != null || !MenuTabs.IsInstalled)
            return;
        if (OutfitEncounters.Waiting is not { } waits)
        {
            _arrived = false;
            return;
        }

        if (waits == _dropped || AnyOpen || (Bay.IsAvailable && BuilderPanel.IsOpen()))
            return;

        try
        {
            var encounter = OutfitEncounters.View!;
            var waiting = encounter.Moment == EncounterMoment.Waiting;
            if (_arrived)
                MenuTabs.Select(waiting ? MenuTab.Hub : MenuTab.Map, waiting ? TimelinePage.Name : null);
            var onMap = MenuTabs.Shown == MenuTab.Map;
            _open = Open<EncounterScreen>("MercHavoc.Encounter", onMap ? OnMapMin : OnTimelineMin, onMap ? OnMapMax : OnTimelineMax, _logger,
                screen => screen._encounter = encounter, underMenu: EscapeMenus.Of(MenuTabs.Canvas!));
            UiAnimation.FadeIn(_open);
        }
        catch (Exception e)
        {
            _open = null;
            Drop("can't be shown", e);
        }
        finally
        {
            _arrived = false;
        }
    }

    private static void Drop(string reason, Exception e)
    {
        _logger.Error($"The encounter {reason}; it is dropped, and no more come up until the game is restarted", e);
        Dismiss();
    }

    // Without a choice, and no more come up.
    private static void Dismiss()
    {
        OutfitEncounters.RollsInPlay = false;
        OutfitEncounters.Keep(null);
        _dropped = OutfitEncounters.Waiting;
    }

    protected override void Build(PageContext context)
    {
        _settled = Time.unscaledTime + SettleSeconds;
        if (_answered == null)
        {
            _choices = EncounterPage.BuildChoices(context.Root, _encounter, Pick);
            return;
        }

        _choices = [];
        _close = EncounterPage.BuildOutcome(context.Root, _encounter, _answered, Continue);
        Focus();
    }

    protected override void BuildFallback(RectTransform root)
    {
        _choices = [];
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, PageFailed, NativeWidgets.RefusalColor);
        _close = ContractWindow.FooterButton(NativeWidgets.Row(column, expandWidth: false), "Continue", () =>
        {
            if (_answered == null)
                Dismiss();
            Close();
        });
    }

    protected override void OnBuildFailed(Exception e)
    {
        if (_answered == null)
            Drop("can't be built", e);
        else
            base.OnBuildFailed(e);
    }

    protected override void OnClosed()
    {
        _open = null;
        ContractBoardMap.Halt();
    }

    // A number key and Submit can both pick in one frame, before the page shows the outcome; the first one counts.
    private void Pick(int index)
    {
        if (IsSettled && _answered == null)
            Run(() => _answered = OutfitEncounters.Answer(index));
    }

    private void Continue()
    {
        if (IsSettled)
            Close();
    }

    private bool IsSettled => Time.unscaledTime >= _settled;

    private bool Covered => SharesTheMenu || (EscapeMenu != null && EscapeMenu.PanelOpen);

    private void Focus()
    {
        var control = _choices.Count > 0 ? _choices[0] : _close;
        if (EventSystem.current != null && control != null && !Covered)
            EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    private void Update()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;
        if (Covered)
        {
            var focused = eventSystem.currentSelectedGameObject;
            if (focused != null && focused.transform.IsChildOf(transform))
                eventSystem.SetSelectedGameObject(null);
            return;
        }

        NavigationKeys.Drive(transform, Focus);
        if (NumberPressed() is { } number && number < _choices.Count)
            _choices[number].onClick.Invoke();
    }

    protected override void LateUpdate()
    {
        if (_changed && _answered == null && OutfitEncounters.Waiting == null)
        {
            Close();
            return;
        }

        _changed = false;
        base.LateUpdate();
    }

    private void OnChanged() => _changed = true;

    private void OnEnable() => OutfitEncounters.Changed += OnChanged;

    private void OnDisable()
    {
        OutfitEncounters.Changed -= OnChanged;
        if (_open == this)
            _open = null;
    }

    // The number key pressed in this frame, from 0, or null.
    private static int? NumberPressed()
    {
        if (Keyboard.current is not { } keyboard)
            return null;
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
            return 0;
        if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
            return 1;
        return keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame ? 2 : null;
    }

    private sealed class Watch : MonoBehaviour
    {
        private void Update() => ShowIfWaiting();
    }
}
