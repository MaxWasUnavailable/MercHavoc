using System;
using System.IO;
using MercHavoc.Common.Commands;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.DevTools;

/// <summary>
///     Polls the command file and runs each line on the main thread through <see cref="CommandRegistry" />. Lives on
///     its own hidden <c>DontDestroyOnLoad</c> GameObject so it survives scene loads and the BepInEx manager object.
/// </summary>
internal sealed class CommandChannel : MonoBehaviour
{
    private const float PollIntervalSeconds = 0.5f;

    private ILogger _logger = null!;
    private float _nextPoll;

    /// <summary>The channel's component, which runs the coroutines of commands that span frames.</summary>
    public static CommandChannel Instance { get; private set; } = null!;

    public static void Create(ILogger logger)
    {
        var host = new GameObject("MercHavoc.DevTools.CommandChannel") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        Instance = host.AddComponent<CommandChannel>();
        Instance._logger = logger;
        File.WriteAllText(DevToolsPaths.ResponseFile, $"# Session started {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextPoll)
            return;
        _nextPoll = Time.unscaledTime + PollIntervalSeconds;

        try
        {
            foreach (var line in TakeCommands())
                Run(line.Trim());
        }
        catch (Exception e)
        {
            _logger.Error("Command channel failed", e);
        }
    }

    /// <summary>
    ///     Moves the command file aside before reading it, so every line runs at most once and lines appended meanwhile
    ///     land in a new file. Returns nothing while a writer still holds the file.
    /// </summary>
    private static string[] TakeCommands()
    {
        if (!File.Exists(DevToolsPaths.CommandFile))
            return [];

        var taken = DevToolsPaths.CommandFile + ".taken";
        File.Delete(taken);
        try
        {
            File.Move(DevToolsPaths.CommandFile, taken);
        }
        catch (IOException)
        {
            return [];
        }

        var lines = File.ReadAllLines(taken);
        File.Delete(taken);
        return lines;
    }

    private void Run(string line)
    {
        if (line.Length == 0 || line.StartsWith("#"))
            return;

        var result = CommandRegistry.Execute(line);
        var entry = $"> {line}\n{(result.Succeeded ? "OK" : "ERROR")}: {result.Message}";

        if (result.Exception != null)
            _logger.Error(entry, result.Exception);
        else if (result.Succeeded)
            _logger.Info(entry);
        else
            _logger.Warn(entry);

        try
        {
            File.AppendAllText(DevToolsPaths.ResponseFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {entry}\n");
        }
        catch (IOException e)
        {
            _logger.Warn($"Could not write the response for '{line}': {e.Message}");
        }
    }
}
