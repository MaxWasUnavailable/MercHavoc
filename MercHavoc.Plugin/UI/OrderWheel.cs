using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The order wheel (<see cref="OrderWheelLayout" />): it opens at the pointer while the wheel key is held
///     (<see cref="SquadKeys.Wheel" />), the pointer picks an order or a stance, and letting go of the key gives it at the spot
///     the wheel was opened at to whom orders go to (<see cref="SquadOrders.Addressed" />); letting go in the hub or on what
///     can't be given gives nothing. Going out from Take Position picks the shape it is taken in, kept until another is picked;
///     a left button pressed on either turns the position to the pointer until it is let go, which gives it. Time is slowed meanwhile (<see cref="SlowedTime" />), and the player's weapons don't
///     fire and keep their aim.
///     It opens only in a contract's mission with someone to order, while the main unit is under control and no menu is up, and
///     closes without an order once that ends, whom orders go to is gone, the game's speed is changed or the game loses the focus.
///     While the tac map is open (<see cref="TacMapWindow" />) the wheel opens on it, also while the right button is held, and
///     orders are given at the spot of the world the map shows there; opening or closing the map closes the wheel without an
///     order. Time is slowed as long as the map is open with someone to order, and the weapons don't fire while the pointer is on it.
///     The wheel and the order markers (<see cref="OrderMarkers" />) are drawn by an object that is only on while they show:
///     the markers while the wheel or the tac map is open, while the next-squadmate key is held and for a moment after an order.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
internal sealed class OrderWheel : MonoBehaviour
{
    /// <summary>The self-check feature of the wheel.</summary>
    public const string FeatureName = "Order wheel";

    private const float MarkerSeconds = 3f;

    // How far from the spot the debug channel's pointer turns a position.
    private const float TurnReach = 150f;

    // How far inside a slice's rim the debug channel's pointer is.
    private const float PointedInset = 12f;

    private static OrderWheel? _instance;

    private readonly SlowedTime _time = new();
    private readonly HudPanels _panels = new();
    private ILogger _logger = null!;
    private OrderOverlay _overlay = null!;
    private OpenWheel? _open;
    private MapView? _map;
    private float _markersUntil;
    private bool _pressBegunOver;

    // The debug channel's hold on the key and its pointer: an item, or a point of the reference screen.
    private bool _held;
    private bool _pressed;
    private Vector2? _pointer;
    private WheelItem? _pointed;
    private float? _turned;

    internal static void Create(ILogger logger)
    {
        if (!SquadDeployment.IsAvailable || !Features.IsEnabled(typeof(OrderWheel)))
            return;

        var host = new GameObject("MercHavoc.OrderWheel") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        _instance = host.AddComponent<OrderWheel>();
        _instance._logger = logger;
        _instance._overlay = host.AddComponent<OrderOverlay>();
        _instance._overlay.Initialize(logger);
        SquadOrders.Given += (_, _) => _instance._markersUntil = Time.time + MarkerSeconds;
        PlayerHealthManager.OnPlayerDeath += _instance.Close;
        SceneManager.sceneLoaded += (_, _) => _instance._markersUntil = 0;
        DebugState.Register("order-wheel", Describe);
    }

    /// <summary>The shape a position is taken in: the one picked last.</summary>
    public static SquadShape Shape { get; private set; } = SquadOrderRules.StartingShape;

    /// <summary>True while the wheel is open.</summary>
    public static bool IsOpen => _instance is { _open: not null };

    /// <summary>
    ///     True while the player's shoot input is held: the wheel is open, the pointer is on the tac map, or a mouse button pressed over
    ///     either is still down. Called once per frame from the game's input update.
    /// </summary>
    public static bool HoldsFire()
    {
        if (_instance is not { } wheel)
            return false;
        var over = wheel._open != null || wheel._map is { } map && map.Covers(wheel.Pointer(null));
        if (!over && !wheel._pressBegunOver)
            return false;
        var mouse = Mouse.current;
        var down = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
        wheel._pressBegunOver = down && (wheel._pressBegunOver || over && (mouse!.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame));
        return over || wheel._pressBegunOver;
    }

    /// <summary>
    ///     Opens the wheel at <paramref name="at" /> on the reference screen, as holding the key with the pointer there does, until
    ///     <see cref="Release" />.
    /// </summary>
    public static void Hold(Vector2 at)
    {
        var wheel = Instance();
        (wheel._held, wheel._pressed, wheel._pointer, wheel._pointed) = (true, true, at, null);
    }

    /// <summary>Puts the pointer on <paramref name="item" />, or in the hub for null, until <see cref="Release" />.</summary>
    public static void Point(WheelItem? item)
    {
        var wheel = Instance();
        wheel._pointed = item;
        if (item == null && wheel._open is { } open)
            wheel._pointer = open.Centre;
    }

    /// <summary>
    ///     Turns the position the pointer is on to <paramref name="degrees" /> counter-clockwise from the right, as dragging the
    ///     pointer there with the left button down does, until <see cref="Release" />.
    /// </summary>
    public static void Turn(float degrees) => Instance()._turned = degrees;

    /// <summary>Lets go of the key.</summary>
    public static void Release() => Instance()._held = false;

    /// <summary>The wheel's state, for the debug channel.</summary>
    public static string Describe()
    {
        if (_instance is not { } wheel)
            return "disabled";
        if (wheel._open is not { } open)
            return $"closed, markers {(wheel._overlay.enabled ? "shown" : "hidden")}, time {Time.timeScale:0.##}, tac map {(wheel._map is { } map ? $"{map}, {TacMapEnemies.Describe()}" : "closed")}";
        var allowed = string.Join(", ", OrderWheelLayout.Slices.Where(s => open.Allows(s.Item)).Select(s => s.Item.ToString()));
        return $"open at {open.Spot.At.x:0.#},{open.Spot.At.y:0.#} (centre {open.Centre.x:0},{open.Centre.y:0}) for {open.Addressed}, time {Time.timeScale:0.##}, " +
               $"enemy {open.Spot.Enemy?.ToString() ?? "none"}, ward {open.Spot.Ward?.ToString() ?? "none"}, ground {open.Spot.Ground}; on {open.On?.ToString() ?? "nothing"}{(open.Position is { } position ? $" facing {position.Facing!.Value.X:0.##},{position.Facing.Value.Y:0.##}" : "")}, shape {Shape}; can give {allowed}";
    }

    private static OrderWheel Instance() => _instance ?? throw new CommandException($"Feature '{FeatureName}' is disabled");

    // On a frame's update the squad panel may address the next squadmate, so what the wheel shows is read after it.
    private void LateUpdate()
    {
        try
        {
            // The map shows what was seen while it was closed too, also without a squadmate to look for it.
            if (ContractRun.Playing)
                AiVehicles.Look();
            _map = ContractRun.Playing ? TacMapWindow.View() : null;
            var byKey = SquadKeys.Wheel.WasPressedThisFrame() || _pressed;
            if (_open != null)
                Follow(_open);
            else if ((byKey || _map != null && Mouse.current is { rightButton.wasPressedThisFrame: true }) && CanOpen())
                Open(!byKey);
            _pressed = false;
            if (_held && _open == null)
                Close();
            // Nobody listens any more once the mission has ended.
            if (_open == null)
                Time.timeScale = _time.Keep(_map != null && SquadOrders.AnyoneListens, Time.timeScale);
            _overlay.enabled = _open != null || Time.timeScale > 0f && ContractRun.Playing &&
                (_map != null || (Time.time < _markersUntil || SquadKeys.AddressNext.IsPressed()) && SquadOrders.AnyoneListens);
            (_overlay.Wheel, _overlay.Map, _overlay.Pointer) = (_open, _map, Pointer(_open));
        }
        catch (Exception e)
        {
            _logger.Error("The order wheel failed", e);
            Close();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            Close();
    }

    private void Follow(OpenWheel open)
    {
        if (!_time.Holds(Time.timeScale) || !CanOpen() || open.OnMap != (_map != null) || !SquadOrders.Stands(open.Addressed))
        {
            Close();
            return;
        }

        var button = Mouse.current?.leftButton;
        open.Read(Pointer(open), View());
        if (!open.Turning && (button is { wasPressedThisFrame: true } || _turned != null))
            open.Turn();
        var turns = open.Turning && (button is { isPressed: true } || _turned != null);
        var held = open.ByButton ? Mouse.current is { rightButton.isPressed: true } : SquadKeys.Wheel.IsPressed() || _held;
        if (held && turns == open.Turning)
            return;
        var item = open.On;
        Close();
        // A position being turned keeps its shape also when one unit is left to take it.
        if (item is { } picked && open.Allows(open.Turning ? WheelItem.Of(SquadOrder.TakePosition) : picked))
            Give(open, picked);
    }

    private static void Give(OpenWheel open, WheelItem item)
    {
        Shape = item.Shape ?? Shape;
        if (item.Order is { } order)
            SquadOrders.Give(open.Position ?? open.Spot.Give(order, Shape));
        else if (item.Stance is { } stance)
            SquadOrders.Pick(stance);
    }

    private static bool CanOpen() =>
        ContractRun.Playing && Time.timeScale > 0f && !SquadDrop.HoldsInput && !HudCover.Active && !ModalScreen.AnyOpen && SquadOrders.AnyoneListens &&
        PlayerUnit.Position() != null && Camera.main != null;

    // The world as orders are given in it: on the open tac map, else on the ground.
    private IOrderView View() => _map != null ? _map : new HudView(Camera.main!);

    // On the tac map only a pointer on its picture opens the wheel, and not where the comms box covers it.
    private void Open(bool byButton)
    {
        var at = Pointer(null);
        _panels.Read();
        if (_map != null && (!_map.IsOnMap(at) || _panels.CommsBox is { } comms && comms.Contains(at.x, at.y)))
            return;
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        var view = View();
        var spot = _map != null ? new OrderSpot(view.World(at), _map.Reach, TacMapEnemies.Read().Select(shown => shown.Enemy)) : new OrderSpot(view.World(at));
        List<ScreenBox> keepOut = [.._panels.Boxes];
        if (SquadPanel.Shown is { } strip)
            keepOut.Add(strip);
        if (ContractTab.Shown is { } tab)
            keepOut.Add(tab);
        var (x, y) = OrderWheelLayout.Place(at.x, at.y, OrderOverlay.FooterHeight, Screen.width / scale, MenuStyle.ReferenceHeight, keepOut);
        _open = new OpenWheel(spot, new Vector2((float)x, (float)y), at) { OnMap = _map != null, ByButton = byButton };
        _open.Read(at, view);
        Time.timeScale = _time.Begin(Time.timeScale);
    }

    private void Close()
    {
        (_held, _pointer, _pointed, _turned) = (false, null, null, null);
        _open = null;
        if (_time.Active)
            Time.timeScale = _time.End(Time.timeScale);
    }

    // The pointer on the reference screen.
    private Vector2 Pointer(OpenWheel? open)
    {
        if (_turned is { } degrees && open is { Turning: true })
            return View().Of(open.Spot.At) + TurnReach * new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), -Mathf.Sin(degrees * Mathf.Deg2Rad));
        if (_pointed is { } item && open != null)
        {
            var slice = OrderWheelLayout.Slices.Concat(OrderWheelLayout.Shapes).First(s => s.Item == item);
            return HudShapes.OnCircle(open.Centre, (float)slice.Outer - PointedInset, (float)(slice.From + slice.Sweep / 2));
        }

        if (_pointer is { } pinned)
            return pinned;
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        var mouse = Mouse.current == null ? Vector2.zero : Mouse.current.position.ReadValue();
        return new Vector2(mouse.x / scale, (Screen.height - mouse.y) / scale);
    }
}

/// <summary>The order wheel while it is open.</summary>
internal sealed class OpenWheel(OrderSpot spot, Vector2 centre, Vector2 start)
{
    private readonly WheelPointer _pointer = new(centre.x, centre.y, start.x, start.y);
    private OrderSituation _situation = new(SquadOrders.Addressed);
    private FacingDrag? _drag;

    /// <summary>The spot orders are given at.</summary>
    public OrderSpot Spot => spot;

    /// <summary>True if it is open on the tac map, false on the ground.</summary>
    public bool OnMap { get; init; }

    /// <summary>True if the right mouse button holds it open, false for the wheel key.</summary>
    public bool ByButton { get; init; }

    /// <summary>The wheel's centre on the reference screen.</summary>
    public Vector2 Centre => centre;

    /// <summary>Whom orders go to.</summary>
    public Addressee Addressed => _situation.Addressed;

    /// <summary>Where the pointer is on the reference screen.</summary>
    public Vector2 Pointer { get; private set; } = start;

    /// <summary>What the pointer is on; null for nothing.</summary>
    public WheelItem? On { get; private set; }

    /// <summary>The stance all of <see cref="Addressed" /> have; null when it differs or they have none.</summary>
    public SquadStance? Stance { get; private set; }

    /// <summary>True while a position is turned to the pointer: the wheel gives way to where the units would stand.</summary>
    public bool Turning => _drag != null;

    /// <summary>The position being turned; null for none.</summary>
    public UnitOrder? Position { get; private set; }

    /// <summary>The places the units would take in <see cref="Position" />.</summary>
    public IReadOnlyList<(int UnitId, Vector2 Place)> Places { get; private set; } = [];

    /// <summary>Has the position the pointer is on turn to the pointer; nothing for anything else.</summary>
    public void Turn()
    {
        if (On is { Order: SquadOrder.TakePosition } item && Allows(item))
            _drag = new FacingDrag(Pointer.x, Pointer.y);
    }

    /// <summary>True if <paramref name="item" /> can be given.</summary>
    public bool Allows(WheelItem item) => SquadOrderRules.Allows(item, _situation);

    /// <summary>
    ///     Reads whom orders go to, what is still at the spot and what the pointer at <paramref name="pointer" /> is on, or the way
    ///     it turns a position in the <paramref name="view" />.
    /// </summary>
    public void Read(Vector2 pointer, IOrderView view)
    {
        var units = SquadOrders.Squadmates(SquadOrders.Addressed);
        _situation = new OrderSituation(SquadOrders.Addressed)
        {
            EscortStranded = EscortGroup.AnyStranded, Enemy = spot.Enemy is { Exists: true }, Ward = spot.Ward is { Exists: true }, Ground = spot.Ground,
            CarriedOut = SquadOrders.CarriedOut, Several = units.Count > 1
        };
        Pointer = pointer;
        if (_drag != null)
            Face(_drag, view.Of(spot.At), units);
        else
            On = _pointer.At(pointer.x, pointer.y, SquadOrders.CarriedOut.Contains(SquadOrder.TakePosition) && _situation is { Several: true, Ground: true });
        var stances = units.Select(s => s.Ally.Stance).Distinct().ToList();
        Stance = Addressed.TakesStance && stances.Count == 1 ? OrderTerms.Of(stances[0]) : null;
    }

    // The places are laid afresh when the position turns or its units change.
    private void Face(FacingDrag drag, Vector2 at, List<(int UnitId, AiVehicle Ally)> units)
    {
        drag.Move(Pointer.x, Pointer.y, at.x, at.y);
        var position = spot.Give(SquadOrder.TakePosition, On?.Shape ?? OrderWheel.Shape,
            drag.Facing is { } facing ? new Vector2((float)facing.Right, (float)facing.Up) : null);
        if (position == Position && units.Select(unit => unit.UnitId).SequenceEqual(Places.Select(place => place.UnitId)))
            return;
        Position = position;
        Places = AiVehicles.PlacesOn(position, units.Select(unit => unit.Ally).ToList()).Select((place, i) => (units[i].UnitId, place)).ToList();
    }
}
