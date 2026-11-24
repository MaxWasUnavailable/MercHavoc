using System;

namespace MercHavoc.Core.Items;

/// <summary>
///     The jams and the heat of one weapon, and whether they lock it. A jam locks it for its clear time
///     (<see cref="WeaponJam" />). A round adds heat (<see cref="WeaponHeat" />); heat falls steadily while the weapon isn't
///     firing, and at the limit the weapon is locked until cold. A weapon that reloads isn't locked: a round that starts a
///     reload locks nothing and ends a lockout.
/// </summary>
public sealed class WeaponLockout
{
    /// <summary>
    ///     The seconds after the delay to the next shot is over before heat falls, so the frames between two shots of a weapon
    ///     fired without letting up don't cool it.
    /// </summary>
    public const double CoolDelay = 0.25;

    private readonly WeaponFaults _faults;
    private double _clearing;
    private double _heat;
    private double _idle;
    private bool _overheated;

    /// <summary>The lockout of a cold weapon with <paramref name="faults" />.</summary>
    public WeaponLockout(WeaponFaults faults) => _faults = faults;

    /// <summary>The rounds fired.</summary>
    public int Rounds { get; private set; }

    /// <summary>The jams so far.</summary>
    public int Jams { get; private set; }

    /// <summary>How often the weapon overheated so far.</summary>
    public int Overheats { get; private set; }

    /// <summary>True while the weapon can't fire.</summary>
    public bool IsLocked => _overheated || _clearing > 0;

    /// <summary>What the player sees, 0 to 1: the share of the heat limit, or while a jam locks the weapon, of its clear time if that is more.</summary>
    public double Shown => Math.Max(_faults.Jam is { } jam ? _clearing / jam.ClearSeconds : 0, _heat / WeaponHeat.Limit);

    /// <summary>
    ///     A round is fired. <paramref name="roll" /> is a random number from 0 to 1, <paramref name="reloading" /> is true for
    ///     one that starts a reload or is fired during one, as a salvo's can be.
    /// </summary>
    public void Fire(double roll, bool reloading)
    {
        Rounds++;
        _idle = 0;
        _heat = _faults.Heat?.AfterShot(_heat) ?? 0;
        if (reloading)
        {
            _clearing = 0;
            _overheated = false;
            return;
        }

        if (!IsLocked && _faults.Jam is { } jam && roll < jam.ChancePercent / 100)
        {
            Jams++;
            _clearing = jam.ClearSeconds;
        }

        if (_heat >= WeaponHeat.Limit && !_overheated)
        {
            Overheats++;
            _overheated = true;
        }
    }

    /// <summary><paramref name="seconds" /> pass; <paramref name="firing" /> while the weapon fires or waits out the delay to its next shot.</summary>
    public void Pass(double seconds, bool firing)
    {
        _clearing = Math.Max(0, _clearing - seconds);
        if (_faults.Heat is not { } heat)
            return;

        var cools = IsLocked || (!firing && _idle >= CoolDelay);
        _idle = firing ? 0 : _idle + seconds;
        if (!cools)
            return;
        _heat = Math.Max(0, _heat - seconds * heat.CoolPerSecond);
        if (_heat == 0)
            _overheated = false;
    }
}
