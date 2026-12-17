using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using MercHavoc.Common.Profiling;
using UnityEngine;

namespace MercHavoc.DevTools.Profiling;

/// <summary>
///     Times the frame callbacks (<c>Update</c>, <c>LateUpdate</c>, <c>FixedUpdate</c>, <c>OnGUI</c>) of the mod's and
///     the game's MonoBehaviours and the mod's Harmony patch methods, with a prefix that runs before and a postfix that
///     runs after every other patch of the method. The methods are patched at the first profile window and stay patched
///     for the session; they record only while a window runs. DevTools itself is not timed.
/// </summary>
internal static class MethodTimer
{
    private const string HarmonyId = "MaxWasUnavailable.MercHavoc.DevTools.Profile";
    private const string ModPrefix = "MaxWasUnavailable.";

    private static readonly HashSet<string> Callbacks = ["Update", "LateUpdate", "FixedUpdate", "OnGUI"];
    private static readonly HashSet<string> GameAssemblies = ["Assembly-CSharp", "Assembly-CSharp-firstpass", "AstarPathfindingProject"];
    private static readonly HashSet<string> PatchMethods = ["Prefix", "Postfix", "Finalizer"];

    private static readonly Dictionary<MethodBase, Total> Totals = new();
    private static readonly HashSet<MethodBase> ModPatched = [];
    private static int _mainThread;
    private static bool _recording;

    /// <summary>What was patched for timing, or null before the first window.</summary>
    public static Instrumentation? Instrumented { get; private set; }

    /// <summary>Patches the timed methods unless that is done; returns what was patched.</summary>
    public static Instrumentation Instrument()
    {
        if (Instrumented != null)
            return Instrumented;

        _mainThread = Thread.CurrentThread.ManagedThreadId;
        var harmony = new Harmony(HarmonyId);
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(MethodTimer), nameof(Begin))) { priority = Priority.First };
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(MethodTimer), nameof(End))) { priority = Priority.Last };
        int mod = 0, game = 0, gameFailed = 0;
        var modFailed = new List<string>();
        foreach (var (method, isMod) in Targets())
        {
            try
            {
                harmony.Patch(method, prefix, postfix);
                if (isMod)
                    mod++;
                else
                {
                    game++;
                    if (Harmony.GetPatchInfo(method)?.Owners.Any(o => o != HarmonyId && o.StartsWith(ModPrefix)) == true)
                        ModPatched.Add(method);
                }
            }
            catch (Exception)
            {
                if (isMod)
                    modFailed.Add(NameOf(method));
                else
                    gameFailed++;
            }
        }

        return Instrumented = new Instrumentation(mod, game, modFailed, gameFailed);
    }

    /// <summary>Clears the totals and starts recording.</summary>
    public static void Start()
    {
        Totals.Clear();
        _recording = true;
    }

    /// <summary>Stops recording and returns the time of each method called meanwhile, per frame of &lt;paramref name="frames" /&gt;.</summary>
    public static IReadOnlyList<MethodTime> Stop(int frames)
    {
        _recording = false;
        var msPerTick = 1000.0 / Stopwatch.Frequency;
        return Totals
            .Select(t => new MethodTime(NameOf(t.Key), t.Key.DeclaringType!.Assembly.GetName().Name, IsMod(t.Key.DeclaringType.Assembly),
                ModPatched.Contains(t.Key), t.Value.Ticks * msPerTick / frames, (double)t.Value.Calls / frames))
            .OrderByDescending(m => m.MsPerFrame)
            .ToList();
    }

    private static string NameOf(MethodBase method) => $"{method.DeclaringType!.FullName}.{method.Name}";

    private static bool IsMod(Assembly assembly) =>
        assembly.GetName().Name.StartsWith(ModPrefix) && assembly != typeof(MethodTimer).Assembly;

    private static IEnumerable<(MethodInfo Method, bool IsMod)> Targets()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var isMod = IsMod(assembly);
            if (!isMod && !GameAssemblies.Contains(assembly.GetName().Name))
                continue;
            foreach (var type in TypesOf(assembly).Where(t => !t.ContainsGenericParameters))
            {
                const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                if (typeof(MonoBehaviour).IsAssignableFrom(type))
                    foreach (var method in type.GetMethods(declared | BindingFlags.Instance)
                                 .Where(m => Callbacks.Contains(m.Name) && m.GetParameters().Length == 0 && !m.IsAbstract && !m.IsGenericMethod))
                        yield return (method, isMod);
                if (isMod)
                    foreach (var method in type.GetMethods(declared | BindingFlags.Static).Where(IsPatchMethod))
                        yield return (method, true);
            }
        }
    }

    private static bool IsPatchMethod(MethodInfo method) =>
        !method.IsGenericMethod &&
        (PatchMethods.Contains(method.Name) ||
         method.IsDefined(typeof(HarmonyPrefix), false) || method.IsDefined(typeof(HarmonyPostfix), false) || method.IsDefined(typeof(HarmonyFinalizer), false));

    private static IEnumerable<Type> TypesOf(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            return e.Types.Where(t => t != null);
        }
    }

    private static void Begin(out long __state) => __state = Stopwatch.GetTimestamp();

    private static void End(long __state, MethodBase __originalMethod)
    {
        if (!_recording || Thread.CurrentThread.ManagedThreadId != _mainThread)
            return;
        if (!Totals.TryGetValue(__originalMethod, out var total))
            Totals[__originalMethod] = total = new Total();
        total.Ticks += Stopwatch.GetTimestamp() - __state;
        total.Calls++;
    }

    private sealed class Total
    {
        public int Calls;
        public long Ticks;
    }

    /// <summary>The numbers of mod and game methods patched for timing, and those that could not be.</summary>
    public sealed record Instrumentation(int Mod, int Game, IReadOnlyList<string> ModFailed, int GameFailed);
}
