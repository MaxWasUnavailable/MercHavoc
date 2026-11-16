using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace MercHavoc.Allies.Isolation;

/// <summary>
///     The game's static events that belong to the one player-controlled vehicle: input, loadout spawning, player
///     health and death, weapon-group switching, the ammo pools and the debug buttons. Every static event of these types
///     counts, so a new subscriber in a prefab is covered without naming its component type.
/// </summary>
internal static class PlayerEvents
{
    private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>The types whose static events are player-scoped.</summary>
    public static readonly Type[] Sources =
    [
        typeof(PlayerInputController),
        typeof(P_VehicleSpawner),
        typeof(PlayerHealthManager),
        typeof(PlayerHealthHandler),
        typeof(PlayerWeaponGroupsHandler),
        typeof(AmmoManager),
        typeof(PlayerAmmoManager),
        typeof(DebugButtons)
    ];

    /// <summary>The add accessors of <paramref name="source" />'s static events.</summary>
    public static IEnumerable<MethodBase> AddAccessors(Type source) =>
        source.GetEvents(StaticMembers).Select(e => e.GetAddMethod(true)).Where(method => method != null && method.IsStatic);

    /// <summary>True if <paramref name="handler" />'s target is a component of an allied unit.</summary>
    public static bool IsAllied(Delegate? handler) => handler?.Target is Component target && AlliedUnits.Owns(target);

    /// <summary>Removes every handler of an allied unit below <paramref name="root" />; returns what was removed.</summary>
    public static List<string> Detach(Transform root)
    {
        var removed = new List<string>();
        foreach (var (field, handlers) in Subscriptions())
        {
            var current = (Delegate?)field.GetValue(null);
            foreach (var handler in handlers.Where(h => IsBelow(h, root)))
            {
                current = Delegate.Remove(current, handler);
                removed.Add(Describe(field, handler));
            }

            field.SetValue(null, current);
        }

        return removed;
    }

    /// <summary>Handlers below <paramref name="root" /> still subscribed to a player-scoped event.</summary>
    public static IEnumerable<string> Remaining(Transform root) =>
        Subscriptions().SelectMany(s => s.handlers.Where(h => IsBelow(h, root)).Select(h => Describe(s.field, h)));

    /// <summary>The number of handlers per player-scoped event that has any.</summary>
    public static IEnumerable<string> Counts() =>
        Subscriptions().Where(s => s.handlers.Length > 0).Select(s => $"{s.field.DeclaringType!.Name}.{s.field.Name}={s.handlers.Length}");

    private static IEnumerable<(FieldInfo field, Delegate[] handlers)> Subscriptions() =>
        Sources
            .SelectMany(source => source.GetFields(StaticMembers))
            .Where(field => typeof(Delegate).IsAssignableFrom(field.FieldType))
            .Select(field => (field, ((Delegate?)field.GetValue(null))?.GetInvocationList() ?? []));

    private static bool IsBelow(Delegate handler, Transform root) =>
        handler.Target is Component target && target != null && target.transform.IsChildOf(root);

    private static string Describe(FieldInfo field, Delegate handler) =>
        $"{field.DeclaringType!.Name}.{field.Name} -> {handler.Method.DeclaringType?.Name}.{handler.Method.Name}";
}
