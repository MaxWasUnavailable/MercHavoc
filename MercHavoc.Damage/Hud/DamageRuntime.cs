using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Damage.Pictures;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     The plugin's runtime object, independent of the plugin component: draws the player's sections in the HUD corner
///     unless another plugin shows them (<see cref="SectionHud" />) and the section mask panel (closed on every scene
///     change), keeps the HUD weapon rows of the player's destroyed sections marked, and runs the plugin's coroutines.
/// </summary>
internal sealed class DamageRuntime : MonoBehaviour
{
    private const float RowCheckInterval = 0.5f;

    private float _nextRowCheck;
    private GuiGuard _paperDoll = null!;

    /// <summary>The runtime object, once created.</summary>
    public static DamageRuntime Instance { get; private set; } = null!;

    internal static void Create()
    {
        var host = new GameObject("MercHavoc.Damage") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        Instance = host.AddComponent<DamageRuntime>();
        Instance._paperDoll = new GuiGuard(SectionDamage.Logger, "the section picture", DrawPaperDoll);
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
        _paperDoll.Run();
        MaskOverlay.Draw();
    }

    private static void DrawPaperDoll()
    {
        if (SectionHud.Shown && !SectionHud.HostedWhile() && SectionDamage.Player is { } player && player.Pooled != null)
            PaperDoll.Draw(player);
    }
}
