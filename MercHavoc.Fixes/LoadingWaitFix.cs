using System;
using MercHavoc.Common.Requirements;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Fixes;

/// <summary>
///     Starts a load as soon as the loading screen is up. The game shows <c>LoadingScene</c> and starts to load the
///     mission or scene behind it a fixed second later, through an <c>Invoke</c> of <see cref="SceneLoadManager" />.
/// </summary>
/// <remarks>
///     The wait is shortened as the loading scene loads. A load called off with <c>CancelInvoke</c> stays off, whether
///     that happens before or after. Each load of the title screen brings another <see cref="SceneLoadManager" />, and all
///     of them load the scene asked for, so all are shortened alike: one left behind would load the scene again later.
/// </remarks>
[Feature("Loading without a fixed wait")]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.LoadLevel))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.StartLoadAsync))]
internal static class LoadingWaitFix
{
    private const string LoadingScene = "LoadingScene";

    // Above 0, so that the load starts after the loading scene's objects have, with the tip picked, and in the first frame that draws them.
    private const float Wait = 0.01f;

    /// <summary>Starts shortening the wait of every load, unless the self-check disabled the fix.</summary>
    public static void Start(ILogger logger)
    {
        if (!Features.IsEnabled(typeof(LoadingWaitFix)))
            return;
        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (scene.name != LoadingScene)
                return;
            try
            {
                foreach (var manager in Object.FindObjectsByType<SceneLoadManager>(FindObjectsSortMode.None))
                {
                    Shorten(manager, nameof(SceneLoadManager.LoadLevel));
                    Shorten(manager, nameof(SceneLoadManager.StartLoadAsync));
                }
            }
            catch (Exception e)
            {
                logger.Error("Could not shorten the wait of a load", e);
            }
        };
    }

    private static void Shorten(MonoBehaviour manager, string load)
    {
        if (!manager.IsInvoking(load))
            return;
        manager.CancelInvoke(load);
        manager.Invoke(load, Wait);
    }
}
