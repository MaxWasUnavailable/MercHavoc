using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MercHavoc.DevTools.Commands;

internal sealed class DumpStateCommand : ICommand
{
    public string Name => "dump-state";

    public string Usage => "";

    public string Description => "Shows the active scene, time scale and the state other plugins expose.";

    public string Execute(IReadOnlyList<string> args)
    {
        var active = SceneManager.GetActiveScene();
        var loaded = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).name);

        var lines = new List<string>
        {
            $"scene: {active.name} (#{active.buildIndex})",
            $"loaded-scenes: {string.Join(", ", loaded)}",
            $"time-scale: {Time.timeScale}"
        };
        lines.AddRange(DebugState.Snapshot().Select(e => $"{e.Key}: {e.Value}"));
        return string.Join("\n", lines);
    }
}
