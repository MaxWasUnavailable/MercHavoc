using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace MercHavoc.Common.Items;

/// <summary>
///     The prefabs that the game's components reference in their fields, such as a weapon's projectile, a projectile's
///     explosion or the shots of its sub-munitions: prefab assets and runtime templates
///     (<see cref="ItemCopies.IsTemplate" />), never other objects of a scene.
/// </summary>
public static class PrefabReferences
{
    private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static readonly Assembly GameAssembly = typeof(HitHandler).Assembly;
    private static readonly Dictionary<Type, IReadOnlyList<FieldInfo>> FieldsByType = new();

    /// <summary>The prefabs that the components below <paramref name="root" /> reference.</summary>
    public static IEnumerable<GameObject> Of(GameObject root) =>
        from component in Components(root)
        from field in Fields(component)
        from prefab in Prefabs(field.GetValue(component))
        select prefab;

    /// <summary><paramref name="root" /> and every prefab reached from it through references, each once.</summary>
    public static IReadOnlyCollection<GameObject> Reachable(GameObject root)
    {
        var reached = new HashSet<GameObject> { root };
        var open = new Queue<GameObject>(reached);
        while (open.Count > 0)
            foreach (var prefab in Of(open.Dequeue()))
                if (reached.Add(prefab))
                    open.Enqueue(prefab);
        return reached;
    }

    /// <summary>
    ///     Points the components below <paramref name="root" /> at the replacements of the prefabs they reference; a prefab
    ///     whose <paramref name="replacement" /> is null keeps its references.
    /// </summary>
    public static void Replace(GameObject root, Func<GameObject, GameObject?> replacement)
    {
        foreach (var component in Components(root))
        foreach (var field in Fields(component))
            switch (field.GetValue(component))
            {
                case GameObject prefab when Replacement(prefab) is { } replaced:
                    field.SetValue(component, replaced);
                    break;
                case Component reference when Prefab(reference) is { } prefab && replacement(prefab) is { } replaced:
                    field.SetValue(component, replaced.GetComponent(reference.GetType()));
                    break;
                case IList<GameObject> prefabs:
                    for (var i = 0; i < prefabs.Count; i++)
                        if (Replacement(prefabs[i]) is { } replaced)
                            prefabs[i] = replaced;
                    break;
            }

        GameObject? Replacement(GameObject prefab) => IsPrefab(prefab) ? replacement(prefab) : null;
    }

    private static IEnumerable<MonoBehaviour> Components(GameObject root) =>
        root.GetComponentsInChildren<MonoBehaviour>(true).Where(component => component != null && component.GetType().Assembly == GameAssembly);

    private static IEnumerable<GameObject> Prefabs(object? value) => value switch
    {
        GameObject prefab when IsPrefab(prefab) => [prefab],
        Component reference when Prefab(reference) is { } prefab => [prefab],
        IList<GameObject> prefabs => prefabs.Where(IsPrefab),
        _ => []
    };

    // The prefab a component reference stands for, the one whose root the component is on; null for any other component.
    private static GameObject? Prefab(Component reference)
    {
        if (reference == null)
            return null;
        var gameObject = reference.gameObject;
        return ItemCopies.IsTemplate(gameObject) || (reference.transform.parent == null && IsPrefab(gameObject)) ? gameObject : null;
    }

    private static bool IsPrefab(GameObject gameObject) => gameObject != null && (!gameObject.scene.IsValid() || ItemCopies.IsTemplate(gameObject));

    private static IReadOnlyList<FieldInfo> Fields(MonoBehaviour component)
    {
        var type = component.GetType();
        if (FieldsByType.TryGetValue(type, out var known))
            return known;

        var fields = new List<FieldInfo>();
        for (var declaring = type; declaring != null && declaring.Assembly == GameAssembly; declaring = declaring.BaseType)
            fields.AddRange(declaring.GetFields(InstanceFields).Where(field => CanReference(field.FieldType)));
        return FieldsByType[type] = fields;
    }

    private static bool CanReference(Type type) =>
        type == typeof(GameObject) || type == typeof(GameObject[]) || type == typeof(List<GameObject>) || typeof(Component).IsAssignableFrom(type);
}
