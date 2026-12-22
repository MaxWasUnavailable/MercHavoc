using System;
using System.Collections.Generic;
using System.Diagnostics;
using MercHavoc.Common.Requirements;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Fixes;

/// <summary>
///     Keeps the game from crashing while explosions throw debris. Unity finishes the 2D world collision of a particle
///     system and its sub-emitters before <c>LateUpdate</c>, unless the system itself has no collision: then its
///     sub-emitters' collision can still read the physics world while the game's <c>LateUpdate</c> moves colliders. Such a
///     system gets 2D world collision with no layers, so its own particles still collide with nothing.
/// </summary>
/// <remarks>
///     Every loaded particle system is checked as a scene loads, prefabs included, so what is spawned from them later has
///     the fix. A prefab that is unloaded comes back without it, so every scene load is a full check. A system that
///     collides with planes has the same problem and is left as it is; the game has none with such sub-emitters.
/// </remarks>
[Feature("Explosion debris crash")]
internal static class SubEmitterCollisionFix
{
    /// <summary>Starts fixing the particle systems of every scene that loads, unless the self-check disabled the fix.</summary>
    public static void Start(ILogger logger)
    {
        if (!Features.IsEnabled(typeof(SubEmitterCollisionFix)))
            return;
        SceneManager.sceneLoaded += (scene, _) =>
        {
            try
            {
                var watch = Stopwatch.StartNew();
                var count = FixLoaded();
                if (count > 0)
                    logger.Info($"{scene.name}: fixed {count} particle system(s) in {watch.Elapsed.TotalMilliseconds:0} ms");
            }
            catch (Exception e)
            {
                logger.Error($"Could not fix the particle systems of {scene.name}", e);
            }
        };
    }

    // Fixes every loaded particle system that needs it, and returns how many did.
    private static int FixLoaded()
    {
        var count = 0;
        var seen = new HashSet<ParticleSystem>();
        foreach (var system in Resources.FindObjectsOfTypeAll<ParticleSystem>())
        {
            if (!system.subEmitters.enabled)
                continue;
            var collision = system.collision;
            seen.Clear();
            if (collision.enabled || !HasCollidingSubEmitter(system, seen))
                continue;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision2D;
            collision.collidesWith = 0;
            collision.enabled = true;
            count++;
        }

        return count;
    }

    // True when a sub-emitter of the system, or one of theirs, has 2D world collision. Systems already seen are
    // skipped, so sub-emitters that spawn each other end the search.
    private static bool HasCollidingSubEmitter(ParticleSystem system, HashSet<ParticleSystem> seen)
    {
        var subEmitters = system.subEmitters;
        if (!subEmitters.enabled || !seen.Add(system))
            return false;
        for (var i = 0; i < subEmitters.subEmittersCount; i++)
        {
            var subEmitter = subEmitters.GetSubEmitterSystem(i);
            if (subEmitter != null && (Collides(subEmitter.collision) || HasCollidingSubEmitter(subEmitter, seen)))
                return true;
        }

        return false;
    }

    private static bool Collides(ParticleSystem.CollisionModule collision) =>
        collision is { enabled: true, type: ParticleSystemCollisionType.World, mode: ParticleSystemCollisionMode.Collision2D };
}
