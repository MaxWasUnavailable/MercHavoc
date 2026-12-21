using System;
using TMPro;
using UnityEngine.UI;

namespace MercHavoc.Common.Gui;

/// <summary>A slider over whole steps with its value worded at its right (<see cref="OptionsParts.NumberSlider" />).</summary>
public sealed class NumberSlider
{
    private readonly TMP_Text _value;
    private readonly Func<int, string> _show;

    internal NumberSlider(Slider slider, TMP_Text value, Func<int, string> show)
    {
        Slider = slider;
        _value = value;
        _show = show;
    }

    /// <summary>The slider.</summary>
    public Slider Slider { get; }

    /// <summary>The step the slider is at; setting it moves the slider and its value without reporting a move.</summary>
    public int Step
    {
        get => (int)Slider.value;
        set
        {
            Slider.SetValueWithoutNotify(value);
            _value.text = _show(value);
        }
    }

    internal void Show(int step) => _value.text = _show(step);
}
