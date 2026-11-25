using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>Takes objects from a scene other than the one shown.</summary>
internal static class SceneImport
{
    private static Transform? _holder;

    /// <summary>
    ///     Loads the scene <paramref name="name" /> beside the loaded ones, with its objects switched off before their first
    ///     <c>Start</c>, hands it to <paramref name="take" /> and unloads it. What <paramref name="take" /> throws is thrown
    ///     once the scene is unloaded.
    /// </summary>
    public static IEnumerator Run(string name, Action<Scene> take)
    {
        Scene loaded = default;

        // Stays subscribed when the enumerator is abandoned, so a scene that loads late is switched off too.
        void SwitchOff(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != name)
                return;
            SceneManager.sceneLoaded -= SwitchOff;
            loaded = scene;
            foreach (var root in scene.GetRootGameObjects())
                root.SetActive(false);
        }

        SceneManager.sceneLoaded += SwitchOff;
        var load = SceneManager.LoadSceneAsync(name, LoadSceneMode.Additive);
        if (load == null)
        {
            SceneManager.sceneLoaded -= SwitchOff;
            throw new InvalidOperationException($"Scene '{name}' can't be loaded.");
        }

        while (!load.isDone)
            yield return null;
        if (!loaded.IsValid() || !loaded.isLoaded)
            throw new InvalidOperationException($"Scene '{name}' is gone.");

        Exception? failure = null;
        try
        {
            take(loaded);
        }
        catch (Exception e)
        {
            failure = e;
        }

        var unload = SceneManager.UnloadSceneAsync(loaded);
        while (unload is { isDone: false })
            yield return null;
        if (failure != null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>
    ///     A copy of the scene object <paramref name="source" /> that outlasts its scene and never wakes: it is switched on
    ///     under an object that isn't, so copies of it wake as those of a prefab.
    /// </summary>
    /// <remarks>
    ///     An <see cref="ObjectiveTarget" /> switches its <see cref="ObjectiveTarget.Target" /> off with itself
    ///     (<c>OnDisable</c>), which can be a part of the object, so the copy's is switched on.
    /// </remarks>
    public static GameObject Copy(GameObject source)
    {
        if (_holder == null)
        {
            var holder = new GameObject("MercHavoc.SceneImport") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            _holder = holder.transform;
        }

        var copy = Object.Instantiate(source, _holder);
        copy.name = source.name;
        copy.transform.position = Vector3.zero;
        copy.SetActive(true);
        var targets = source.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ObjectiveTarget>(true)).Select(t => t.Target);
        foreach (var target in targets.Where(t => t != null && t.transform.IsChildOf(source.transform)))
            Path(source.transform, target.transform).Aggregate(copy.transform, (parent, index) => parent.GetChild(index)).gameObject.SetActive(true);
        return copy;
    }

    // The child indices that lead from the object to the one below it.
    private static IEnumerable<int> Path(Transform from, Transform to)
    {
        var path = new Stack<int>();
        for (; to != from; to = to.parent)
            path.Push(to.GetSiblingIndex());
        return path;
    }
}
