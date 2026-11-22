using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.UnitBay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle builder's Confirm button, a copy of its Close button above it: enabled while the active unit has a
///     pending refit, it shows the refit dialogue (<see cref="RefitScreen" />) over the builder.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel._closeButtons))]
internal sealed class BuilderConfirm : MonoBehaviour
{
    /// <summary>The button's label.</summary>
    public const string Label = "Confirm";

    private const string ObjectName = "MercHavoc.ConfirmRefit";
    private const float Gap = 12f;
    private const float CheckInterval = 0.2f;

    private Button _button = null!;
    private float _nextCheck;

    /// <summary>
    ///     Adds the button beside each Close button of <paramref name="panel" /> (its layouts each have one), unless it is
    ///     there already.
    /// </summary>
    public static void Ensure(VehicleBuilderPanel panel, ILogger logger)
    {
        if (!RefitScreen.IsAvailable)
            return;
        try
        {
            var added = 0;
            foreach (var close in panel._closeButtons ?? [])
            {
                if (close == null || close.transform.parent.Find(ObjectName) != null)
                    continue;

                var copy = NativeClone.Instantiate(close.gameObject, close.transform.parent, ObjectName);
                Place((RectTransform)copy.transform, (RectTransform)close.transform);
                foreach (var text in copy.GetComponentsInChildren<TMP_Text>(true))
                    text.text = Label;
                var confirm = copy.AddComponent<BuilderConfirm>();
                confirm._button = copy.GetComponent<Button>();
                confirm._button.onClick.AddListener(() => BuilderPanel.AskRefit(false));
                added++;
            }

            if (added == 0 && panel.GetComponentInChildren<BuilderConfirm>(true) == null)
                logger.Warn("The vehicle builder has no Close button; it gets no Confirm button");
        }
        catch (Exception e)
        {
            logger.Error("Could not add the Confirm button to the vehicle builder", e);
        }
    }

    // Before the Close button in its layout group, else its width and a gap to its left.
    private static void Place(RectTransform copy, RectTransform close)
    {
        if (close.parent.GetComponent<HorizontalOrVerticalLayoutGroup>() != null)
        {
            copy.SetSiblingIndex(close.GetSiblingIndex());
            return;
        }

        copy.anchorMin = close.anchorMin;
        copy.anchorMax = close.anchorMax;
        copy.pivot = close.pivot;
        copy.sizeDelta = close.sizeDelta;
        copy.anchoredPosition = close.anchoredPosition - new Vector2(close.rect.width + Gap, 0f);
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextCheck)
            return;
        _nextCheck = Time.unscaledTime + CheckInterval;
        _button.interactable = ActiveOutfit.Company != null && RefitScreen.Current == null && UnitBay.PendingPlan() is { IsEmpty: false };
    }
}
