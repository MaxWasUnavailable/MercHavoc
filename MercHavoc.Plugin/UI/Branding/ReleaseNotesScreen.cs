using System;
using System.Collections.Generic;
using System.IO;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.ReleaseNotes;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     The release notes, a modal (<see cref="OptionsModal" />) of the options panel's parts opened from the version line
///     (<see cref="VersionLine" />) over the title screen or the escape menu: each version's highlights and generic lines,
///     the running version first, from <see cref="FileName" /> next to the plugin, and Close. Escape and the gamepad's Back
///     close it too.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
internal sealed class ReleaseNotesScreen : OptionsModal
{
    /// <summary>The self-check feature of the release notes.</summary>
    public const string FeatureName = "Release notes";

    /// <summary>The release notes content file's name.</summary>
    public const string FileName = "release-notes.json";

    private const int Padding = 16;
    private const float Spacing = 8f;
    private const float ActionWidth = 160f;
    private const float ActionHeight = 40f;
    private const float TitleSize = 24f;
    private static readonly Vector2 WindowMin = new(0.26f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.74f, 0.92f);

    private IReadOnlyList<Release> _releases = [];
    private Button? _close;

    /// <summary>
    ///     The releases in <paramref name="path" />, the running version first, or null with the problem logged if the
    ///     notes can't be loaded or the feature is disabled.
    /// </summary>
    public static IReadOnlyList<Release>? Load(ILogger logger, string path)
    {
        if (!Features.IsEnabled(typeof(ReleaseNotesScreen)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; the version line is a plain label");
            return null;
        }

        ReleaseNotesFile file;
        try
        {
            file = ReleaseNotesFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"{FeatureName}: could not read {path}: {e.Message}; the version line is a plain label");
            return null;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        if (file.History == null)
        {
            logger.Error($"{FeatureName}: {FileName} has problems; the version line is a plain label");
            return null;
        }

        if (file.History.Releases[0].Version != MyPluginInfo.PLUGIN_VERSION)
            logger.Warn($"{FileName} has no notes for {MyPluginInfo.PLUGIN_VERSION} as its newest version");
        return file.History.StartingWith(MyPluginInfo.PLUGIN_VERSION);
    }

    /// <summary>Shows <paramref name="releases" /> over the root canvas <paramref name="canvas" />, unless they show; a failure is logged.</summary>
    public static void Open(Canvas canvas, IReadOnlyList<Release> releases, ILogger logger)
    {
        if (Showing<ReleaseNotesScreen>())
            return;
        try
        {
            Show<ReleaseNotesScreen>(canvas, "MercHavoc.ReleaseNotes", ScreenDim, screen => screen._releases = releases);
        }
        catch (Exception e)
        {
            logger.Error("Could not show the release notes", e);
        }
    }

    protected override GameObject? FirstSelected => _close == null ? null : _close.gameObject;

    protected override void Build()
    {
        var window = (RectTransform)new GameObject("MercHavoc.ReleaseNotesWindow", typeof(RectTransform)).transform;
        window.SetParent(transform, false);
        OptionsParts.Span(window, WindowMin, WindowMax);
        var column = OptionsParts.Column(Parts.Window(window), Spacing);
        column.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Padding, Padding, Padding + 4, Padding);

        Parts.Text(column, "Release Notes", TitleSize);
        var list = Parts.ScrollList(column, Spacing);
        foreach (var release in _releases)
        {
            Parts.Section(list, $"{MyPluginInfo.PLUGIN_NAME} {release.Version} ({(release.Unreleased ? "in development" : release.Date)})");
            foreach (var line in release.Highlights)
                Parts.Text(list, $"• {line}");
            foreach (var line in release.General)
                Parts.Text(list, $"• {line}", color: OptionsParts.MutedColor);
        }

        var actions = OptionsParts.Row(column, Spacing);
        OptionsParts.Widen(OptionsParts.Slot(actions, 0f));
        var slot = OptionsParts.Slot(actions, ActionWidth);
        OptionsParts.Size(slot, ActionWidth, ActionHeight);
        _close = Parts.Button(slot, "Close", Close);
        OptionsParts.Navigable(window);
    }
}
