using Combat;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using UnityEngine;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The top-up rate of an autoloader with one of its own (<see cref="WeaponAutoloader.Rate" />), as a component of its
///     template (<see cref="WeaponTemplates" />) and so of every weapon spawned from it. The game tops a recharging weapon up
///     at its reload rate; a weapon with a feed tops up at the feed's rate instead, scaled as its spawned reload time is
///     (<see cref="WeaponAutoloader.TopUpTime" />), and fired dry still reloads in its reload time.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._maxAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._reloadTime))]
internal sealed class AutoloaderFeed : MonoBehaviour
{
    /// <summary>The self-check feature of autoloaders with a rate of their own.</summary>
    public const string FeatureName = "Autoloader rates";

    // Unity copies serialized fields of simple types to the weapons spawned from the template.
    [SerializeField]
    private float _rate;

    [SerializeField]
    private float _templateReloadTime;

    /// <summary>Gives the weapon of <paramref name="template" />, its effects applied, a feed of <paramref name="rate" /> rounds a second.</summary>
    public static void Add(GameObject template, double rate)
    {
        var feed = template.AddComponent<AutoloaderFeed>();
        feed._rate = (float)rate;
        feed._templateReloadTime = template.GetComponent<PlayerWeaponHandler>()._reloadTime;
    }

    /// <summary>The reload time that spaces the rounds of <paramref name="weapon" />'s top-up at the feed's rate.</summary>
    public float TopUpTime(PlayerWeaponHandler weapon) =>
        (float)WeaponAutoloader.TopUpTime(weapon._maxAmmo, _rate, weapon._reloadTime, _templateReloadTime);
}
