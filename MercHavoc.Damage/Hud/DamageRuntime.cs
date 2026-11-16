using System.Linq;
using MercHavoc.Damage.Pictures;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     The plugin's runtime object, independent of the plugin component: draws the paper doll and the section mask panel
///     (closed on every scene change), keeps the HUD weapon rows of the player's destroyed sections marked, and runs the
///     plugin's coroutines.
/// </summary>
internal sealed class DamageRuntime : MonoBehaviour
{
    private const float RowCheckInterval = 0.5f;

    private bool _paperDoll;
    private float _nextRowCheck;

    /// <summary>The runtime object, once created.</summary>
    public static DamageRuntime Instance { get; private set; } = null!;

    internal static void Create(bool paperDoll)
    {
        var host = new GameObject("MercHavoc.Damage") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        Instance = host.AddComponent<DamageRuntime>();
        Instance._paperDoll = paperDoll;
        SceneManager.activeSceneChanged += (_, _) => MaskOverlay.Shown = null;
    }

    private void Update()
    {
        if (Time.unscaledTime < _nextRowCheck)
            return;
        _nextRowCheck = Time.unscaledTime + RowCheckInterval;

        var player = SectionDamage.Player;
        if (player == null)
            return;
        var mounts = player.Sections.Where(s => s.State.Destroyed).SelectMany(s => s.MountIds).ToList();
        var marked = WeaponRows.MarkDestroyed(mounts);
        if (marked > 0)
            SectionDamage.Logger.Info($"Marked {marked} HUD weapon row(s) of destroyed sections");
    }

    private void OnGUI()
    {
        if (_paperDoll && !SectionDamage.PaperDollHidden && SectionDamage.Player is { } player && player.Pooled != null)
            PaperDoll.Draw(player);
        MaskOverlay.Draw();
    }
}
