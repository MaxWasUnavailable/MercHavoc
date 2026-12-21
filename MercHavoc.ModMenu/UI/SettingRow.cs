using System;
using System.Collections.Generic;
using MercHavoc.Common.Gui;
using MercHavoc.ModMenu.Model;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MercHavoc.ModMenu.UI;

/// <summary>
///     A setting's row: its name, the widget that edits it and Reset, and below them its description and default and, after
///     a value it doesn't take, why. Each change goes through <c>changed</c>, so the screen shows what else it changed.
/// </summary>
internal sealed class SettingRow
{
    private const float WidgetWidth = 420f;
    private const float NumberWidth = 110f;
    private const float ButtonWidth = 90f;
    private const float NoteSize = 15f;
    private const string CapturePrompt = "Press a key";

    private readonly OptionsParts _parts;
    private readonly Setting _setting;
    private readonly Action _changed;
    private readonly Action<SettingRow> _capture;
    private readonly Action _refresh;
    private readonly Button _reset;
    private readonly TMP_Text _problem;
    private readonly bool _canChange;

    public SettingRow(OptionsParts parts, Transform parent, Setting setting, bool inGame, Action changed, Action<SettingRow> capture)
    {
        _parts = parts;
        _setting = setting;
        _changed = changed;
        _capture = capture;
        _canChange = setting.CanChange(inGame);

        var column = OptionsParts.Column(parent, 2f);
        var row = OptionsParts.Row(column, 12f);
        OptionsParts.Widen(parts.Text(row, setting.Name));
        var controls = new List<Selectable>();
        _refresh = Widget(OptionsParts.Slot(row, WidgetWidth), controls);
        foreach (var control in controls)
            control.interactable = _canChange;
        _reset = parts.Button(OptionsParts.Slot(row, ButtonWidth), "Reset", () => Apply(setting.Reset));

        var notes = new List<string>();
        if (setting.Description.Length > 0)
            notes.Add(setting.Description);
        notes.Add($"Default: {setting.DefaultLabel}" + (_canChange || setting.Tags.IsReadOnly ? "" : " - title screen only"));
        parts.Text(column, string.Join("\n", notes), NoteSize, OptionsParts.MutedColor);
        _problem = parts.Text(column, "", NoteSize, OptionsParts.ProblemColor);
        _problem.gameObject.SetActive(false);
        Refresh();
    }

    /// <summary>True if the row takes a shortcut rather than a single key.</summary>
    public bool TakesShortcut => _setting.Kind == SettingKind.Shortcut;

    /// <summary>Shows the setting's value.</summary>
    public void Refresh()
    {
        _refresh();
        _reset.interactable = _canChange && !_setting.IsDefault;
    }

    /// <summary>Sets the key taken, or with null shows the one it has again.</summary>
    public void Captured(string? key)
    {
        if (key != null)
            Apply(() => _setting.Set(key));
        else
            Refresh();
    }

    private void Apply(Func<string?> change)
    {
        var problem = change();
        _problem.text = problem ?? "";
        _problem.gameObject.SetActive(problem != null);
        _changed();
    }

    // Builds the widget into the slot and returns what shows the value in it.
    private Action Widget(RectTransform slot, List<Selectable> controls)
    {
        switch (_setting.Kind)
        {
            case SettingKind.Toggle:
                var check = _parts.Check(slot, _setting.IsOn, on => Apply(() => _setting.SetOn(on)));
                controls.Add(check);
                return () => check.SetIsOnWithoutNotify(_setting.IsOn);
            case SettingKind.Choice:
                var dropdown = _parts.Dropdown(slot, _setting.ChoiceLabels, _setting.Choice, index => Apply(() => _setting.SetChoice(index)));
                controls.Add(dropdown);
                return () =>
                {
                    dropdown.SetValueWithoutNotify(_setting.Choice);
                    dropdown.RefreshShownValue();
                };
            case SettingKind.Slider:
                return Slider(slot, _setting.Range!, controls);
            case SettingKind.Key:
            case SettingKind.Shortcut:
                return Key(slot, controls);
            default:
                var field = Field(slot);
                controls.Add(field);
                return () => Show(field);
        }
    }

    // The slider shows its number as it moves and sets it unless the pointer still holds it; its field takes an exact one.
    private Action Slider(RectTransform slot, SettingRange range, List<Selectable> controls)
    {
        var slider = _parts.Slider(slot, NumberWidth + 10f);
        slider.minValue = (float)range.Min;
        slider.maxValue = (float)range.Max;
        slider.wholeNumbers = range.Whole;
        var field = Field(Right(slot, NumberWidth));
        var moves = slider.gameObject.AddComponent<SliderMoves>();
        moves.Moved = () => Apply(() => _setting.Set(range.Snap(slider.value)));
        slider.onValueChanged.AddListener(value =>
        {
            field.SetTextWithoutNotify(range.Snap(value));
            moves.Mark();
        });
        controls.Add(slider);
        controls.Add(field);
        return () =>
        {
            slider.SetValueWithoutNotify((float)_setting.Number);
            Show(field);
        };
    }

    private Action Key(RectTransform slot, List<Selectable> controls)
    {
        Button key = null!;
        key = _parts.Button(Left(slot, 40f), "", () =>
        {
            key.GetComponentInChildren<TMP_Text>(true).text = CapturePrompt;
            _capture(this);
        });
        controls.Add(key);
        controls.Add(_parts.Button(Right(slot, 30f), "X", () => Apply(() => _setting.Set(KeyCapture.None))));
        return () => key.GetComponentInChildren<TMP_Text>(true).text = _setting.Text.Length > 0 ? _setting.Text : KeyCapture.None;
    }

    private TMP_InputField Field(RectTransform slot) =>
        _parts.Field(slot, _setting.Text, "", text =>
        {
            if (text != _setting.Text)
                Apply(() => _setting.Set(text));
        });

    private void Show(TMP_InputField field)
    {
        if (!field.isFocused)
            field.SetTextWithoutNotify(_setting.Text);
    }

    private static RectTransform Right(RectTransform slot, float width)
    {
        var part = OptionsParts.Slot(slot, 0f);
        part.anchorMin = new Vector2(1f, 0f);
        part.offsetMin = new Vector2(-width, 0f);
        return part;
    }

    private static RectTransform Left(RectTransform slot, float room)
    {
        var part = OptionsParts.Slot(slot, 0f);
        part.offsetMax = new Vector2(-room, 0f);
        return part;
    }

    /// <summary>Reports a slider's moves, by keys or a gamepad as well, at the end of their frame or once the pointer lets go.</summary>
    private sealed class SliderMoves : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private bool _held;
        private bool _due;

        public Action Moved { get; set; } = null!;

        public void Mark() => _due = true;

        public void OnPointerDown(PointerEventData eventData) => _held = true;

        public void OnPointerUp(PointerEventData eventData) => _held = false;

        private void LateUpdate()
        {
            if (!_due || _held)
                return;
            _due = false;
            Moved();
        }
    }
}
