using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace MercHavoc.DevTools.Dumps;

/// <summary>
///     Describes a component by what Unity serializes: a game component's public and <c>[SerializeField]</c> fields,
///     with persistent <see cref="UnityEventBase" /> listeners as "target.method"; an animator's controller and clips;
///     a particle system's timing. Objects inside the prefab are written as paths, others as "name (type)".
/// </summary>
internal static class SerializedFields
{
    private const int MaxDepth = 3;
    private const int MaxElements = 32;

    public static object? Describe(Component component, PrefabDump prefab) => component switch
    {
        Animator a => new
        {
            controller = DumpFile.NameOf(a.runtimeAnimatorController),
            a.applyRootMotion,
            updateMode = a.updateMode.ToString(),
            clips = a.runtimeAnimatorController == null
                ? null
                : a.runtimeAnimatorController.animationClips.Select(c => new
                {
                    c.name,
                    length = PrefabDump.Round(c.length),
                    loop = c.isLooping,
                    events = c.events.Select(e => $"{PrefabDump.Round(e.time)}s {e.functionName}").ToArray()
                }).ToArray()
        },
        Animation a => new
        {
            clip = DumpFile.NameOf(a.clip),
            a.playAutomatically,
            clips = a.Cast<AnimationState>().Select(s => $"{s.name} {PrefabDump.Round(s.length)}s").ToArray()
        },
        ParticleSystem p => new
        {
            duration = PrefabDump.Round(p.main.duration),
            loop = p.main.loop,
            playOnAwake = p.main.playOnAwake,
            startDelay = PrefabDump.Round(p.main.startDelay.constant),
            startLifetime = PrefabDump.Round(p.main.startLifetime.constant)
        },
        Renderer r => new { sortingLayer = r.sortingLayerName, r.sortingOrder },
        MonoBehaviour m when IsGameType(m.GetType()) => Fields(m, prefab, 0),
        _ => null
    };

    private static bool IsGameType(Type type) =>
        type.Namespace == null || !(type.Namespace.StartsWith("UnityEngine") || type.Namespace.StartsWith("TMPro"));

    private static JObject Fields(object value, PrefabDump prefab, int depth)
    {
        var result = new JObject();
        for (var type = value.GetType(); type != null && type != typeof(MonoBehaviour) && type != typeof(object); type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (!IsSerialized(field) || result.ContainsKey(field.Name))
                    continue;
                try
                {
                    result[field.Name] = Value(field.GetValue(value), prefab, depth);
                }
                catch (Exception e)
                {
                    result[field.Name] = $"(error: {e.Message})";
                }
            }
        }

        return result;
    }

    private static bool IsSerialized(FieldInfo field) =>
        !field.IsNotSerialized && !field.IsInitOnly &&
        (field.IsPublic || field.GetCustomAttribute<SerializeField>() != null);

    private static JToken Value(object? value, PrefabDump prefab, int depth)
    {
        switch (value)
        {
            case null:
                return JValue.CreateNull();
            case Object o when o == null:
                return JValue.CreateNull();
            case GameObject go:
                return go.transform.root == prefab.Root.transform ? prefab.PathOf(go.transform) : $"{go.name} (GameObject)";
            case Component c:
                return c.transform.root == prefab.Root.transform ? $"{prefab.PathOf(c.transform)} ({c.GetType().Name})" : $"{c.name} ({c.GetType().Name})";
            case Object o:
                return $"{o.name} ({o.GetType().Name})";
            case UnityEventBase e:
                return new JArray(Enumerable.Range(0, e.GetPersistentEventCount()).Select(i =>
                {
                    var target = e.GetPersistentTarget(i);
                    var name = target switch
                    {
                        null => "(none)",
                        Component c when c.transform.root == prefab.Root.transform => $"{prefab.PathOf(c.transform)} ({c.GetType().Name})",
                        GameObject go when go.transform.root == prefab.Root.transform => prefab.PathOf(go.transform),
                        _ => $"{target.name} ({target.GetType().Name})"
                    };
                    return $"{name}.{e.GetPersistentMethodName(i)}";
                }));
            case string or bool or int or long or float or double:
                return value is float f ? PrefabDump.Round(f) : new JValue(value);
            case Enum en:
                return en.ToString();
            case LayerMask mask:
                return mask.value;
            case Vector2 v:
                return new JArray(PrefabDump.Round(v.x), PrefabDump.Round(v.y));
            case Vector3 v:
                return new JArray(PrefabDump.Round(v.x), PrefabDump.Round(v.y), PrefabDump.Round(v.z));
            case Color color:
                return $"#{ColorUtility.ToHtmlStringRGBA(color)}";
            case AnimationCurve curve:
                return curve.length == 0
                    ? "curve (empty)"
                    : $"curve {curve.length} keys, {PrefabDump.Round(curve.keys[0].time)}..{PrefabDump.Round(curve.keys[curve.length - 1].time)}s, " +
                      $"{PrefabDump.Round(curve.keys[0].value)} -> {PrefabDump.Round(curve.keys[curve.length - 1].value)}";
            case IEnumerable list when depth < MaxDepth:
                return new JArray(list.Cast<object?>().Take(MaxElements).Select(item => Value(item, prefab, depth + 1)));
            default:
                return depth < MaxDepth && value.GetType().IsSerializable ? Fields(value, prefab, depth + 1) : value.ToString();
        }
    }
}
