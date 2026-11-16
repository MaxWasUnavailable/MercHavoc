using System;
using System.Collections.Generic;
using System.IO;
using MercHavoc.Core.ReleaseNotes;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     The release notes window opened from the version line (<see cref="VersionLine" />): each version's highlights
///     and generic lines, the running version first, from <see cref="FileName" /> next to the plugin. IMGUI in the
///     shared menu style; the game's UGUI input is suspended while it is open, and it closes when a scene loads.
/// </summary>
internal sealed class ReleaseNotesWindow : MonoBehaviour
{
    /// <summary>The release notes content file's name.</summary>
    public const string FileName = "release-notes.json";

    private const string CloseLabel = "Close";

    private readonly UguiInputBlock _inputBlock = new();
    private IReadOnlyList<Release> _releases = [];
    private bool _open;
    private bool _closeRequested;
    private Vector2 _scroll;

    /// <summary>
    ///     Adds the window to <paramref name="host" />, or returns null with the problem logged if the notes can't be
    ///     loaded from <paramref name="path" />.
    /// </summary>
    public static ReleaseNotesWindow? TryCreate(GameObject host, ILogger logger, string path)
    {
        ReleaseNotesFile file;
        try
        {
            file = ReleaseNotesFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"{MenuBranding.FeatureName}: could not read the release notes from {path}: {e.Message}; the version line is a plain label");
            return null;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        if (file.History == null)
        {
            logger.Error($"{MenuBranding.FeatureName}: {FileName} has problems; the version line is a plain label");
            return null;
        }

        if (file.History.Releases[0].Version != MyPluginInfo.PLUGIN_VERSION)
            logger.Warn($"{FileName} has no notes for {MyPluginInfo.PLUGIN_VERSION} as its newest version");
        var window = host.AddComponent<ReleaseNotesWindow>();
        window._releases = file.History.StartingWith(MyPluginInfo.PLUGIN_VERSION);
        return window;
    }

    public void Open()
    {
        _open = true;
        _scroll = Vector2.zero;
        _inputBlock.Suspend();
    }

    public void Close()
    {
        _open = false;
        _inputBlock.Resume();
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Close();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Close();

    private void OnGUI()
    {
        if (!_open)
            return;

        GUI.depth = -1;
        var (style, screenWidth) = MenuStyle.Begin();
        GUILayout.BeginArea(MenuStyle.Centered(screenWidth, 760, 740), style.Panel);
        Draw(style);
        GUILayout.EndArea();

        // Closed after the frame is drawn, so the layout doesn't change between its layout and repaint passes.
        if (_closeRequested)
        {
            _closeRequested = false;
            Close();
        }
    }

    private void Draw(MenuStyle style)
    {
        GUILayout.Label("Release notes", style.Title);
        GUILayout.Space(8);
        _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
        foreach (var release in _releases)
        {
            GUILayout.Label($"{MyPluginInfo.PLUGIN_NAME} {release.Version} ({(release.Unreleased ? "in development" : release.Date)})", style.Heading);
            foreach (var line in release.Highlights)
                GUILayout.Label($"• {line}", style.Label);
            foreach (var line in release.General)
                GUILayout.Label($"• {line}", style.Note);
            GUILayout.Space(16);
        }

        GUILayout.EndScrollView();
        if (MenuButton.Draw(CloseLabel, style.Button, GUILayout.Height(40)))
            _closeRequested = true;
    }
}
