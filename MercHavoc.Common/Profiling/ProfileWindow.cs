using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Common.Profiling;

/// <summary>Frame times of a profile window, in milliseconds.</summary>
public sealed record FrameStatistics(int Frames, double MeanMs, double MedianMs, double P95Ms, double MaxMs, double FixedStepsPerFrame, int Collections)
{
    /// <summary>The statistics of <paramref name="frameMs" />, with the fixed steps and garbage collections over them.</summary>
    public static FrameStatistics Of(IReadOnlyCollection<double> frameMs, int fixedSteps, int collections)
    {
        if (frameMs.Count == 0)
            throw new ArgumentException("A profile window needs at least one frame.", nameof(frameMs));
        var sorted = frameMs.OrderBy(ms => ms).ToList();
        var middle = sorted.Count / 2;
        var median = sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        var p95 = sorted[(int)Math.Ceiling(0.95 * sorted.Count) - 1];
        return new FrameStatistics(sorted.Count, sorted.Average(), median, p95, sorted[^1], (double)fixedSteps / sorted.Count, collections);
    }
}

/// <summary>
///     The time a frame spends in one timed method: a frame callback (<c>Update</c>, <c>LateUpdate</c>,
///     <c>FixedUpdate</c>, <c>OnGUI</c>) or one of the mod's Harmony patch methods. A game method's time includes the
///     mod patches it carries (<paramref name="ModPatched" />).
/// </summary>
public sealed record MethodTime(string Method, string Assembly, bool IsMod, bool ModPatched, double MsPerFrame, double CallsPerFrame);

/// <summary>
///     The pass mark of a profile window: the mod's share of the mean frame time and the time a frame spends in any
///     one mod method.
/// </summary>
public sealed record ProfileBounds(double ModShare, double MethodMs)
{
    /// <summary>The bounds a release's profile run is held to.</summary>
    public static ProfileBounds Release { get; } = new(0.30, 2.5);
}

/// <summary>What a frame spent over a profile window, and in which timed methods.</summary>
public sealed record ProfileWindow(string Label, FrameStatistics Frames, IReadOnlyList<MethodTime> Methods, int ModMethodsNotTimed)
{
    /// <summary>The time a frame spends in the mod's timed methods.</summary>
    public double ModMsPerFrame => Methods.Where(m => m.IsMod).Sum(m => m.MsPerFrame);

    /// <summary>The time a frame spends in the game's timed methods, the mod patches they carry included.</summary>
    public double GameMsPerFrame => Methods.Where(m => !m.IsMod).Sum(m => m.MsPerFrame);

    /// <summary>The mod's time as a share of the mean frame time.</summary>
    public double ModShare => ModMsPerFrame / Frames.MeanMs;

    /// <summary>Why the window misses <paramref name="bounds" />; empty when it passes.</summary>
    public IReadOnlyList<string> Failures(ProfileBounds bounds)
    {
        var failures = new List<string>();
        if (ModMethodsNotTimed > 0)
            failures.Add($"{ModMethodsNotTimed} mod method(s) could not be timed");
        if (ModShare > bounds.ModShare)
            failures.Add($"mod share {ModShare:P1} over {bounds.ModShare:P0}");
        failures.AddRange(Methods.Where(m => m.IsMod && m.MsPerFrame > bounds.MethodMs)
            .OrderByDescending(m => m.MsPerFrame)
            .Select(m => $"{m.Method} {m.MsPerFrame:0.000} ms a frame, over {bounds.MethodMs:0.0##} ms"));
        return failures;
    }
}
