using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Copies parts of the game's UI without their game behaviour. A copy is made under an inactive staging object, so
///     no <c>Awake</c>, <c>OnEnable</c> or <c>Start</c> of the original's scripts runs; every script other than Unity's
///     UI and TextMeshPro components, <see cref="ButtonDataSetter" /> (the button colours and sounds),
///     <see cref="LocalizedFontLoader" /> and the types the caller keeps is destroyed, the localisation components with
///     them; buttons, toggles, dropdowns, scrollbars, sliders, scroll views and input fields lose their listeners
///     (persistent ones included) and toggles their group, and every kept script loses its serialized references to scene objects outside
///     the copy (in nested serializable objects, arrays and lists too), so the copy never writes into the game's own UI.
///     Only then is the copy moved to its parent and activated.
/// </summary>
internal static class NativeClone
{
    private const int MaxSeverDepth = 4;

    private static readonly HashSet<Type> KeptGameTypes = [typeof(ButtonDataSetter), typeof(LocalizedFontLoader)];
    private static readonly Dictionary<(GameObject Template, string Key), (GameObject Copy, object? State)> Prepared = new();
    private static Transform? _staging;

    /// <summary>A stripped, active copy of <paramref name="template" /> under <paramref name="parent" />.</summary>
    public static GameObject Instantiate(GameObject template, Transform parent, string name, params Type[] keep)
    {
        var copy = Stage(template, name);
        Strip(copy, keep);
        Place(copy, parent);
        return copy;
    }

    /// <summary>
    ///     Like <see cref="Instantiate" /> for a template that stays as it is (<see cref="NativeTemplates" />): the stripped
    ///     copy is made once and each call copies that.
    /// </summary>
    public static GameObject InstantiateCached(GameObject template, Transform parent, string name, params Type[] keep)
    {
        var (prepared, _) = Prepare<object?>(template, "stripped:" + string.Join(",", keep.Select(t => t.FullName)), copy =>
        {
            Strip(copy, keep);
            return null;
        });
        var copy = Stage(prepared, name);
        Place(copy, parent);
        return copy;
    }

    /// <summary>
    ///     A staged copy of the template part <paramref name="template" /> that <paramref name="prepare" /> has worked on,
    ///     and what it returned for the copies to use; <paramref name="prepare" /> runs once for each template and
    ///     <paramref name="key" />, later calls copy its result. The result is an inactive original: make copies of it with
    ///     <see cref="Stage" />. <see cref="Forget" /> drops them.
    /// </summary>
    public static (GameObject Prepared, T State) Prepare<T>(GameObject template, string key, Func<GameObject, T> prepare)
    {
        if (Prepared.TryGetValue((template, key), out var found) && found.Copy != null)
            return (found.Copy, (T)found.State!);

        var copy = Stage(template, template.name);
        var state = prepare(copy);
        Prepared[(template, key)] = (copy, state);
        return (copy, state);
    }

    /// <summary>Destroys the prepared copies, which the templates they were made from no longer back.</summary>
    public static void Forget()
    {
        foreach (var (copy, _) in Prepared.Values.Where(p => p.Copy != null))
            Object.Destroy(copy);
        Prepared.Clear();
    }

    /// <summary>The child indices from <paramref name="root" /> to <paramref name="part" />, to find the same part in a copy; null for null.</summary>
    public static int[]? PathTo(Transform root, Component? part)
    {
        if (part == null)
            return null;
        var path = new List<int>();
        for (var t = part.transform; t != root; t = t.parent)
            path.Insert(0, t.GetSiblingIndex());
        return path.ToArray();
    }

    /// <summary>The component of type <typeparamref name="T" /> on the part of <paramref name="root" /> that <paramref name="path" /> leads to (see <see cref="PathTo" />); null for no path.</summary>
    public static T? Follow<T>(Transform root, int[]? path) where T : Component
    {
        if (path == null)
            return null;
        var part = root;
        foreach (var index in path)
            part = part.GetChild(index);
        return part.GetComponent<T>();
    }

    /// <summary>
    ///     An inactive, unstripped copy of <paramref name="template" />, for a caller that reads the original scripts'
    ///     references before calling <see cref="Strip" /> and <see cref="Place" />.
    /// </summary>
    public static GameObject Stage(GameObject template, string name)
    {
        var copy = Object.Instantiate(template, Staging(), false);
        copy.name = name;
        return copy;
    }

    /// <summary>Destroys the game behaviour on a staged copy, keeping the scripts of the <paramref name="keep" /> types.</summary>
    public static void Strip(GameObject copy, params Type[] keep)
    {
        // Scripts that require others go first, so the required ones can be destroyed after them.
        var doomed = copy.GetComponentsInChildren<MonoBehaviour>(true)
            .Where(script => script != null && !IsKept(script.GetType(), keep))
            .OrderByDescending(script => script.GetType().IsDefined(typeof(RequireComponent), true))
            .ToList();
        foreach (var script in doomed)
            Object.DestroyImmediate(script);

        foreach (var button in copy.GetComponentsInChildren<Button>(true))
        {
            button.onClick = new Button.ButtonClickedEvent();
            button.navigation = Navigation.defaultNavigation;
        }

        foreach (var toggle in copy.GetComponentsInChildren<Toggle>(true))
        {
            toggle.onValueChanged = new Toggle.ToggleEvent();
            toggle.group = null;
            toggle.navigation = Navigation.defaultNavigation;
        }

        foreach (var dropdown in copy.GetComponentsInChildren<TMP_Dropdown>(true))
        {
            dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
            dropdown.navigation = Navigation.defaultNavigation;
        }

        // A scroll view links its scrollbars again when it is enabled.
        foreach (var scrollbar in copy.GetComponentsInChildren<Scrollbar>(true))
            scrollbar.onValueChanged = new Scrollbar.ScrollEvent();
        foreach (var slider in copy.GetComponentsInChildren<Slider>(true))
            slider.onValueChanged = new Slider.SliderEvent();
        foreach (var scroll in copy.GetComponentsInChildren<ScrollRect>(true))
            scroll.onValueChanged = new ScrollRect.ScrollRectEvent();
        foreach (var input in copy.GetComponentsInChildren<TMP_InputField>(true))
        {
            input.onValueChanged = new TMP_InputField.OnChangeEvent();
            input.onEndEdit = new TMP_InputField.SubmitEvent();
            input.onSubmit = new TMP_InputField.SubmitEvent();
            input.onSelect = new TMP_InputField.SelectionEvent();
            input.onDeselect = new TMP_InputField.SelectionEvent();
        }

        foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true).Where(s => s != null))
            Sever(script, script.GetType(), copy.transform, 0);
    }

    // Clears every serialized reference of a kept script (in nested serializable objects, arrays and lists too) to a
    // scene object outside the copy, so the copy never writes into the game's own UI; assets are kept.
    private static void Sever(object target, Type type, Transform copy, int depth)
    {
        if (depth > MaxSeverDepth)
            return;

        for (var current = type; current != null && current != typeof(MonoBehaviour) && current != typeof(object); current = current.BaseType)
        {
            foreach (var field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (!IsSerialized(field))
                    continue;

                var value = field.GetValue(target);
                switch (value)
                {
                    case Object reference when IsOutside(reference, copy):
                        field.SetValue(target, null);
                        break;
                    case Object:
                    case null:
                    case string:
                        break;
                    case IList list:
                        for (var i = 0; i < list.Count; i++)
                        {
                            if (list[i] is Object element && IsOutside(element, copy))
                                list[i] = null;
                            else if (list[i] != null && IsNested(list[i].GetType()))
                                Sever(list[i], list[i].GetType(), copy, depth + 1);
                        }

                        break;
                    default:
                        if (IsNested(value.GetType()))
                            Sever(value, value.GetType(), copy, depth + 1);
                        break;
                }
            }
        }
    }

    private static bool IsSerialized(FieldInfo field) =>
        (field.IsPublic && !field.IsNotSerialized) || field.IsDefined(typeof(SerializeField), false);

    // A serializable class or struct of the game's that Unity stores inside the script.
    private static bool IsNested(Type type) =>
        !type.IsPrimitive && !type.IsEnum && type.IsDefined(typeof(SerializableAttribute), false) && !typeof(Object).IsAssignableFrom(type);

    // A scene object that isn't part of the copy; assets (prefabs, data, sprites, fonts) have no scene.
    private static bool IsOutside(Object reference, Transform copy)
    {
        if (reference == null)
            return false;
        var gameObject = reference switch
        {
            GameObject go => go,
            Component component => component.gameObject,
            _ => null
        };
        return gameObject != null && gameObject.scene.IsValid() && !gameObject.transform.IsChildOf(copy);
    }

    /// <summary>Moves a staged copy under <paramref name="parent" /> and activates it.</summary>
    public static void Place(GameObject copy, Transform parent)
    {
        copy.transform.SetParent(parent, false);
        copy.SetActive(true);
    }

    private static bool IsKept(Type type, Type[] keep)
    {
        if (KeptGameTypes.Contains(type) || keep.Any(t => t.IsAssignableFrom(type)))
            return true;
        var ns = type.Namespace ?? "";
        return ns.StartsWith("UnityEngine.UI", StringComparison.Ordinal) || ns.StartsWith("TMPro", StringComparison.Ordinal);
    }

    private static Transform Staging()
    {
        if (_staging != null)
            return _staging;

        var staging = new GameObject("MercHavoc.NativeStaging") { hideFlags = HideFlags.HideAndDontSave };
        staging.SetActive(false);
        Object.DontDestroyOnLoad(staging);
        _staging = staging.transform;
        return _staging;
    }
}
