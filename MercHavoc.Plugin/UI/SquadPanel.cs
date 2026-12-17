using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Combat;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The squad strip of the mission HUD, docked to the bottom left without a panel
///     (<see cref="SquadStripLayout" />): the player's unit with its live chassis picture and the readout of its hull
///     and sections (<see cref="SectionHud" />, hosted here in place of the Damage plugin's own corner panel), then,
///     while squadmates are deployed, the game isn't paused and the mission hasn't ended for the player (the
///     squadmates stand down then), the "Squad" header with the "All" toggle, a card per squadmate with its
///     picture, order and condition, or that it was destroyed, and the follow / engage / hold buttons. Pressing a
///     squadmate's card addresses orders to it alone, pressing it again or "All" to all of them. The squad keys
///     (<see cref="SquadKeys" />, rebound in the game's key rebinding page) give the same orders, and the buttons show
///     them by the active layout's names. The player's weapons don't fire while the mouse pointer is over the squad
///     part, or while a press that began there is held; the squad part is shown only while that guard is applied.
/// </summary>
[Feature(FeatureName)]
internal sealed class SquadPanel : MonoBehaviour
{
    /// <summary>The self-check feature of the order panel and its fire guard.</summary>
    public const string FeatureName = "Squad order panel";

    private const float Frame = 2f;
    private static readonly Color Hover = new(1f, 1f, 1f, 0.14f);

    // The squad part's area on screen in GUI pixels (origin top left), empty while it isn't drawn.
    private static Rect _screenRect;
    private static bool _pressBegunOver;
    private static int _shootFramesSkipped;

    private readonly HudCache _cache = new();
    private readonly HudCache _buttonEdges = new();
    private readonly Dictionary<string, float> _hullWidths = new();
    private readonly Dictionary<InputAction, string> _keyNames = new();
    private (int? PlayerLines, int Squadmates, SquadStripLayout Layout)? _strip;
    private ILogger _logger = null!;
    private ConfigEntry<bool> _shown = null!;
    private Action? _pending;
    private GuiGuard _guard = null!;

    public static void Create(ILogger logger, ConfigFile config)
    {
        if (!SquadDeployment.IsAvailable)
            return;

        var host = new GameObject("MercHavoc.SquadPanel") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        var panel = host.AddComponent<SquadPanel>();
        panel.useGUILayout = false;
        DebugState.Register("squad-panel-shoot-frames-skipped", () => _shootFramesSkipped);
        SectionHud.HostedWhile = () => true;
        panel._logger = logger;
        panel._guard = new GuiGuard(logger, "the squad strip", panel.Draw);
        InputSystem.onActionChange += (_, change) =>
        {
            if (change == InputActionChange.BoundControlsChanged)
                panel._keyNames.Clear();
        };
        panel._shown = config.Bind("Squad", "OrderPanel", true,
            "Show the squadmates and their order buttons in the mission HUD's squad strip. The order keys work either way.");
    }

    // Squadmates take orders while deployed, the game runs (a paused game is in a menu) and they haven't stood down.
    private static bool Active => Time.timeScale > 0f && SquadDeployment.Deployed.Any(d => !d.Ally.IsStoodDown);

    /// <summary>
    ///     True while the mouse pointer is over the squad part of the strip, or the left button was pressed there and is
    ///     still held: the player's shoot input is skipped then. Called once per frame from the game's input update.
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
            if (SquadKeys.Follow.WasPressedThisFrame())
                SquadOrders.Give(AiOrder.Follow);
            else if (SquadKeys.Engage.WasPressedThisFrame())
                SquadOrders.Give(AiOrder.Engage);
            else if (SquadKeys.Hold.WasPressedThisFrame())
                SquadOrders.Give(AiOrder.Hold);
            else if (SquadKeys.AddressNext.WasPressedThisFrame())
                SquadOrders.AddressNext();
        }
        catch (Exception e)
        {
            _logger.Error("Could not give the squad an order", e);
        }
    }

    private void OnGUI() => _guard.Run();

    private void Draw()
    {
        var player = SectionHud.Shown ? PlayerView.Current() : null;
        var squad = _shown.Value && Active && Features.IsEnabled(typeof(SquadPanel)) ? SquadDeployment.Deployed.ToList() : [];
        if (squad.Count == 0)
            _keyNames.Clear();
        if (player == null && squad.Count == 0)
        {
            _screenRect = Rect.zero;
            return;
        }

        var (style, _) = MenuStyle.Begin();
        var strip = Strip(player == null ? null : player.Readout.Count, squad.Count);
        var repaint = Event.current.type == EventType.Repaint;
        if (player != null && strip.Player != null && repaint)
            DrawPlayer(style, strip.Player, player);
        if (squad.Count > 0)
            DrawSquad(style, strip, squad);

        if (repaint)
        {
            _cache.Draw();
            var scale = Screen.height / MenuStyle.ReferenceHeight;
            var top = strip.Header?.Y ?? strip.Bounds.Bottom;
            _screenRect = new Rect((float)strip.Bounds.X * scale, (float)top * scale, (float)strip.Bounds.Width * scale,
                (float)(strip.Bounds.Bottom - top) * scale);
        }

        if (_pending != null && repaint)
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

    private void DrawPlayer(MenuStyle style, StripCard card, PlayerView player)
    {
        player.DrawPicture(ToRect(card.Picture));
        var readout = player.Readout;
        var name = UnitBay.ActiveUnit?.ToString() ?? "";
        var text = ToRect(card.Text);
        var y = text.y + (text.height - (readout.Count + 1) * (float)SquadStripLayout.LineHeight) / 2;
        _cache.Text(Line(text, ref y), name, style.HudName, Color.white);
        foreach (var line in readout)
        {
            var rect = Line(text, ref y);
            _cache.Text(rect, line.Label, style.HudText, Color.white);
            _cache.Text(rect, line.Value, style.HudValue, SectionHud.ColorOf(line.Shade));
        }
    }

    private void DrawSquad(MenuStyle style, SquadStripLayout strip, IReadOnlyList<(int UnitId, AiVehicle Ally)> squad)
    {
        var addressed = SquadOrders.Addressed;
        if (Event.current.type == EventType.Repaint)
        {
            DrawButtonEdges(strip);
            _cache.Text(ToRect(strip.Header!), "Squad", style.HudName, MenuStyle.AccentColor);
        }
        if (Button(style, ToRect(strip.All!), $"All ({KeyName(SquadKeys.AddressNext)})", addressed == null))
            _pending = () => SquadOrders.Address(null);

        var company = ActiveOutfit.Company;
        for (var i = 0; i < squad.Count; i++)
        {
            var (unitId, ally) = squad[i];
            var name = company?.Units.FirstOrDefault(u => u.Id == unitId)?.ToString() ?? $"#{unitId}";
            var card = strip.Squadmates[i];
            var destroyed = ally.Status.Destroyed;
            if (Event.current.type == EventType.Repaint)
                DrawSquadmate(style, card, ally, name, addressed == unitId, destroyed);
            GUI.enabled = !destroyed;
            if (MenuButton.Draw(ToRect(card.Card), name))
                _pending = () => SquadOrders.Address(addressed == unitId ? null : unitId);
            GUI.enabled = true;
        }

        DrawOrder(style, strip.Orders[0], AiOrder.Follow, SquadKeys.Follow);
        DrawOrder(style, strip.Orders[1], AiOrder.Engage, SquadKeys.Engage);
        DrawOrder(style, strip.Orders[2], AiOrder.Hold, SquadKeys.Hold);
    }

    // A squadmate's card: an accent bar on the left while orders go to it alone, a light wash under the pointer.
    private void DrawSquadmate(MenuStyle style, StripCard card, AiVehicle ally, string name, bool addressed, bool destroyed)
    {
        var rect = ToRect(card.Card);
        if (!destroyed && rect.Contains(Event.current.mousePosition))
            HudPaint.Fill(rect, Hover);
        if (addressed)
            HudPaint.Fill(new Rect(rect.x - 8, rect.y, 4, rect.height), MenuStyle.AccentColor);

        var vehicle = ally.GetComponent<SectionedVehicle>();
        if (vehicle != null)
            SectionHud.DrawPicture(ToRect(card.Picture), vehicle, false);
        else if (ally.Loadout != null && ally.Loadout.SelectedVehicleItem is { } item)
            SectionHud.DrawPicture(ToRect(card.Picture), item.UnlockGuid, ally.Loadout, ally.Status.HealthFraction, [], false);

        var text = ToRect(card.Text);
        var y = text.y + (text.height - SquadStripLayout.SquadLines * (float)SquadStripLayout.LineHeight) / 2;
        _cache.Text(Line(text, ref y), name, style.HudName, destroyed ? MenuStyle.MutedColor : addressed ? MenuStyle.AccentColor : Color.white);
        if (destroyed)
        {
            _cache.Text(Line(text, ref y), "Destroyed", style.HudText, MenuStyle.ErrorColor);
            return;
        }

        _cache.Text(Line(text, ref y), Formats.Capitalised(ally.State), style.HudText, MenuStyle.MutedColor);
        var status = ally.Status;
        var hull = vehicle != null ? SectionHud.Hull(vehicle) : status.HealthFraction;
        var line = Line(text, ref y);
        var hullText = $"Hull {Percentages.Whole(hull)}";
        _cache.Text(line, hullText, style.HudText, SectionHud.ColorOf(DamageShades.Of(hull)));
        var armorX = HullWidth(style, hullText);
        _cache.Text(new Rect(line.x + armorX, line.y, line.width - armorX, line.height), $"Armor {Percentages.Whole(status.ArmorFraction)}", style.HudText,
            MenuStyle.MutedColor);
    }

    private void DrawOrder(MenuStyle style, StripBox box, AiOrder order, InputAction key)
    {
        if (Button(style, ToRect(box), $"{order} ({KeyName(key)})", false))
            _pending = () => SquadOrders.Give(order);
    }

    // The dark edge around each button, drawn before the buttons as it lies under their fills.
    private void DrawButtonEdges(SquadStripLayout strip)
    {
        ButtonEdge(strip.All!);
        foreach (var box in strip.Orders)
            ButtonEdge(box);

        _buttonEdges.Draw();
    }

    private void ButtonEdge(StripBox box)
    {
        var rect = ToRect(box);
        _buttonEdges.Frame(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), HudPaint.Outline, 1);
    }

    // A HUD button: a dark edge (DrawButtonEdges), a white frame, filled white with dark text while selected, washed under the pointer.
    private bool Button(MenuStyle style, Rect rect, string label, bool selected)
    {
        if (Event.current.type == EventType.Repaint)
        {
            if (selected)
                HudPaint.Fill(rect, Color.white);
            else if (rect.Contains(Event.current.mousePosition))
                HudPaint.Fill(rect, Hover);
            _cache.Frame(rect, Color.white, Frame);
            if (selected)
                _cache.Text(rect, label, style.HudButton, Color.black, 0);
            else
                _cache.Text(rect, label, style.HudButton, Color.white);
        }

        return MenuButton.Draw(rect, label);
    }

    // A squad key's name as its button shows it, read again once the bindings change or the squad part was hidden
    // (the key rebinding page is in a menu, which hides it).
    private string KeyName(InputAction action)
    {
        if (!_keyNames.TryGetValue(action, out var name))
            _keyNames[action] = name = SquadKeys.KeyOf(action);
        return name;
    }

    // The strip's layout, laid out again only when the player's lines or the squad change.
    private SquadStripLayout Strip(int? playerLines, int squadmates)
    {
        if (_strip is not { } strip || strip.PlayerLines != playerLines || strip.Squadmates != squadmates)
            _strip = strip = (playerLines, squadmates, SquadStripLayout.Of(MenuStyle.ReferenceHeight, playerLines, squadmates));
        return strip.Layout;
    }

    // The width of a hull text with the gap after it, measured once per text: measuring lays the text out.
    private float HullWidth(MenuStyle style, string hullText)
    {
        if (!_hullWidths.TryGetValue(hullText, out var width))
            _hullWidths[hullText] = width = style.HudText.CalcSize(new GUIContent(hullText + "  ")).x;
        return width;
    }

    // The next text line of a card, moving y down a line.
    private static Rect Line(Rect text, ref float y)
    {
        var line = new Rect(text.x, y, text.width, (float)SquadStripLayout.LineHeight);
        y += (float)SquadStripLayout.LineHeight;
        return line;
    }

    // The player's unit as the strip shows it: with weapon sections, or without them (a chassis with no weapon mounts).
    private sealed class PlayerView(SectionedVehicle? vehicle, string chassis, PlayerLoadoutData loadout, double hull)
    {
        public IReadOnlyList<ReadoutLine> Readout { get; } =
            vehicle != null ? SectionHud.Readout(vehicle) : SectionReadout.Of(hull, []);

        public void DrawPicture(Rect box)
        {
            if (vehicle != null)
                SectionHud.DrawPicture(box, vehicle, true);
            else
                SectionHud.DrawPicture(box, chassis, loadout, hull, [], true);
        }

        public static PlayerView? Current()
        {
            if (SectionDamage.Player is { } sectioned && sectioned.Pooled != null)
                return new PlayerView(sectioned, sectioned.Chassis, sectioned.Loadout, SectionHud.Hull(sectioned));
            if (UnitSections.Unsectioned is not { } plain || plain.Vehicle == null || plain.Loadout == null || plain.Loadout.SelectedVehicleItem == null)
                return null;
            var hit = plain.Vehicle.GetComponentInChildren<HitHandler>();
            var pooled = hit == null ? null : hit._healthHandler;
            return pooled == null ? null : new PlayerView(null, plain.Loadout.SelectedVehicleItem.UnlockGuid, plain.Loadout, SectionHud.Hull(pooled));
        }
    }

    private static Rect ToRect(StripBox box) => new((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height);
}
