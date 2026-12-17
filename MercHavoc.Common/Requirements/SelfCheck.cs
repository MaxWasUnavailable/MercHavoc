using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MercHavoc.Common.Patching;

namespace MercHavoc.Common.Requirements;

/// <summary>
///     Startup self-check: verifies that the game members each feature relies on exist in the running game build.
///     Checked are the targets of every patch class's <see cref="HarmonyPatch" /> attributes and every
///     <see cref="RequiresMemberAttribute" />, grouped by <see cref="FeatureAttribute" />.
/// </summary>
public static class SelfCheck
{
    private const BindingFlags DeclaredMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    // Features.IsEnabled asks per frame; reading the attribute each time would cost a reflection lookup.
    private static readonly ConcurrentDictionary<Type, string> FeatureNames = new();

    /// <summary>Checks the requirements declared by <paramref name="types" />.</summary>
    public static SelfCheckReport Run(IEnumerable<Type> types)
    {
        var features = new Dictionary<string, FeatureCheck>();

        foreach (var type in types.Where(IsChecked))
        {
            var name = FeatureOf(type);
            if (!features.TryGetValue(name, out var feature))
                features.Add(name, feature = new FeatureCheck(name));

            foreach (var requirement in Requirements(type))
                feature.Add(requirement);
        }

        return new SelfCheckReport(features.Values.OrderBy(f => f.Name, StringComparer.Ordinal).ToList());
    }

    internal static string FeatureOf(Type type) =>
        FeatureNames.GetOrAdd(type, t => t.GetCustomAttribute<FeatureAttribute>(false)?.Name ?? t.FullName!);

    private static bool IsChecked(Type type) =>
        Patcher.IsPatchClass(type) || type.IsDefined(typeof(FeatureAttribute), false) || type.IsDefined(typeof(RequiresMemberAttribute), false);

    private static IReadOnlyList<RequirementCheck> Requirements(Type type)
    {
        try
        {
            return PatchTargets(type).Concat(RequiredMembers(type)).ToList();
        }
        catch (Exception e)
        {
            // Attribute arguments that reference a type missing from the game fail to load.
            return [new RequirementCheck(type.FullName!, $"requirements could not be read: {e.Message}")];
        }
    }

    private static IEnumerable<RequirementCheck> PatchTargets(Type type)
    {
        if (!Patcher.IsPatchClass(type))
            return [];

        var classTarget = HarmonyMethodExtensions.GetMergedFromType(type);
        var methodTargets = type.GetMethods(DeclaredMembers)
            .Where(method => method.IsDefined(typeof(HarmonyPatch), false))
            .Select(method => classTarget.Merge(HarmonyMethodExtensions.GetMergedFromMethod(method)));

        return methodTargets.Prepend(classTarget)
            .Where(target => target.declaringType != null && (target.methodName != null || target.methodType == MethodType.Constructor))
            .Select(CheckPatchTarget);
    }

    private static RequirementCheck CheckPatchTarget(HarmonyMethod target)
    {
        var type = target.declaringType;
        return Check($"{type.Name}.{target.methodName ?? ".ctor"}", () => target.methodType switch
        {
            MethodType.Getter => (MethodBase?)AccessTools.DeclaredPropertyGetter(type, target.methodName),
            MethodType.Setter => AccessTools.DeclaredPropertySetter(type, target.methodName),
            MethodType.Constructor => AccessTools.DeclaredConstructor(type, target.argumentTypes),
            _ => AccessTools.DeclaredMethod(type, target.methodName, target.argumentTypes)
        } != null);
    }

    private static IEnumerable<RequirementCheck> RequiredMembers(Type type) =>
        type.GetCustomAttributes<RequiresMemberAttribute>(false)
            .Select(required => Check($"{required.Type.Name}.{required.Member}", () => HasMember(required.Type, required.Member)));

    private static bool HasMember(Type type, string name)
    {
        for (var current = type; current != null; current = current.BaseType)
            if (current.GetMember(name, DeclaredMembers).Length > 0)
                return true;

        return false;
    }

    private static RequirementCheck Check(string member, Func<bool> exists)
    {
        try
        {
            return new RequirementCheck(member, exists() ? null : "not found");
        }
        catch (AmbiguousMatchException)
        {
            return new RequirementCheck(member, "ambiguous, the name is overloaded");
        }
        catch (Exception e)
        {
            return new RequirementCheck(member, e.Message);
        }
    }
}
