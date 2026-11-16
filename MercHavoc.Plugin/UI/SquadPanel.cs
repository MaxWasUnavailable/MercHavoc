using System;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using UnityEngine.InputSystem;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The in-mission order panel of the squad, on the right edge of the screen while lancemates are deployed in merc
///     mode, the game isn't paused and the mission hasn't ended for the player (the lancemates stand down then): each
///     lancemate with its order, health and armor, or that it was destroyed; a button per lancemate to address orders to
///     it alone (or to all again), and follow / engage / hold buttons. Keys (config <c>[Squad]</c>, defaults Z, X, C and
///     V to address the next lancemate) give the same orders; the game binds none of them. The player's weapons don't
///     fire while the mouse pointer is over the panel, or while a press that began there is held; the panel is shown
///     only while that guard is applied.
/// </summary>
[Feature(FeatureName)]
internal sealed class SquadPanel : MonoBehaviour
{
    /// <summary>The self-check feature of the order panel and its fire guard.</summary>
    public const string FeatureName = "Squad order panel";

    private const float Width = 520f;
    private const float Margin = 16f;
    private const float Top = 300f;
    private const float NameWidth = 240f;

    private ILogger _logger = null!;
    private ConfigEntry<bool> _shown = null!;
    private ConfigEntry<KeyboardShortcut> _follow = null!;
    private ConfigEntry<KeyboardShortcut> _engage = null!;
    private ConfigEntry<KeyboardShortcut> _hold = null!;
    private ConfigEntry<KeyboardShortcut> _next = null!;
    private Action? _pending;

    // The panel's area on screen in GUI pixels (origin top left), empty while it isn't drawn.
    private static Rect _screenRect;
    private static bool _pressBegunOver;
    private static int _shootFramesSkipped;

    public static void Create(ILogger logger, ConfigFile config)
    {
        if (!SquadDeployment.IsAvailable)
            return;

        var host = new GameObject("MercHavoc.SquadPanel") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        var panel = host.AddComponent<SquadPanel>();
        DebugState.Register("squad-panel-shoot-frames-skipped", () => _shootFramesSkipped);
        panel._logger = logger;
        panel._shown = config.Bind("Squad", "OrderPanel", true, "Show the squad's order panel in missions with lancemates. The order keys work either way.");
        panel._follow = config.Bind("Squad", "FollowKey", new KeyboardShortcut(KeyCode.Z), "Orders the addressed lancemates to follow.");
        panel._engage = config.Bind("Squad", "EngageKey", new KeyboardShortcut(KeyCode.X), "Orders the addressed lancemates to engage.");
        panel._hold = config.Bind("Squad", "HoldKey", new KeyboardShortcut(KeyCode.C), "Orders the addressed lancemates to hold.");
        panel._next = config.Bind("Squad", "AddressNextKey", new KeyboardShortcut(KeyCode.V), "Addresses orders to the next lancemate, after the last one to all.");
    }

    // Lancemates take orders while deployed in merc mode, the game runs (a paused game is in a menu) and they haven't stood down.
    private static bool Active => MercMode.State.IsActive && Time.timeScale > 0f && SquadDeployment.Deployed.Any(d => !d.Ally.IsStoodDown);

    /// <summary>
    ///     True while the mouse pointer is over the panel, or the left button was pressed there and is still held: the
    ///     player's shoot input is skipped then. Called once per frame from the game's input update.
    /// </summary>
    public static bool HoldsPointer()
    {
        var mouse = Mouse.current;
        if (mouse == null)
            return false;

        var position = mouse.position.ReadValue();
        var over = _screenRect.Contains(new Vector2(position.x, Screen.height - position.y));
        if (!mouse.leftButton.isPressed)
            _pressBegunOver = false;
        else if (mouse.leftButton.wasPressedThisFrame)
            _pressBegunOver = over;

        var holds = over || _pressBegunOver;
        if (holds)
            _shootFramesSkipped++;
        return holds;
    }

    private void Update()
    {
        if (!Active)
            return;

        try
        {
            if (_follow.Value.IsDown())
                SquadOrders.Give(AllyOrder.Follow);
            else if (_engage.Value.IsDown())
                SquadOrders.Give(AllyOrder.Engage);
            else if (_hold.Value.IsDown())
                SquadOrders.Give(AllyOrder.Hold);
            else if (_next.Value.IsDown())
                SquadOrders.AddressNext();
        }
        catch (Exception e)
        {
            _logger.Error("Could not give the squad an order", e);
        }
    }

    private void OnGUI()
    {
        if (!_shown.Value || !Active || !Features.IsEnabled(typeof(SquadPanel)))
        {
            _screenRect = Rect.zero;
            return;
        }

        var (style, screenWidth) = MenuStyle.Begin();
        var area = new Rect(screenWidth - Width - Margin, Top, Width, MenuStyle.ReferenceHeight - Top);
        GUILayout.BeginArea(area);
        GUILayout.BeginVertical(style.Panel);
        DrawLancemates(style);
        GUILayout.Space(6);
        DrawOrders(style);
        GUILayout.EndVertical();
        if (Event.current.type == EventType.Repaint)
        {
            var panel = GUILayoutUtility.GetLastRect();
            var scale = Screen.height / MenuStyle.ReferenceHeight;
            _screenRect = new Rect((area.x + panel.x) * scale, (area.y + panel.y) * scale, panel.width * scale, panel.height * scale);
        }

        GUILayout.EndArea();

        if (_pending != null && Event.current.type == EventType.Repaint)
        {
            var pending = _pending;
            _pending = null;
            try
            {
                pending();
            }
            catch (Exception e)
            {
                _logger.Error("Could not give the squad an order", e);
            }
        }
    }

    private void DrawLancemates(MenuStyle style)
    {
        var addressed = SquadOrders.Addressed;
        GUILayout.BeginHorizontal();
        GUILayout.Label("Squad", style.Heading);
        GUILayout.FlexibleSpace();
        if (MenuButton.Draw($"All ({_next.Value})", addressed == null ? style.SelectedTab : style.Button))
            _pending = () => SquadOrders.Address(null);
        GUILayout.EndHorizontal();

        var company = ActiveOutfit.Company;
        foreach (var (unitId, ally) in SquadDeployment.Deployed)
        {
            var name = company?.Units.FirstOrDefault(u => u.Id == unitId)?.ToString() ?? $"#{unitId}";
            var status = ally.Status;
            GUILayout.BeginHorizontal();
            GUI.enabled = !status.Destroyed;
            if (MenuButton.Draw(name, addressed == unitId ? style.SelectedTab : style.Button, GUILayout.Width(NameWidth)))
                _pending = () => SquadOrders.Address(addressed == unitId ? null : unitId);
            GUI.enabled = true;
            GUILayout.BeginVertical();
            if (status.Destroyed)
            {
                GUILayout.Label("Destroyed", style.Error);
            }
            else
            {
                GUILayout.Label(ally.State, style.Label);
                GUILayout.Label($"Health {Percent(status.HealthFraction)}  Armor {Percent(status.ArmorFraction)}", style.Note);
            }

            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }
    }

    private void DrawOrders(MenuStyle style)
    {
        GUILayout.BeginHorizontal();
        DrawOrder(style, AllyOrder.Follow, _follow.Value);
        DrawOrder(style, AllyOrder.Engage, _engage.Value);
        DrawOrder(style, AllyOrder.Hold, _hold.Value);
        GUILayout.EndHorizontal();
    }

    private void DrawOrder(MenuStyle style, AllyOrder order, KeyboardShortcut key)
    {
        if (MenuButton.Draw($"{order} ({key})", style.Button))
            _pending = () => SquadOrders.Give(order);
    }

    private static string Percent(float fraction) => fraction.ToString("0%", CultureInfo.InvariantCulture);
}
