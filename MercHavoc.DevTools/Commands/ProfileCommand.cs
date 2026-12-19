using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Profiling;
using MercHavoc.DevTools.Profiling;
using Newtonsoft.Json;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class ProfileCommand : ICommand
{
    private const int ListedMethods = 15;
    private const float WarmUpSeconds = 2f;

    private static ProfileResult? _last;
    private static string? _running;

    public string Name => "profile";

    public string Usage => "<seconds> <label> | status | last";

    public string Description =>
        "Measures the frames over a window and the time a frame spends in each frame callback of the mod and the game and in each of the mod's " +
        "Harmony patch methods, against the release bounds; writes the result to BepInEx/config/MercHavoc/profile/<label>.json. " +
        "The first window patches the timed methods, which stay patched for the session.";

    public string Execute(IReadOnlyList<string> args)
    {
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "status":
                return _running == null ? "idle" : $"measuring {_running}";
            case "last":
                return _last == null ? "No profile window yet" : Describe(_last);
            case var seconds when args.Count == 2 && float.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) && duration > 0:
                return Begin(duration, args[1]);
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static string Begin(float seconds, string label)
    {
        if (_running != null)
            throw new CommandException($"Already measuring {_running}");
        if (label.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new CommandException($"Invalid label '{label}'");

        Directory.CreateDirectory(DevToolsPaths.ProfileDirectory);
        File.Delete(PathOf(label));
        var first = MethodTimer.Instrumented == null;
        var instrumented = MethodTimer.Instrument();
        _running = label;
        CommandChannel.Instance.StartCoroutine(Measure(seconds, first ? WarmUpSeconds : 0f, label, instrumented));
        return $"Measuring {label} for {seconds:0.#} s; timing {instrumented.Mod} mod and {instrumented.Game} game methods " +
               $"({instrumented.ModFailed.Count} mod and {instrumented.GameFailed} game methods could not be patched)";
    }

    private static IEnumerator Measure(float seconds, float warmUp, string label, MethodTimer.Instrumentation instrumented)
    {
        var host = CommandChannel.Instance.gameObject;
        var steps = host.GetComponent<FixedStepCounter>();
        if (steps == null)
            steps = host.AddComponent<FixedStepCounter>();
        // The command's own frame is left out, and after patching the frames that compile the patched methods.
        yield return null;
        if (warmUp > 0)
            yield return new WaitForSecondsRealtime(warmUp);
        var frames = new List<double>();
        var firstStep = steps.Steps;
        var collections = GC.CollectionCount(0);
        var last = Time.realtimeSinceStartupAsDouble;
        var end = last + seconds;
        MethodTimer.Start();
        try
        {
            while (last < end)
            {
                yield return null;
                var now = Time.realtimeSinceStartupAsDouble;
                frames.Add((now - last) * 1000.0);
                last = now;
            }
        }
        finally
        {
            var methods = MethodTimer.Stop(Math.Max(frames.Count, 1));
            _running = null;
            if (frames.Count > 0)
            {
                var window = new ProfileWindow(label, FrameStatistics.Of(frames, steps.Steps - firstStep, GC.CollectionCount(0) - collections), methods,
                    instrumented.ModFailed.Count);
                _last = new ProfileResult(window, ProfileBounds.Release, instrumented);
                File.WriteAllText(PathOf(label), JsonConvert.SerializeObject(_last, Formatting.Indented));
            }
        }
    }

    private static string PathOf(string label) => Path.Combine(DevToolsPaths.ProfileDirectory, $"{label}.json");

    private static string Describe(ProfileResult result)
    {
        var w = result.Window;
        var f = w.Frames;
        var lines = new List<string>
        {
            $"{w.Label}: {(result.Passed ? "pass" : "FAIL")} | {f.Frames} frames, mean {f.MeanMs:0.00} ms, median {f.MedianMs:0.00}, p95 {f.P95Ms:0.00}, max {f.MaxMs:0.0}, " +
            $"{f.FixedStepsPerFrame:0.00} fixed steps a frame, {f.Collections} collections",
            $"mod {w.ModMsPerFrame:0.000} ms a frame ({w.ModShare:P1}), game {w.GameMsPerFrame:0.000} ms; bounds: share {result.Bounds.ModShare:P0}, method {result.Bounds.MethodMs:0.0##} ms"
        };
        lines.AddRange(result.Failures.Select(failure => $"  over: {failure}"));
        lines.AddRange(w.Methods.Take(ListedMethods).Select(m =>
            $"  {m.MsPerFrame:0.000} ms, {m.CallsPerFrame:0.#} calls: {(m.IsMod ? "mod " : "")}{m.Method}{(m.ModPatched ? " (mod patched)" : "")}"));
        return string.Join("\n", lines);
    }

    /// <summary>A profile window with the bounds it is held to and what it was measured with.</summary>
    private sealed record ProfileResult(ProfileWindow Window, ProfileBounds Bounds, MethodTimer.Instrumentation Instrumented)
    {
        public IReadOnlyList<string> Failures => Window.Failures(Bounds);

        public bool Passed => Failures.Count == 0;
    }

    private sealed class FixedStepCounter : MonoBehaviour
    {
        public int Steps { get; private set; }

        private void FixedUpdate() => Steps++;
    }
}
