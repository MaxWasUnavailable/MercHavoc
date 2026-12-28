using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI.Native;
using UI.TacMap;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The order wheel (<see cref="OrderWheelLayout" />): it opens at the pointer while the wheel key is held
///     (<see cref="SquadKeys.Wheel" />), the pointer picks an order or a stance, and letting go of the key gives it at the spot
///     the wheel was opened at to whom orders go to (<see cref="SquadOrders.Addressed" />); letting go in the hub or on what
///     can't be given gives nothing. Time is slowed meanwhile (<see cref="SlowedTime" />), and the player's weapons don't
///     fire and keep their aim.
///     It opens only in a contract's mission with someone to order, while the main unit is under control and no menu or tac
///     map is up, and closes without an order once that ends, the game's speed is changed or the game loses the focus.
///     The wheel and the order markers (<see cref="OrderMarkers" />) are drawn by an object that is only on while they show:
///     the markers while the wheel is open, while the next-squadmate key is held and for a moment after an order.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._enabled))]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
internal sealed class OrderWheel : MonoBehaviour
{
    /// <summary>The self-check feature of the wheel.</summary>
    public const string FeatureName = "Order wheel";

    private const float MarkerSeconds = 3f;

    // How far inside a slice's rim the debug channel's pointer is.
    private const float PointedInset = 12f;

    private static OrderWheel? _instance;

    private readonly SlowedTime _time = new();
    private readonly HudPanels _panels = new();
    private ILogger _logger = null!;
    private OrderOverlay _overlay = null!;
    private OpenWheel? _open;
    private TacMapHandler? _map;
    private float _markersUntil;
    private bool _pressBegunOpen;

    // The debug channel's hold on the key and its pointer: an item, or a point of the reference screen.
    private bool _held;
    private bool _pressed;
    private Vector2? _pointer;
    private WheelItem? _pointed;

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

    /// <summary>True while the wheel is open.</summary>
    public static bool IsOpen => _instance is { _open: not null };

    /// <summary>
    ///     True while the player's shoot input is held: the wheel is open, or a mouse button pressed over it is still down.
    ///     Called once per frame from the game's input update.
    /// </summary>
    public static bool HoldsFire()
    {
        if (_instance is not { } wheel)
            return false;
        if (wheel._open == null && !wheel._pressBegunOpen)
            return false;
        var mouse = Mouse.current;
        var down = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed);
        wheel._pressBegunOpen = down && (wheel._pressBegunOpen || mouse!.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
        return wheel._open != null || wheel._pressBegunOpen;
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

    /// <summary>Lets go of the key.</summary>
    public static void Release() => Instance()._held = false;

    /// <summary>The wheel's state, for the debug channel.</summary>
    public static string Describe()
    {
        if (_instance is not { } wheel)
            return "disabled";
        if (wheel._open is not { } open)
            return $"closed, markers {(wheel._overlay.enabled ? "shown" : "hidden")}, time {Time.timeScale:0.##}";
        var allowed = string.Join(", ", OrderWheelLayout.Slices.Where(s => open.Allows(s.Item)).Select(s => s.Item.ToString()));
        return $"open at {open.Spot.At.x:0.#},{open.Spot.At.y:0.#} (centre {open.Centre.x:0},{open.Centre.y:0}) for {open.Addressed}, time {Time.timeScale:0.##}, " +
               $"enemy {open.Spot.Enemy?.ToString() ?? "none"}, ward {open.Spot.Ward?.ToString() ?? "none"}, ground {open.Spot.Ground}; on {open.On?.ToString() ?? "nothing"}; can give {allowed}";
    }

    private static OrderWheel Instance() => _instance ?? throw new CommandException($"Feature '{FeatureName}' is disabled");

    // On a frame's update the squad panel may address the next squadmate, so what the wheel shows is read after it.
    private void LateUpdate()
    {
        try
        {
            if (_open != null)
                Follow(_open);
            else if ((SquadKeys.Wheel.WasPressedThisFrame() || _pressed) && CanOpen())
                Open();
            _pressed = false;
            if (_held && _open == null)
                Close();
            _overlay.enabled = _open != null || Time.timeScale > 0f && ContractRun.Playing &&
                (Time.time < _markersUntil || SquadKeys.AddressNext.IsPressed()) && SquadOrders.AnyoneListens;
            _overlay.Wheel = _open;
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
        if (!_time.Holds(Time.timeScale) || !CanOpen())
        {
            Close();
            return;
        }

        open.Read(Pointer(open));
        if (SquadKeys.Wheel.IsPressed() || _held)
            return;
        var item = open.On;
        Close();
        if (item is { } picked && open.Allows(picked))
            Give(open.Spot, picked);
    }

    private static void Give(OrderSpot spot, WheelItem item)
    {
        if (item.Order is { } order)
            SquadOrders.Give(spot.Give(order));
        else
            SquadOrders.Give(OrderTerms.Of(item.Stance));
    }

    private bool CanOpen()
    {
        if (!ContractRun.Playing || Time.timeScale <= 0f || SquadDrop.HoldsInput || HudCover.Active || ModalScreen.AnyOpen || !SquadOrders.AnyoneListens ||
            PlayerUnit.Position() == null || Camera.main == null)
            return false;
        if (_map == null)
            _map = FindAnyObjectByType<TacMapHandler>();
        return _map == null || !_map._enabled;
    }

    private void Open()
    {
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        var at = Pointer(null);
        var world = Camera.main!.ScreenToWorldPoint(new Vector3(at.x * scale, Screen.height - at.y * scale));
        _panels.Read();
        List<ScreenBox> keepOut = [.._panels.Boxes];
        if (SquadPanel.Shown is { } strip)
            keepOut.Add(strip);
        if (ContractTab.Shown is { } tab)
            keepOut.Add(tab);
        var (x, y) = OrderWheelLayout.Place(at.x, at.y, OrderOverlay.FooterHeight, Screen.width / scale, MenuStyle.ReferenceHeight, keepOut);
        _open = new OpenWheel(new OrderSpot(world), new Vector2((float)x, (float)y), at);
        _open.Read(at);
        Time.timeScale = _time.Begin(Time.timeScale);
    }

    private void Close()
    {
        (_held, _pointer, _pointed) = (false, null, null);
        _open = null;
        if (_time.Active)
            Time.timeScale = _time.End(Time.timeScale);
    }

    // The pointer on the reference screen.
    private Vector2 Pointer(OpenWheel? open)
    {
        if (_pointed is { } item && open != null)
        {
            var slice = OrderWheelLayout.Slices.First(s => s.Item == item);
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
    private OrderSituation _situation = new(Addressee.All);

    /// <summary>The spot orders are given at.</summary>
    public OrderSpot Spot => spot;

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

    /// <summary>True if <paramref name="item" /> can be given.</summary>
    public bool Allows(WheelItem item) => SquadOrderRules.Allows(item, _situation);

    /// <summary>Reads whom orders go to, what is still at the spot and what the pointer at <paramref name="pointer" /> is on.</summary>
    public void Read(Vector2 pointer)
    {
        _situation = new OrderSituation(SquadOrders.Addressed)
        {
            EscortStranded = EscortGroup.AnyStranded, Enemy = spot.Enemy is { Exists: true }, Ward = spot.Ward is { Exists: true }, Ground = spot.Ground,
            CarriedOut = SquadOrders.CarriedOut
        };
        Pointer = pointer;
        On = _pointer.At(pointer.x, pointer.y);
        var stances = SquadOrders.Squadmates(Addressed).Select(s => s.Ally.Stance).Distinct().ToList();
        Stance = Addressed.TakesStance && stances.Count == 1 ? OrderTerms.Of(stances[0]) : null;
    }
}
