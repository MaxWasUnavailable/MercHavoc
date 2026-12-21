using System;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.ModMenu.UI;

/// <summary>
///     Adds the Mods button, a copy of Options, below Options on the title screen and in the escape menu of every scene. It
///     does so some frames after a scene has loaded, once the menus' own <c>Start</c> and what other mods do there have
///     run, and <see cref="MenuFit" /> makes room for it whatever else the menu holds.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._optionsButton))]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager._continueButton))]
internal sealed class ModsButtons : MonoBehaviour
{
    /// <summary>The self-check feature of the menu.</summary>
    public const string FeatureName = "Mods menu";

    private const string ButtonName = "MercHavoc.ModsButton";
    private const string OptionsName = "OptionsButton";
    private const string Label = "Mods";
    private const int FramesAfterLoad = 2;

    private ILogger _logger = null!;
    private int _due;

    /// <summary>Starts adding the button, unless the self-check disabled the menu.</summary>
    public static void Create(ILogger logger)
    {
        if (!Features.IsEnabled(typeof(ModsButtons)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; there is no Mods button");
            return;
        }

        var host = new GameObject("MercHavoc.ModMenu") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        var buttons = host.AddComponent<ModsButtons>();
        buttons._logger = logger;
        buttons._due = Time.frameCount + FramesAfterLoad;
        SceneManager.sceneLoaded += (_, _) => buttons._due = Time.frameCount + FramesAfterLoad;
    }

    private void Update()
    {
        if (_due == 0 || Time.frameCount < _due)
            return;
        _due = 0;
        foreach (var title in FindObjectsByType<OpeningScreenButtonPanel>(FindObjectsSortMode.None))
            Add("title screen", title._optionsButton, title._optionsButton == null ? null : title._optionsButton.transform.parent.parent, false);
        foreach (var menu in FindObjectsByType<UiEscapeMenuManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var options = menu._continueButton == null ? null : menu._continueButton.transform.parent.Find(OptionsName);
            Add("escape menu", options == null ? null : options.GetComponent<Button>(), options == null ? null : options.parent.parent.parent, true);
        }
    }

    // Adds the button to the column of buttons options is in, in the menu's window.
    private void Add(string menu, Button? options, Transform? window, bool inGame)
    {
        try
        {
            if (options == null || options.transform.parent.Find(ButtonName) != null)
                return;
            var canvas = options.GetComponentInParent<Canvas>(true).rootCanvas;
            if (OptionsParts.Missing(canvas) is { } missing)
            {
                _logger.Warn($"No Mods button in the {menu} of {options.gameObject.scene.name}: its {missing} wasn't found");
                return;
            }

            var column = options.transform.parent;
            var copy = NativeClone.Instantiate(options.gameObject, column, ButtonName);
            copy.transform.SetSiblingIndex(options.transform.GetSiblingIndex() + 1);
            copy.GetComponentInChildren<TMP_Text>(true).text = Label;
            copy.GetComponent<Button>().onClick.AddListener(() => Open(canvas, inGame));
            MenuFit.Attach((RectTransform)column, (RectTransform)window!);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not add the Mods button to the {menu}", e);
        }
    }

    private void Open(Canvas canvas, bool inGame)
    {
        try
        {
            ModsScreen.Open(canvas, inGame, _logger);
        }
        catch (Exception e)
        {
            _logger.Error("Could not open the mods screen", e);
        }
    }
}
