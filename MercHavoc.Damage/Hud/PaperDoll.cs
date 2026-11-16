using MercHavoc.Common.Gui;
using UnityEngine;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     The player's vehicle in the bottom-left corner of the mission HUD, without a panel: its live chassis picture
///     (<see cref="SectionHud.DrawPicture" />) with the readout of the hull's and each section's condition beside it.
/// </summary>
internal static class PaperDoll
{
    private const float Margin = 16, Picture = 112, Gap = 12, LineHeight = 22, ReadoutWidth = 220;

    private static GUIStyle? _label;
    private static GUIStyle? _right;

    public static void Draw(SectionedVehicle vehicle)
    {
        if (Event.current.type != EventType.Repaint)
            return;

        // On a 1080-pixel reference screen; the caller restores the matrix (see DamageRuntime).
        var scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        var readout = SectionHud.Readout(vehicle);
        var height = Mathf.Max(Picture, readout.Count * LineHeight);
        var top = 1080f - Margin - height;
        SectionHud.DrawPicture(new Rect(Margin, top + (height - Picture) / 2, Picture, Picture), vehicle, true);

        var label = _label ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false };
        var x = Margin + Picture + Gap;
        var y = top + (height - readout.Count * LineHeight) / 2;
        foreach (var line in readout)
        {
            HudPaint.Text(new Rect(x, y, ReadoutWidth, LineHeight), line.Label, label, Color.white);
            HudPaint.Text(new Rect(x, y, ReadoutWidth, LineHeight), line.Value, Right(label), SectionHud.ColorOf(line.Shade));
            y += LineHeight;
        }
    }

    private static GUIStyle Right(GUIStyle label) => _right ??= new GUIStyle(label) { alignment = TextAnchor.UpperRight };
}
