using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.ReleaseNotes;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Branding;

/// <summary>
///     Marks the menus of the modded game, the title screen and the main game menu alike: the menu window title reads
///     "MercHavoc.exe" with a red "Merc", a burning "Merc" is stamped over the title logo's "MECH", and the mod's version
///     is shown under the game's wherever the game shows its own; clicking it opens the release notes
///     (<see cref="ReleaseNotesScreen" />). Purely cosmetic: each element is applied on its own,
///     and one that can't be found or applied is logged and skipped, leaving the vanilla menu as it is. Runs on a hidden
///     persistent GameObject and brands each scene as it loads.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(VersionTextHandler), nameof(VersionTextHandler._text))]
internal sealed class MenuBranding : MonoBehaviour
{
    /// <summary>The self-check feature of the menu branding.</summary>
    public const string FeatureName = "Menu branding";

    // The elements each scene is expected to have; a missing one is logged. The title screen has all three.
    private static readonly Dictionary<string, BrandingElement[]> Expected = new()
    {
        ["OpeningScreen"] = [BrandingElement.WindowTitle, BrandingElement.Logo, BrandingElement.Version]
    };

    // The elements looked for in every scene, such as the version text of the main game menu's escape menu.
    private static readonly BrandingElement[] Anywhere = [BrandingElement.Version];

    private ILogger _logger = null!;
    private IReadOnlyList<Release>? _releases;

    /// <summary>Starts branding the menus, with the release notes read from <paramref name="releaseNotesPath" />.</summary>
    public static void Create(ILogger logger, string releaseNotesPath)
    {
        if (!Features.IsEnabled(typeof(MenuBranding)))
        {
            logger.Warn($"{FeatureName} is disabled by the self-check; the menus are left as they are");
            return;
        }

        var host = new GameObject("MercHavoc.MenuBranding") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        var branding = host.AddComponent<MenuBranding>();
        branding._logger = logger;
        branding._releases = ReleaseNotesScreen.Load(logger, releaseNotesPath);
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Brand(scene);

    private void Brand(Scene scene)
    {
        if (!scene.isLoaded)
            return;

        var expected = Expected.TryGetValue(scene.name, out var elements) ? elements : [];
        var branded = new List<string>();
        foreach (var element in expected.Union(Anywhere))
        {
            try
            {
                if (Apply(scene, element))
                    branded.Add(Describe(element));
                else if (expected.Contains(element))
                    _logger.Warn($"{FeatureName}: no {Describe(element)} in {scene.name}; left as it is");
            }
            catch (Exception e)
            {
                _logger.Error($"{FeatureName}: could not brand the {Describe(element)} in {scene.name}; left as it is", e);
            }
        }

        if (branded.Count > 0)
            _logger.Info($"{FeatureName}: {scene.name} has the {string.Join(", ", branded)}");
    }

    private bool Apply(Scene scene, BrandingElement element) => element switch
    {
        BrandingElement.WindowTitle => WindowTitle.TryBrand(scene),
        BrandingElement.Logo => LogoStamp.TryAdd(scene, _logger),
        BrandingElement.Version => VersionLine.TryAdd(scene, _releases is { } releases ? canvas => ReleaseNotesScreen.Open(canvas, releases, _logger) : null),
        _ => throw new ArgumentOutOfRangeException(nameof(element), element, null)
    };

    private static string Describe(BrandingElement element) => element switch
    {
        BrandingElement.WindowTitle => $"window title \"{WindowTitle.VanillaText}\"",
        BrandingElement.Logo => "title logo",
        BrandingElement.Version => "version text",
        _ => element.ToString()
    };

    private enum BrandingElement
    {
        WindowTitle,
        Logo,
        Version
    }
}
