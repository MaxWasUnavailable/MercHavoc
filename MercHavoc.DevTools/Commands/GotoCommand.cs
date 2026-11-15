using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using UnityEngine.SceneManagement;

namespace MercHavoc.DevTools.Commands;

/// <summary>
///     Loads a build scene directly, bypassing the game's loading screen and mission setup.
/// </summary>
internal sealed class GotoCommand : ICommand
{
    public string Name => "goto";

    public string Usage => "<scene>";

    public string Description => "Loads a scene by name or build index; without one, lists the scenes.";

    public string Execute(IReadOnlyList<string> args)
    {
        var scenes = Enumerable.Range(0, SceneManager.sceneCountInBuildSettings)
            .Select(i => Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)))
            .ToList();
        var sceneList = string.Join(", ", scenes.Select((name, i) => $"{name} (#{i})"));

        if (args.Count == 0)
            throw new CommandException($"Usage: goto <scene>. Scenes: {sceneList}");

        var index = int.TryParse(args[0], out var number) && number >= 0 && number < scenes.Count
            ? number
            : scenes.FindIndex(name => string.Equals(name, args[0], StringComparison.OrdinalIgnoreCase));
        if (index < 0)
            throw new CommandException($"Unknown scene '{args[0]}'. Scenes: {sceneList}");

        SceneManager.LoadScene(index);
        return $"Loading {scenes[index]} (#{index})";
    }
}
