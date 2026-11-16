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
///     them; buttons, toggles, scrollbars, sliders, scroll views and input fields lose their listeners (persistent ones
///     included) and toggles their group, and every kept script loses its serialized references to scene objects outside
///     the copy (in nested serializable objects, arrays and lists too), so the copy never writes into the game's own UI.
///     Only then is the copy moved to its parent and activated.
/// </summary>
internal static class NativeClone
{
    private const int MaxSeverDepth = 4;

    private static readonly HashSet<Type> KeptGameTypes = [typeof(ButtonDataSetter), typeof(LocalizedFontLoader)];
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
