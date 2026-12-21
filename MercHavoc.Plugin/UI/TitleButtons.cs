using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The title screen's game buttons: Continue and New Game get MercHavoc's actions in place of the game's, and a
///     Load Game button, a copy of New Game, is added below New Game. Options and Exit stay the game's own.
/// </summary>
[Feature(TitleMenu.FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._continueButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._newGameButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._optionsButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._exitButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._confirmationButton))]
internal static class TitleButtons
{
    private const string LoadGameLabel = "Load Game";

    /// <summary>
    ///     Gives <paramref name="panel" />'s Continue and New Game buttons the actions passed, adds Load Game and returns
    ///     the Continue and Load Game buttons. The confirmation panel's button, which starts the game's own new game, is left
    ///     without an action.
    /// </summary>
    public static (Button Continue, Button LoadGame) TakeOver(OpeningScreenButtonPanel panel, Action onContinue, Action onNewGame, Action onLoadGame)
    {
        var continueButton = Required(panel._continueButton, "Continue");
        var newGameButton = Required(panel._newGameButton, "New Game");
        Rewire(continueButton, onContinue);
        Rewire(newGameButton, onNewGame);
        if (panel._confirmationButton != null)
            panel._confirmationButton.onClick = new Button.ButtonClickedEvent();

        var loadGameButton = AddCopy(newGameButton, LoadGameLabel, onLoadGame);
        LinkNavigation([continueButton, newGameButton, loadGameButton, panel._optionsButton, panel._exitButton]);
        return (continueButton, loadGameButton);
    }

    private static Button Required(Button button, string name) =>
        button != null ? button : throw new InvalidOperationException($"The title screen has no {name} button.");

    // A new click event drops the game's listeners along with any set in the scene.
    private static void Rewire(Button button, Action onClick)
    {
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => onClick());
    }

    private static Button AddCopy(Button template, string label, Action onClick)
    {
        // Cloned under an inactive holder so the copy's localisation components can be removed before they run;
        // otherwise they would overwrite the label with the template's localised one.
        var holder = new GameObject("MercHavoc.CloneHolder");
        holder.SetActive(false);
        var copy = Object.Instantiate(template.gameObject, holder.transform);
        copy.name = "MercHavoc.LoadGameButton";
        foreach (var component in copy.GetComponentsInChildren<Component>(true)
                     .Where(c => c != null && c.GetType().Namespace?.StartsWith("UnityEngine.Localization") == true))
            Object.DestroyImmediate(component);

        var text = copy.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.text = label;

        var button = copy.GetComponent<Button>();
        button.interactable = true;
        Rewire(button, onClick);

        copy.transform.SetParent(template.transform.parent, false);
        copy.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
        Object.Destroy(holder);
        return button;
    }

    /// <summary>
    ///     Makes keyboard and controller navigation follow the visual order. Buttons with explicit navigation are
    ///     re-chained top to bottom (without wrapping, as the game's); automatic navigation already follows the layout.
    /// </summary>
    private static void LinkNavigation(Button[] buttons)
    {
        var parent = buttons[0].transform.parent;
        var ordered = buttons
            .Where(b => b != null && b.transform.parent == parent)
            .OrderBy(b => b.transform.GetSiblingIndex())
            .ToList();
        if (ordered.All(b => b.navigation.mode != Navigation.Mode.Explicit))
            return;

        for (var i = 0; i < ordered.Count; i++)
        {
            var navigation = ordered[i].navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = i > 0 ? ordered[i - 1] : null;
            navigation.selectOnDown = i < ordered.Count - 1 ? ordered[i + 1] : null;
            ordered[i].navigation = navigation;
        }
    }
}
