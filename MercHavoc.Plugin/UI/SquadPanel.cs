using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Combat;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage;
using MercHavoc.Damage.Core;
using MercHavoc.Damage.Hud;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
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
///     picture, name with its pilot's callsign beside it, order with its stance, and condition, or that it was destroyed, and the follow / engage / hold buttons. Pressing a
///     squadmate's card addresses orders to it alone, pressing it again or "All" to all of them. While escorted units are
///     on their way (<see cref="EscortGroup" />), the escort's row shows a pip per unit (its shade, a blink while it takes
///     damage, home or lost) and whether they come or wait, how many are home and lost and the meters the lead has to go,
///     two lines for any number of units, and while their destination is off the screen it is marked at the screen's edge
///     (<see cref="DestinationEdge" />); pressing the row addresses orders to the escort as one, which follows or holds and
///     doesn't engage, and takes no order while stranded, and the "All" button then reads "Escort". The squad keys (<see cref="SquadKeys" />, rebound in the game's key rebinding page) give the same
///     orders, the next-squadmate key cycles through the squadmates and the escort (<see cref="OrderAddressing" />), and the
///     buttons show them by the active layout's names. The escort is read ten times a second. The player's weapons don't fire while the mouse pointer is over the squad
///     part, or while a press that began there is held; the squad part is shown only while that guard is applied.
/// </summary>
[Feature(FeatureName)]
internal sealed class SquadPanel : MonoBehaviour
{
    /// <summary>The self-check feature of the order panel and its fire guard.</summary>
    public const string FeatureName = "Squad order panel";

    private const float Frame = 2f;
    private const float EscortReadSeconds = 0.1f;
    private const float FlashBlinkSeconds = 0.3f;
    private const float PipCell = 3f;
    private const float TitleGap = 8f;
    private const string EscortTitle = "Escort";
    private static readonly Color Hover = new(1f, 1f, 1f, 0.14f);

    // The cells of a home pip's check and a lost pip's cross, on a grid of PipCell squares inside the pip's border.
    private static readonly Vector2[] CheckCells = [new(0, 1), new(1, 2), new(2, 1), new(3, 0)];
    private static readonly Vector2[] CrossCells = [new(0, 0), new(3, 0), new(1, 1), new(2, 1), new(1, 2), new(2, 2), new(0, 3), new(3, 3)];

    // The squad part's area on screen in GUI pixels (origin top left), empty while it isn't drawn.
    private static Rect _screenRect;
    private static StripBox? _bounds;
    private static int _drawnFrame = -2;
    private static bool _pressBegunOver;
    private static int _shootFramesSkipped;

    private readonly HudCache _cache = new();
    private readonly HudCache _buttonEdges = new();
    private readonly Dictionary<string, float> _hullWidths = new();
    private readonly Dictionary<(string Unit, string Pilot), CardTitle> _titles = new();
    private readonly Dictionary<InputAction, string> _keyNames = new();
    private readonly List<EscortPip> _escort = [];
    private readonly List<DamageFlash> _flashes = [];
    private readonly DestinationEdge _edge = new();
    private (int? PlayerLines, int Squadmates, int Escorted, SquadStripLayout Layout)? _strip;
    private float _escortRead = float.MinValue;
    private (EscortMove Move, int Home, int Count, int Lost, int? Meters, string Text) _escortLine = (EscortMove.Coming, -1, -1, -1, null, "");
    private Addressee _addressed;
    private bool _escortStranded;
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

    // Squadmates take orders while deployed, the game runs (a paused game is in a menu) and they haven't stood down; the
    // escorted units while any of them is on its way.
    private bool Active => Time.timeScale > 0f && (_escort.Count > 0 || SquadDeployment.Deployed.Any(d => !d.Ally.IsStoodDown));

    /// <summary>The strip's area on the reference screen while it is drawn (this frame or the last), else null.</summary>
    public static ScreenBox? Shown =>
        _bounds is { } bounds && Time.frameCount - _drawnFrame <= 1 ? new ScreenBox(bounds.X, bounds.Y, bounds.Width, bounds.Height) : null;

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
        try
        {
            ReadEscort(false);
            if (!Active)
                return;

            if (SquadKeys.Follow.WasPressedThisFrame())
                Act(() => SquadOrders.Give(AiOrder.Follow));
            else if (SquadKeys.Engage.WasPressedThisFrame())
                Act(() => SquadOrders.Give(AiOrder.Engage));
            else if (SquadKeys.Hold.WasPressedThisFrame())
                Act(() => SquadOrders.Give(AiOrder.Hold));
            else if (SquadKeys.AddressNext.WasPressedThisFrame())
                Act(SquadOrders.AddressNext);
        }
        catch (Exception e)
        {
            _logger.Error("Could not give the squad an order", e);
        }
    }

    // Runs an order or addressing, then reads the escort and the addressee again so the strip shows it at once.
    private void Act(Action action)
    {
        action();
        ReadEscort(true);
    }

    // Reads the escorted units of the running mission (those of groups that haven't stood down; none once no unit is on
    // its way), their line and whom orders go to, at most every EscortReadSeconds unless forced. The meters to go are the
    // lead's to where it is home, rounded to tens.
    private void ReadEscort(bool force)
    {
        var now = Time.unscaledTime;
        if (!force && now < _escortRead + EscortReadSeconds)
            return;
        _escortRead = now;

        _escort.Clear();
        _edge.Clear();
        int home = 0, lost = 0, left = 0;
        var move = EscortMove.Coming;
        var nearest = float.MaxValue;
        foreach (var group in EscortGroup.Fielded)
        {
            if (group == null || group.StoodDown)
                continue;
            move = EscortReadout.Of(move, group.Move);
            var lead = float.MaxValue;
            for (var i = 0; i < group.Units.Count; i++)
            {
                var unit = group.Units[i];
                var state = unit.Home ? EscortUnitState.Home : unit.Lost ? EscortUnitState.Lost : EscortUnitState.OnWay;
                if (_flashes.Count <= _escort.Count)
                    _flashes.Add(new DamageFlash());
                var status = state == EscortUnitState.OnWay ? unit.Vehicle.Status : null;
                var flashing = status != null && _flashes[_escort.Count].Update(now, status.HitsTaken);
                _escort.Add(new EscortPip(state, DamageShades.Of(status?.HealthFraction ?? 0f), flashing));
                if (state == EscortUnitState.Home)
                    home++;
                else if (state == EscortUnitState.Lost)
                    lost++;
                else
                {
                    left++;
                    lead = Mathf.Min(lead, Mathf.Max(0f, Vector2.Distance(unit.Position, group.Destination) - EscortWalk.HomeRadius));
                }
            }

            nearest = Mathf.Min(nearest, lead);
            if (lead < float.MaxValue && group.Move != EscortMove.Stranded)
                _edge.Add(group.Destination, Meters(lead));
        }

        if (left == 0)
        {
            _escort.Clear();
            _flashes.Clear();
            _edge.Clear();
        }

        int? meters = left == 0 ? null : Meters(nearest);
        var count = _escort.Count;
        if (_escortLine.Move != move || _escortLine.Home != home || _escortLine.Count != count || _escortLine.Lost != lost || _escortLine.Meters != meters)
            _escortLine = (move, home, count, lost, meters, EscortReadout.Line(move, home, count, lost, meters));
        _addressed = SquadOrders.Addressed;
        _escortStranded = EscortGroup.AnyStranded;
    }

    // A distance in tens of meters.
    private static int Meters(float distance) => Mathf.RoundToInt(distance / 10f) * 10;

    private void OnGUI() => _guard.Run();

    private void Draw()
    {
        var player = SectionHud.Shown ? PlayerView.Current() : null;
        var shown = _shown.Value && Active && Features.IsEnabled(typeof(SquadPanel));
        var squad = shown ? SquadDeployment.Deployed.ToList() : [];
        var escorted = shown ? _escort.Count : 0;
        var drawn = player != null || squad.Count > 0 || escorted > 0;
        var strip = drawn ? Strip(player == null ? null : player.Readout.Count, squad.Count, escorted) : null;
        var repaint = Event.current.type == EventType.Repaint;
        if (_edge.Count > 0 && repaint && Active && Features.IsEnabled(typeof(SquadPanel)))
        {
            var (edgeStyle, screenWidth) = MenuStyle.Begin();
            _edge.Draw(edgeStyle, screenWidth, strip?.Bounds);
        }

        if (squad.Count == 0 && escorted == 0)
            _keyNames.Clear();
        if (strip == null)
        {
            _screenRect = Rect.zero;
            return;
        }

        var (style, _) = MenuStyle.Begin();
        if (player != null && strip.Player != null && repaint)
            DrawPlayer(style, strip.Player, player);
        if (squad.Count > 0 || escorted > 0)
            DrawSquad(style, strip, squad);

        if (repaint)
        {
            _cache.Draw();
            (_bounds, _drawnFrame) = (strip.Bounds, Time.frameCount);
            var scale = Screen.height / MenuStyle.ReferenceHeight;
            var top = strip.Header?.Y ?? strip.Escort?.Y ?? strip.Bounds.Bottom;
            _screenRect = new Rect((float)strip.Bounds.X * scale, (float)top * scale, (float)strip.Bounds.Width * scale,
                (float)(strip.Bounds.Bottom - top) * scale);
        }

        if (_pending != null && repaint)
        {
            var pending = _pending;
            _pending = null;
            try
            {
                Act(pending);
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
        var addressed = _addressed;
        if (Event.current.type == EventType.Repaint)
        {
            DrawButtonEdges(strip);
            if (strip.Header != null)
                _cache.Text(ToRect(strip.Header), "Squad", style.HudName, MenuStyle.AccentColor);
        }
        if (strip.All != null && Button(style, ToRect(strip.All), $"{(addressed.IsEscort ? EscortTitle : "All")} ({KeyName(SquadKeys.AddressNext)})",
                !addressed.UnitId.HasValue))
            _pending = () => SquadOrders.Address(Addressee.All);

        var company = ActiveOutfit.Company;
        for (var i = 0; i < squad.Count; i++)
        {
            var (unitId, ally) = squad[i];
            var unit = company?.Units.FirstOrDefault(u => u.Id == unitId);
            var name = unit?.ToString() ?? $"#{unitId}";
            var card = strip.Squadmates[i];
            var destroyed = ally.Status.Destroyed;
            if (Event.current.type == EventType.Repaint)
                DrawSquadmate(style, card, ally, Title(style, unit, name, SquadDeployment.CrewOf(unitId)?.Pilot?.Callsign ?? "", (float)card.Text.Width),
                    addressed.UnitId == unitId, destroyed);
            GUI.enabled = !destroyed;
            if (MenuButton.Draw(ToRect(card.Card), name))
                _pending = () => SquadOrders.Address(addressed.UnitId == unitId ? Addressee.All : Addressee.Squadmate(unitId));
            GUI.enabled = true;
        }

        if (strip.Escort != null)
        {
            if (Event.current.type == EventType.Repaint)
                DrawEscort(style, strip, addressed.IsEscort);
            if (MenuButton.Draw(ToRect(strip.Escort), EscortTitle))
                _pending = () => SquadOrders.Address(addressed.IsEscort ? Addressee.All : Addressee.Escort);
        }

        DrawOrder(style, strip.Orders[0], AiOrder.Follow, SquadKeys.Follow, addressed.TakesOrder(SquadOrder.Follow, _escortStranded));
        DrawOrder(style, strip.Orders[1], AiOrder.Engage, SquadKeys.Engage, addressed.TakesOrder(SquadOrder.Engage));
        DrawOrder(style, strip.Orders[2], AiOrder.Hold, SquadKeys.Hold, addressed.TakesOrder(SquadOrder.Hold, _escortStranded));
    }

    // The escort's row: its title with a pip per unit, then its line; outlined while orders go to the escort, washed under
    // the pointer. A pip is filled in its unit's shade on its way, outlined white and blinking while it takes hits, and
    // outlined with a check home or a cross lost.
    private void DrawEscort(MenuStyle style, SquadStripLayout strip, bool addressed)
    {
        var rect = ToRect(strip.Escort!);
        if (rect.Contains(Event.current.mousePosition))
            HudPaint.Fill(rect, Hover);
        if (addressed)
            _cache.Frame(new Rect(rect.x - 6, rect.y - 4, rect.width + 12, rect.height + 8), Color.white, Frame);

        var y = rect.y;
        _cache.Text(Line(rect, ref y), EscortTitle, style.HudName, MenuStyle.AccentColor);
        _cache.Text(Line(rect, ref y), _escortLine.Text, style.HudText, MenuStyle.MutedColor);

        var blink = Time.unscaledTime % FlashBlinkSeconds < FlashBlinkSeconds / 2;
        for (var i = 0; i < _escort.Count && i < strip.EscortPips.Count; i++)
        {
            var pip = _escort[i];
            var box = ToRect(strip.EscortPips[i]);
            _cache.Frame(new Rect(box.x - 1, box.y - 1, box.width + 2, box.height + 2), HudPaint.Outline, 1);
            switch (pip.State)
            {
                case EscortUnitState.Home:
                    _cache.Frame(box, SectionHud.ColorOf(DamageShade.Healthy), Frame);
                    Cells(box, CheckCells, SectionHud.ColorOf(DamageShade.Healthy));
                    break;
                case EscortUnitState.Lost:
                    _cache.Frame(box, MenuStyle.ErrorColor, Frame);
                    Cells(box, CrossCells, MenuStyle.ErrorColor);
                    break;
                default:
                    _cache.Frame(box, SectionHud.ColorOf(pip.Shade), box.width / 2);
                    if (pip.Flashing && blink)
                        HudPaint.Frame(new Rect(box.x - 4, box.y - 4, box.width + 8, box.height + 8), Color.white, Frame);
                    break;
            }
        }
    }

    // Fills the cells of a pip's mark, each a frame as thick as half the cell.
    private void Cells(Rect pip, Vector2[] cells, Color color)
    {
        var inner = (pip.width - 4 * PipCell) / 2;
        foreach (var cell in cells)
            _cache.Frame(new Rect(pip.x + inner + cell.x * PipCell, pip.y + inner + cell.y * PipCell, PipCell, PipCell), color, PipCell / 2);
    }

    // A squadmate's card: an accent bar on the left while orders go to it alone, a light wash under the pointer.
    private void DrawSquadmate(MenuStyle style, StripCard card, AiVehicle ally, CardTitle title, bool addressed, bool destroyed)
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
        var titleLine = Line(text, ref y);
        _cache.Text(titleLine, title.Unit, style.HudName, destroyed ? MenuStyle.MutedColor : addressed ? MenuStyle.AccentColor : Color.white);
        if (title.Pilot != "")
            _cache.Text(new Rect(titleLine.x + title.PilotX, titleLine.y, titleLine.width - title.PilotX, titleLine.height), title.Pilot, style.HudText,
                destroyed ? MenuStyle.MutedColor : MenuStyle.AccentColor);
        if (destroyed)
        {
            _cache.Text(Line(text, ref y), "Destroyed", style.HudText, MenuStyle.ErrorColor);
            return;
        }

        _cache.Text(Line(text, ref y), OrderReadout.Line(OrderTerms.Of(ally.Given.Kind), OrderTerms.Of(ally.Stance)), style.HudText, MenuStyle.MutedColor);
        var status = ally.Status;
        var hull = vehicle != null ? SectionHud.Hull(vehicle) : status.HealthFraction;
        var line = Line(text, ref y);
        var hullText = $"Hull {Percentages.Whole(hull)}";
        _cache.Text(line, hullText, style.HudText, SectionHud.ColorOf(DamageShades.Of(hull)));
        if (status.MaxArmor <= 0f)
            return;
        var armorX = HullWidth(style, hullText);
        _cache.Text(new Rect(line.x + armorX, line.y, line.width - armorX, line.height), $"Armor {Percentages.Whole(status.ArmorFraction)}", style.HudText,
            MenuStyle.MutedColor);
    }

    // An order button, greyed and not pressable while the addressee doesn't take its order.
    private void DrawOrder(MenuStyle style, StripBox box, AiOrder order, InputAction key, bool taken)
    {
        GUI.enabled = taken;
        if (Button(style, ToRect(box), $"{order} ({KeyName(key)})", false))
            _pending = () => SquadOrders.Give(order);
        GUI.enabled = true;
    }

    // The dark edge around each button, drawn before the buttons as it lies under their fills.
    private void DrawButtonEdges(SquadStripLayout strip)
    {
        if (strip.All != null)
            ButtonEdge(strip.All);
        foreach (var box in strip.Orders)
            ButtonEdge(box);

        _buttonEdges.Draw();
    }

    private void ButtonEdge(StripBox box)
    {
        var rect = ToRect(box);
        _buttonEdges.Frame(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), HudPaint.Outline, 1);
    }

    // A HUD button: a dark edge (DrawButtonEdges), a white frame, filled white with dark text while selected, washed under
    // the pointer; dark grey with a thin frame while disabled.
    private bool Button(MenuStyle style, Rect rect, string label, bool selected)
    {
        if (Event.current.type == EventType.Repaint)
        {
            var color = GUI.enabled ? Color.white : MenuStyle.DisabledColor;
            if (selected)
                HudPaint.Fill(rect, color);
            else if (GUI.enabled && rect.Contains(Event.current.mousePosition))
                HudPaint.Fill(rect, Hover);
            _cache.Frame(rect, color, GUI.enabled ? Frame : 1f);
            if (selected)
                _cache.Text(rect, label, style.HudButton, Color.black, 0);
            else
                _cache.Text(rect, label, style.HudButton, color);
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

    // The strip's layout, laid out again only when the player's lines, the squad or the escort change.
    private SquadStripLayout Strip(int? playerLines, int squadmates, int escorted)
    {
        if (_strip is not { } strip || strip.PlayerLines != playerLines || strip.Squadmates != squadmates || strip.Escorted != escorted)
            _strip = strip = (playerLines, squadmates, escorted, SquadStripLayout.Of(MenuStyle.ReferenceHeight, playerLines, squadmates, escorted));
        return strip.Layout;
    }

    // The first line of a squadmate's card, width wide: the unit's name and its pilot's callsign (empty for the base crew).
    // Where both don't fit, the unit's name is shortened but for its number, which only the callsign gives way to. Fitted once per name.
    private CardTitle Title(MenuStyle style, UnitInstance? unit, string name, string pilot, float width)
    {
        if (_titles.TryGetValue((name, pilot), out var title))
            return title;
        var room = pilot == "" ? width : width - TitleGap - Width(style.HudText, pilot);
        var shown = ShownName(unit, name, text => Width(style.HudName, text) <= room);
        var pilotX = Width(style.HudName, shown) + TitleGap;
        var callsign = unit != null && shown == NumberOf(unit) ? Formats.Cut(pilot, text => pilotX + Width(style.HudText, text) <= width) : pilot;
        return _titles[(name, pilot)] = new CardTitle(shown, callsign, pilotX);
    }

    /// <summary>The <paramref name="name" /> of <paramref name="unit" /> if it <paramref name="fits" />, else its shorter one for tiles, cut where that is still too long, but for its number.</summary>
    public static string ShownName(UnitInstance? unit, string name, Predicate<string> fits)
    {
        if (fits(name))
            return name;
        return unit == null
            ? Formats.Cut(name, fits, "")
            : Formats.Cut($"{NumberOf(unit)} {Formats.UnitTileName(unit, unit.Variant == null ? null : UnitVariants.Current.Find(unit.Variant))}", fits, NumberOf(unit));
    }

    private static string NumberOf(UnitInstance unit) => $"#{unit.Id}";

    private static float Width(GUIStyle style, string text) => style.CalcSize(new GUIContent(text)).x;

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

    // The first line of a squadmate's card: the unit, and its pilot PilotX to the right.
    private sealed record CardTitle(string Unit, string Pilot, float PilotX);

    // An escorted unit's pip as the strip shows it.
    private readonly struct EscortPip(EscortUnitState state, DamageShade shade, bool flashing)
    {
        public readonly EscortUnitState State = state;
        public readonly DamageShade Shade = shade;
        public readonly bool Flashing = flashing;
    }

    private static Rect ToRect(StripBox box) => new((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height);
}
