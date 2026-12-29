using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The squad's section at the foot of the tac map's legend (<see cref="TacMapSquadSection" />), in the look of the game's
///     sections: a row per squadmate with its name and its order, or that it was destroyed. Pressing a row addresses orders to
///     that squadmate alone, pressing it again to all, as on the squad strip.
/// </summary>
internal sealed class MapLegend
{
    private const float Edge = 2f;
    private const float Dot = 5f;
    private const float Indent = 32f;
    private const float DotIndent = 20f;
    private const float AccentWidth = 3f;
    private const float AccentIndent = 6f;

    private static readonly Color Ground = new(0.01f, 0.01f, 0.01f, 1f);
    private static readonly Color HeaderGround = new(0.16f, 0.16f, 0.16f, 1f);
    private static readonly Color Hover = new(1f, 1f, 1f, 0.14f);

    private readonly Dictionary<int, (string Name, string Shown)> _names = new();

    /// <summary>
    ///     Draws the section in <paramref name="legend" /> and takes presses on its rows while <paramref name="pressable" />; call for
    ///     every event of <c>OnGUI</c>.
    /// </summary>
    public void Draw(MenuStyle style, ScreenBox legend, bool pressable)
    {
        var squad = SquadDeployment.Deployed.ToList();
        if (squad.Count == 0)
            return;
        var section = TacMapSquadSection.Of(legend, squad.Count);
        var addressed = SquadOrders.Addressed;
        var repaint = Event.current.type == EventType.Repaint;
        if (repaint)
            DrawGround(style, section);

        for (var i = 0; i < squad.Count; i++)
        {
            var (unitId, ally) = squad[i];
            var row = ToRect(section.Rows[i]);
            var name = Name(style, unitId, row.width - Indent - Edge);
            if (repaint)
                DrawRow(style, row, name, ally, addressed.UnitId == unitId);
            GUI.enabled = pressable && !ally.IsDestroyed;
            if (MenuButton.Draw(row, name))
                SquadOrders.Address(addressed.UnitId == unitId ? Addressee.All : Addressee.Squadmate(unitId));
            GUI.enabled = true;
        }
    }

    private static void DrawGround(MenuStyle style, TacMapSquadSection section)
    {
        var (box, header) = (ToRect(section.Box), ToRect(section.Header));
        HudPaint.Fill(box, Ground);
        HudPaint.Fill(header, HeaderGround);
        HudPaint.Fill(new Rect(header.x, header.y, header.width, Edge), Color.white);
        HudPaint.Fill(new Rect(header.x, header.yMax - Edge, header.width, Edge), Color.white);
        HudPaint.Frame(box, Color.white, Edge);
        HudPaint.Label(header, "Squad", style.HudTitle, Color.white);
    }

    private static void DrawRow(MenuStyle style, Rect row, string name, AiVehicle ally, bool addressed)
    {
        const float line = (float)TacMapSquadSection.LineHeight;
        if (!ally.IsDestroyed && row.Contains(Event.current.mousePosition))
            HudPaint.Fill(row, Hover);
        if (addressed)
            HudPaint.Fill(new Rect(row.x + AccentIndent, row.y, AccentWidth, row.height), MenuStyle.AccentColor);
        using (var shapes = HudShapes.Begin())
            shapes.Disc(new Vector2(row.x + DotIndent, row.y + line / 2), Dot, ally.IsDestroyed ? MenuStyle.DisabledColor : Color.white);
        HudPaint.Label(new Rect(row.x + Indent, row.y, row.width - Indent, line), name, style.HudText,
            ally.IsDestroyed ? MenuStyle.MutedColor : addressed ? MenuStyle.AccentColor : Color.white);
        HudPaint.Label(new Rect(row.x + Indent, row.y + line, row.width - Indent, line),
            ally.IsDestroyed ? "Destroyed" : OrderReadout.Name(OrderTerms.Of(ally.Given.Kind)), style.HudText, ally.IsDestroyed ? MenuStyle.ErrorColor : MenuStyle.MutedColor);
    }

    // The unit's name in the room for it, fitted once per name.
    private string Name(MenuStyle style, int unitId, float room)
    {
        var unit = ActiveOutfit.Company?.Units.FirstOrDefault(u => u.Id == unitId);
        var name = unit?.ToString() ?? $"#{unitId}";
        if (!_names.TryGetValue(unitId, out var fitted) || fitted.Name != name)
            _names[unitId] = fitted = (name, SquadPanel.ShownName(unit, name, text => style.HudText.CalcSize(new GUIContent(text)).x <= room));
        return fitted.Shown;
    }

    private static Rect ToRect(ScreenBox box) => new((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height);
}
