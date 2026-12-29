using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>One copy of a force's spawn in the field.</summary>
/// <param name="Id">The copy's id, unique within its roster.</param>
/// <param name="Spawn">What it is.</param>
/// <param name="Life">0 for its first spawn, then the number of times it respawned.</param>
public sealed record ForceCopy(int Id, ForceSpawn Spawn, int Life)
{
    /// <summary>True when it spawns again once destroyed.</summary>
    public bool CanRespawn => Spawn.Respawn is { } respawn && (respawn.Times == null || Life < respawn.Times);
}

/// <summary>A destroyed copy waiting to spawn again.</summary>
/// <param name="Copy">The copy as it spawns again.</param>
/// <param name="At">Mission time in seconds when it spawns.</param>
/// <param name="Held">True once its time has come but the living-unit cap leaves no room for it.</param>
public sealed record PendingRespawn(ForceCopy Copy, double At, bool Held = false);

/// <summary>
///     The copies of a contract's force in the field and their respawns. Each copy of a spawn respawns on its own once all
///     of its units are destroyed: after <see cref="ForceRespawn.DelaySeconds" />, <see cref="ForceRespawn.Times" /> times
///     after its first spawn.
/// </summary>
public sealed class ForceRoster(ContractForce force)
{
    private readonly List<ForceCopy> _alive = [];
    private readonly List<PendingRespawn> _pending = [];
    private int _nextId;

    /// <summary>The copies in the field.</summary>
    public IReadOnlyList<ForceCopy> Alive => _alive;

    /// <summary>The destroyed copies waiting to spawn again.</summary>
    public IReadOnlyList<PendingRespawn> Pending => _pending;

    /// <summary>True while a copy can still spawn again: one is pending or one in the field can respawn.</summary>
    public bool Armed => _pending.Count > 0 || _alive.Any(c => c.CanRespawn);

    /// <summary>Fields every copy of the force's start spawns; returns them to spawn.</summary>
    public IReadOnlyList<ForceCopy> Start() => force.Start.SelectMany(Field).ToList();

    /// <summary>Fields <see cref="ForceSpawn.Count" /> copies of <paramref name="spawn" />; returns them to spawn.</summary>
    public IReadOnlyList<ForceCopy> Field(ForceSpawn spawn)
    {
        var copies = Enumerable.Range(0, spawn.Count).Select(_ => new ForceCopy(_nextId++, spawn, 0)).ToList();
        _alive.AddRange(copies);
        return copies;
    }

    /// <summary>Fields <paramref name="parts" /> in place of <paramref name="copy" />; returns their copies to spawn.</summary>
    public IReadOnlyList<ForceCopy> Split(ForceCopy copy, IEnumerable<ForceSpawn> parts)
    {
        Withdraw(copy.Id);
        return parts.SelectMany(Field).ToList();
    }

    /// <summary>Takes the copy <paramref name="id" /> out of the field at mission time <paramref name="time" />, its respawn pending if it has one.</summary>
    public void Destroyed(int id, double time)
    {
        var copy = _alive.FirstOrDefault(c => c.Id == id);
        if (copy == null)
            return;
        _alive.Remove(copy);
        if (copy.CanRespawn)
            _pending.Add(new PendingRespawn(copy with { Life = copy.Life + 1 }, time + copy.Spawn.Respawn!.DelaySeconds));
    }

    /// <summary>Takes the copy <paramref name="id" /> out of the field for good, such as when it couldn't spawn.</summary>
    public void Withdraw(int id) => _alive.RemoveAll(c => c.Id == id);

    /// <summary>The pending respawns that are due but have no room under the cap.</summary>
    public IReadOnlyList<PendingRespawn> Held => _pending.Where(p => p.Held).ToList();

    /// <summary>
    ///     Puts the respawns due at mission time <paramref name="time" /> that fit under <paramref name="cap" /> back in the
    ///     field, in the order they were due; returns them to spawn. The first that doesn't fit is held, and so are the
    ///     ones after it; they stay pending and the ones that become held now are returned in <paramref name="newlyHeld" />.
    /// </summary>
    /// <param name="time">Mission time in seconds.</param>
    /// <param name="living">The force's units alive now.</param>
    /// <param name="cap">The most force units alive at once.</param>
    /// <param name="sizeOf">The units of a copy.</param>
    /// <param name="newlyHeld">The copies that became held on this call.</param>
    /// <param name="allies">The contract's allies alive now.</param>
    public IReadOnlyList<ForceCopy> Due(double time, int living, LivingCap cap, Func<ForceCopy, int> sizeOf, out IReadOnlyList<ForceCopy> newlyHeld,
        int allies = 0)
    {
        var due = new List<ForceCopy>();
        var held = new List<ForceCopy>();
        var blocked = false;
        foreach (var respawn in _pending.Where(p => p.At <= time).OrderBy(p => p.At).ToList())
        {
            var size = sizeOf(respawn.Copy);
            if (!blocked && cap.Admits(living, size, allies))
            {
                living += size;
                _pending.Remove(respawn);
                _alive.Add(respawn.Copy);
                due.Add(respawn.Copy);
                continue;
            }

            blocked = true;
            if (respawn.Held)
                continue;
            _pending[_pending.IndexOf(respawn)] = respawn with { Held = true };
            held.Add(respawn.Copy);
        }

        newlyHeld = held;
        return due;
    }
}
