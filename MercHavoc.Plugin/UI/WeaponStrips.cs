using System.Collections.Generic;
using System.Linq;
using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Items;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The strips of the player's weapons that jam or overheat (<see cref="FaultyWeapon" />) in the mission HUD: each thin,
///     along the ammo bar of its weapon's row (<see cref="HudWeaponGroupRowHandler" />). The HUD may rebuild its rows, so
///     they are looked up time and again while a weapon has no strip.
/// </summary>
[RequiresMember(typeof(HudWeaponGroupRowHandler), nameof(HudWeaponGroupRowHandler._weaponId))]
[RequiresMember(typeof(HudWeaponGroupRowHandler), nameof(HudWeaponGroupRowHandler._ammoSlider))]
internal sealed class WeaponStrips : MonoBehaviour
{
    private const float CheckInterval = 0.5f;

    private readonly List<WeaponStrip> _strips = [];
    private float _nextCheck;

    internal static void Initialize(ILogger logger)
    {
        if (!Features.IsEnabled(typeof(WeaponStrips)))
        {
            logger.Warn("The HUD shows no weapon jams and heat: the game lacks members it needs");
            return;
        }

        var host = new GameObject("MercHavoc.WeaponStrips") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<WeaponStrips>();
    }

    private void Update()
    {
        if (!ContractRun.Playing || Time.unscaledTime < _nextCheck)
            return;
        _nextCheck = Time.unscaledTime + CheckInterval;

        var player = PlayerUnit.Handler();
        if (player == null)
            return;
        var weapons = player.GetComponentsInChildren<FaultyWeapon>().ToDictionary(weapon => weapon.Weapon.WeaponId);
        _strips.RemoveAll(strip => strip == null);
        if (weapons.Values.Any(weapon => _strips.All(strip => strip.Weapon != weapon)))
            AddMissing(weapons);
    }

    private void AddMissing(IReadOnlyDictionary<int, FaultyWeapon> weapons)
    {
        foreach (var row in FindObjectsByType<HudWeaponGroupRowHandler>(FindObjectsSortMode.None))
            if (weapons.TryGetValue(row._weaponId, out var weapon) && row._ammoSlider != null && row.GetComponentInChildren<WeaponStrip>(true) == null)
                _strips.Add(WeaponStrip.Add((RectTransform)row._ammoSlider.transform, weapon));
    }
}

/// <summary>
///     One weapon's strip: filled by its heat, and red while it is locked, when it empties as a jam clears or the weapon
///     cools. Empty, or with its weapon destroyed, it doesn't show.
/// </summary>
internal sealed class WeaponStrip : MonoBehaviour
{
    private const float Height = 4f;

    private static readonly Color Back = new(0f, 0f, 0f, 0.6f);
    private static readonly Color Heat = new(0.96f, 0.64f, 0.13f);
    private static readonly Color Locked = new(0.9f, 0.15f, 0.1f);

    private FaultyWeapon _weapon = null!;
    private Image _back = null!;
    private Image _fill = null!;

    /// <summary>The weapon it shows.</summary>
    public FaultyWeapon Weapon => _weapon;

    /// <summary>Adds the strip of <paramref name="weapon" /> along the bottom of <paramref name="bar" />.</summary>
    public static WeaponStrip Add(RectTransform bar, FaultyWeapon weapon)
    {
        var back = NewImage(bar, "MercHavoc.WeaponStrip");
        back.color = Back;
        back.rectTransform.anchorMax = new Vector2(1f, 0f);
        back.rectTransform.pivot = new Vector2(0.5f, 0f);
        back.rectTransform.sizeDelta = new Vector2(0f, Height);

        var strip = back.gameObject.AddComponent<WeaponStrip>();
        strip._weapon = weapon;
        strip._back = back;
        strip._fill = NewImage(back.rectTransform, "Fill");
        strip.Show();
        return strip;
    }

    private void Update()
    {
        if (_weapon == null)
            Destroy(gameObject);
        else
            Show();
    }

    private void Show()
    {
        var shown = _weapon.isActiveAndEnabled ? (float)_weapon.Lockout.Shown : 0f;
        _back.enabled = _fill.enabled = shown > 0f;
        _fill.rectTransform.anchorMax = new Vector2(shown, 1f);
        _fill.color = _weapon.Lockout.IsLocked ? Locked : Heat;
    }

    // An image stretched over its parent.
    private static Image NewImage(Transform parent, string name)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return image;
    }
}
