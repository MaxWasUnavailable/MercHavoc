using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Patching;

namespace MercHavoc.Common.Requirements;

/// <summary>
///     The startup self-check results per plugin assembly, for services that use game members without a patch
///     (event subscriptions, publicized fields). Such a service checks <see cref="IsEnabled" /> before it hooks into
///     the game. <see cref="Patcher.ApplyPatches" /> publishes each assembly's result.
/// </summary>
public static class Features
{
    private static readonly Dictionary<Assembly, SelfCheckReport> Reports = new();

    /// <summary>
    ///     True if the feature <paramref name="type" /> belongs to passed the self-check of its assembly. False if it
    ///     failed, or if no self-check has run for that assembly yet.
    /// </summary>
    public static bool IsEnabled(Type type) => Reports.TryGetValue(type.Assembly, out var report) && report.IsEnabled(type);

    /// <summary>The features checked so far, of every assembly.</summary>
    public static IReadOnlyList<FeatureCheck> All => Reports.Values.SelectMany(report => report.Features).ToList();

    internal static void Publish(Assembly assembly, SelfCheckReport report) => Reports[assembly] = report;
}
