using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Common.Gui;

/// <summary>
///     A copy of the title screen's confirmation panel (<c>OpeningScreenButtonPanel._confirmationPanel</c>) as a modal
///     (<see cref="OptionsModal" />): a text over the orange confirm button with its warning sign and the white cancel
///     button, or a notice with one button. Escape and Back cancel; the cancel button is selected on opening. The panel grows
///     to fit its text. Only the title screen has the panel; a plugin that uses it declares
///     <c>OpeningScreenButtonPanel._confirmationPanel</c> and <c>PanelNavigation._blockList</c> on its own feature.
/// </summary>
public sealed class ConfirmDialog : OptionsModal
{
    private const string PanelName = "ConfirmationPanel";
    private const string TextName = "Text (TMP)";
    private const string ConfirmName = "ConfirmButton";
    private const string CancelName = "CancelButton";
    private const string WarningName = "Image";
    private const float Margin = 16f;

    // The dim of the panel's own backdrop.
    private static readonly Color Dim = new(0f, 0f, 0f, 100f / 255f);

    private GameObject _template = null!;
    private string _text = "";
    private string? _confirmLabel;
    private Action? _onConfirm;
    private string _cancelLabel = "";
    private Button? _cancel;

    /// <summary>A description of what <paramref name="canvas" /> lacks for the dialog, or null if it has the panel.</summary>
    public static string? Missing(Canvas canvas) => Template(canvas) == null ? "confirmation panel" : null;

    /// <summary>Asks to confirm <paramref name="text" />: <paramref name="confirmLabel" /> closes the dialog and runs <paramref name="onConfirm" />.</summary>
    public static ConfirmDialog Confirm(Canvas canvas, string text, string confirmLabel, Action onConfirm, string cancelLabel = "Cancel") =>
        Open(canvas, text, confirmLabel, onConfirm, cancelLabel);

    /// <summary>Shows <paramref name="text" /> with one button that closes the dialog.</summary>
    public static ConfirmDialog Notice(Canvas canvas, string text, string closeLabel = "Close") =>
        Open(canvas, text, null, null, closeLabel);

    private static ConfirmDialog Open(Canvas canvas, string text, string? confirmLabel, Action? onConfirm, string cancelLabel)
    {
        var template = Template(canvas);
        if (template == null)
            throw new InvalidOperationException("The canvas has no confirmation panel.");
        return Show<ConfirmDialog>(canvas, "MercHavoc.Confirm", Dim, dialog =>
        {
            dialog._template = template;
            dialog._text = text;
            dialog._confirmLabel = confirmLabel;
            dialog._onConfirm = onConfirm;
            dialog._cancelLabel = cancelLabel;
        });
    }

    private static GameObject? Template(Canvas canvas)
    {
        foreach (var panel in canvas.GetComponentsInChildren<OpeningScreenButtonPanel>(true))
            if (panel._confirmationPanel != null && panel._confirmationPanel.transform.Find(PanelName) is { } found && found != null)
                return found.gameObject;
        return null;
    }

    protected override GameObject? FirstSelected => _cancel == null ? null : _cancel.gameObject;

    protected override void Build()
    {
        var panel = (RectTransform)NativeClone.Instantiate(_template, transform, "MercHavoc.ConfirmPanel").transform;
        var confirm = Part<Button>(panel, ConfirmName);
        var cancel = Part<Button>(panel, CancelName);
        if (_confirmLabel == null)
            DestroyImmediate(confirm.gameObject);
        else
        {
            Label(confirm, _confirmLabel);
            if (confirm.transform.Find(WarningName) is { } warning && warning != null)
                warning.gameObject.SetActive(true);
            confirm.onClick.AddListener(() =>
            {
                Close();
                _onConfirm?.Invoke();
            });
        }

        Label(cancel, _cancelLabel);
        cancel.onClick.AddListener(Close);
        _cancel = cancel;
        Fit(panel, Part<TMP_Text>(panel, TextName), (RectTransform)cancel.transform.parent);
    }

    // The text between the header and the buttons, the panel grown by what the text needs beyond its room.
    private void Fit(RectTransform panel, TMP_Text text, RectTransform buttons)
    {
        text.richText = false;
        text.parseCtrlCharacters = false;
        text.enableAutoSizing = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.alignment = TextAlignmentOptions.Center;
        text.text = _text;
        var corners = new Vector3[4];
        buttons.GetWorldCorners(corners);
        var buttonsTop = panel.InverseTransformPoint(corners[1]).y - panel.rect.yMin;
        text.rectTransform.GetWorldCorners(corners);
        var textTop = panel.InverseTransformPoint(corners[1]).y - panel.rect.yMin;
        var rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(Margin, buttonsTop + Margin);
        rect.offsetMax = new Vector2(-Margin, textTop - panel.rect.height - Margin / 2f);
        var room = panel.rect.height - buttonsTop - 1.5f * Margin - (panel.rect.height - textTop);
        var needed = text.GetPreferredValues(_text, panel.rect.width - 2f * Margin, 0f).y;
        if (needed > room)
            panel.sizeDelta += new Vector2(0f, needed - room);
    }

    private static void Label(Button button, string label)
    {
        var text = button.GetComponentInChildren<TMP_Text>(true);
        text.richText = false;
        text.text = label;
    }

    private static T Part<T>(Component panel, string name) where T : Component
    {
        var part = panel.GetComponentsInChildren<T>(true).FirstOrDefault(candidate => candidate.name == name);
        return part != null ? part : throw new InvalidOperationException($"The confirmation panel has no {name}.");
    }
}
