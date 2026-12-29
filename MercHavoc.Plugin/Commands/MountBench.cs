using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>What a mount bench checks.</summary>
/// <param name="Shooters">The variants whose weapons are checked.</param>
/// <param name="Target">The variant fired at.</param>
/// <param name="At">From where on lanes are looked for, to the right and up.</param>
/// <param name="Distance">How far ahead of its shooter a target is.</param>
/// <param name="Off">How far a shooter's hull starts turned off its target, in degrees counter-clockwise.</param>
/// <param name="Seconds">How long each shooter has.</param>
/// <param name="Everything">True for a report on every weapon, false for one on those that didn't fire.</param>
internal sealed record MountRun(IReadOnlyList<Variant> Shooters, Variant Target, Vector2 At, float Distance, float Off, float Seconds, bool Everything);

/// <summary>
///     Checks which weapons of a variant fire under AI control, for `merc-gunnery mounts`: an enemy-side shooter on Hold without
///     gunnery and a standing target on a strip of their own, as many at a time as there are strips clear of terrain.
/// </summary>
internal sealed class MountBench : MonoBehaviour
{
    private const float Clearing = 1f;
    private const float SampleInterval = 1f;

    private static MountBench? _instance;

    private readonly List<Lane> _lanes = [];
    private readonly List<string> _silent = [];
    private readonly List<string> _firing = [];
    private MountRun _run = null!;
    private List<Vector2> _strips = [];
    private int _next;
    private int _checked;
    private float _started;
    private float _nextSample;

    /// <summary>Starts <paramref name="run" /> in place of the running bench.</summary>
    /// <exception cref="CommandException">There is no clear ground for a lane.</exception>
    public static void Begin(MountRun run)
    {
        Stop();
        GunneryBench.Stop();
        var strips = GunneryBench.Strips(run.At, run.Distance, 0f, run.Shooters.Count);
        if (strips.Count == 0)
            throw new CommandException(FormattableString.Invariant($"No clear ground for a lane from {run.At.x:0},{run.At.y:0}"));
        var host = new GameObject("MercHavoc mount bench") { hideFlags = HideFlags.HideAndDontSave };
        _instance = host.AddComponent<MountBench>();
        _instance._run = run;
        _instance._strips = strips;
        _instance.Field();
    }

    /// <summary>What the running bench has found so far; null without one.</summary>
    public static string? Report() => _instance == null ? null : _instance.Describe();

    /// <summary>Ends the running bench and removes its vehicles.</summary>
    public static void Stop()
    {
        if (_instance == null)
            return;
        _instance.Clear();
        Destroy(_instance.gameObject);
        _instance = null;
    }

    private float Elapsed => Time.time - _started;

    private void Field()
    {
        foreach (var from in _strips.Take(_run.Shooters.Count - _next))
        {
            var variant = _run.Shooters[_next++];
            var shooter = EnemyVehicles.Spawn(variant, from, 0.01, _run.Distance);
            shooter.Command(AiOrder.Hold);
            GunneryBench.Toughen(shooter);
            shooter.GetComponentInChildren<Rigidbody2D>().transform.rotation = Quaternion.Euler(0f, 0f, 90f + _run.Off);

            var loadout = UnitLoadouts.Build(UnitVehicles.For(_run.Target, EnemyVehicles.Chassis(_run.Target)), _run.Target.Loadout, GameItems.Load().All);
            var target = AiVehicles.Spawn(loadout, from + new Vector2(0f, _run.Distance), UnitSide.Player, null, $"bench target {variant.Id}");
            target.enabled = false;
            GunneryBench.Toughen(target);
            _lanes.Add(new Lane(variant, shooter, target));
        }

        _started = Time.time;
        _nextSample = 0f;
    }

    private void Clear()
    {
        foreach (var lane in _lanes)
        {
            if (lane.Shooter != null)
                Destroy(lane.Shooter.gameObject);
            if (lane.Target != null)
                Destroy(lane.Target.gameObject);
        }

        _lanes.Clear();
    }

    private void Update()
    {
        if (_lanes.Count == 0)
        {
            if (_next < _run.Shooters.Count && Elapsed > _run.Seconds + Clearing)
                Field();
            return;
        }

        if (Elapsed >= _nextSample)
        {
            _nextSample += SampleInterval;
            foreach (var lane in _lanes.Where(lane => lane.Shooter != null))
                lane.Sample();
        }

        if (Elapsed <= _run.Seconds)
            return;
        foreach (var lane in _lanes)
        {
            if (lane.Shooter == null)
                continue;
            _checked++;
            lane.Sample();
            foreach (var mount in lane.Mounts)
                (mount.Last.Shots == 0 ? _silent : _firing).Add($"{lane.Variant.Id} mount {mount.Last.Mount}: {mount.Describe()}");
            if (lane.Mounts.Count == 0)
                _silent.Add($"{lane.Variant.Id}: no weapon had a target");
        }

        Clear();
    }

    private string Describe()
    {
        var report = new StringBuilder(FormattableString.Invariant(
            $"{_checked} of {_run.Shooters.Count} variant(s) checked on {_run.Target.Id} at {_run.Distance:0}, hull {_run.Off:0} off, {_run.Seconds:0} s: {_firing.Count} weapon(s) fired, {_silent.Count} didn't"));
        foreach (var line in _silent)
            report.Append("\nsilent ").Append(line);
        if (_run.Everything)
            foreach (var line in _firing)
                report.Append("\nfired ").Append(line);
        return report.ToString();
    }

    private sealed class Lane(Variant variant, AiVehicle shooter, AiVehicle target)
    {
        public readonly Variant Variant = variant;
        public readonly AiVehicle Shooter = shooter;
        public readonly AiVehicle Target = target;
        public readonly List<Mount> Mounts = [];

        public void Sample()
        {
            var bearings = Shooter.WeaponBearings();
            for (var i = 0; i < bearings.Count; i++)
            {
                if (i == Mounts.Count)
                    Mounts.Add(new Mount());
                Mounts[i].Take(bearings[i]);
            }
        }
    }

    private sealed class Mount
    {
        private readonly List<string> _off = [];
        private int _silent;
        private float _kick;

        public WeaponBearing Last { get; private set; } = null!;

        public void Take(WeaponBearing bearing)
        {
            Last = bearing;
            _off.Add(bearing.Off.ToString("0"));
            _kick = Mathf.Max(_kick, Mathf.Abs(bearing.Kick));
            if (bearing.Shots == 0)
                _silent++;
        }

        public string Describe() =>
            $"{Last.Weapon}, {Last.Shots} shots{(Last.Shots == 0 ? "" : $" from second {_silent}")}, {(Last.Reaches ? "in" : "out of")} reach, off by {string.Join(" ", _off)}, turns the hull at up to {_kick:0}/s, {(Last.Turrets.Length == 0 ? "fixed" : Last.Turrets)}";
    }
}
