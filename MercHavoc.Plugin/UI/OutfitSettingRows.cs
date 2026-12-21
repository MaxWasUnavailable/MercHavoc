using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Outfits;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     An outfit's settings as rows of the options panel's parts, in the catalog's order: each setting's name and its
///     control (a slider with its value for a number, a check box for a toggle, a dropdown for a choice), and below them its
///     default while it has another value. A change is set through the catalog (<see cref="SettingCatalog.Set" />) and
///     reported through <c>changed</c>; a number is set once its slider is let go.
/// </summary>
internal sealed class OutfitSettingRows
{
    private const float WidgetWidth = 420f;
    private const float ValueWidth = 120f;
    private const float NoteSize = 15f;

    private readonly SettingCatalog _catalog;
    private readonly OutfitSettings _settings;
    private readonly Action _changed;
    private readonly List<Action> _refreshes = [];

    public OutfitSettingRows(OptionsParts parts, Transform parent, SettingCatalog catalog, OutfitSettings settings, Action changed)
    {
        _catalog = catalog;
        _settings = settings;
        _changed = changed;
        foreach (var setting in catalog.Definitions)
            _refreshes.Add(Row(parts, parent, setting));
        Refresh();
    }

    /// <summary>True while every setting is at its default.</summary>
    public bool AtDefaults => _catalog.Definitions.All(setting => Value(setting) == setting.Default);

    /// <summary>Sets every setting to its default.</summary>
    public void Reset()
    {
        foreach (var setting in _catalog.Definitions)
            _catalog.Set(_settings, setting.Id, setting.Default);
        Refresh();
        _changed();
    }

    /// <summary>Shows the settings' values.</summary>
    public void Refresh()
    {
        foreach (var refresh in _refreshes)
            refresh();
    }

    private string Value(SettingDefinition setting) => _settings.Text(setting.Id)!;

    // Builds a setting's row and returns what shows its value in it.
    private Action Row(OptionsParts parts, Transform parent, SettingDefinition setting)
    {
        var column = OptionsParts.Column(parent, 2f);
        var row = OptionsParts.Row(column, 12f);
        OptionsParts.Widen(parts.Text(row, setting.Label));
        var show = Widget(parts, OptionsParts.Slot(row, WidgetWidth), setting);
        var note = parts.Text(column, $"Default: {setting.Describe(setting.Default)}", NoteSize, OptionsParts.MutedColor);
        return () =>
        {
            show();
            note.gameObject.SetActive(Value(setting) != setting.Default);
        };
    }

    private Action Widget(OptionsParts parts, RectTransform slot, SettingDefinition setting)
    {
        switch (setting.Kind)
        {
            case SettingKind.Toggle:
                var check = parts.Check(slot, IsOn(setting), on => Set(setting, on ? "on" : "off"));
                return () => check.SetIsOnWithoutNotify(IsOn(setting));
            case SettingKind.Choice:
                var labels = setting.Choices.Select(choice => choice.Label).ToList();
                var dropdown = parts.Dropdown(slot, labels, Choice(setting), index => Set(setting, setting.Choices[index].Id));
                return () =>
                {
                    dropdown.SetValueWithoutNotify(Choice(setting));
                    dropdown.RefreshShownValue();
                };
            default:
                var steps = (int)Math.Round((setting.Max - setting.Min) / setting.Step);
                var slider = parts.NumberSlider(slot, ValueWidth, steps, StepOf(setting), step => setting.Describe(NumberAt(setting, step)),
                    step => Set(setting, NumberAt(setting, step)));
                return () => slider.Step = StepOf(setting);
        }
    }

    private void Set(SettingDefinition setting, string value)
    {
        _catalog.Set(_settings, setting.Id, value);
        Refresh();
        _changed();
    }

    private bool IsOn(SettingDefinition setting) => _settings.IsOn(setting.Id);

    private int Choice(SettingDefinition setting) => Math.Max(0, setting.Choices.ToList().FindIndex(choice => choice.Id == _settings.Choice(setting.Id)));

    private int StepOf(SettingDefinition setting) => (int)Math.Round((_settings.Number(setting.Id) - setting.Min) / setting.Step);

    private static string NumberAt(SettingDefinition setting, int step) => SettingDefinition.Format(setting.Min + step * setting.Step);
}
