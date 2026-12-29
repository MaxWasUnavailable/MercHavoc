using System;
using System.Collections.Generic;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.AfterAction;

/// <summary>
///     A pilot on the after-action report: framed, with the face (dimmed once killed), the name over what became of them and
///     their skill points, and with one to spend a button per skill that can be raised. <see cref="Show" /> brings the points
///     and the buttons up to date in place; a button that goes leaves its room, so the others stay where they are.
/// </summary>
internal sealed class PilotFateRow
{
    private const float Height = 76f;
    private const float FaceWidth = 64f;
    private const float FaceTop = 5f;
    private const float FrameWidth = 2f;
    private const float Spacing = 14f;
    private const float StatusSize = 18f;
    private const float SmallestStatus = 13f;
    private const float PointsSpacing = 14f;
    private const float ButtonWidth = 116f;
    private const float ButtonHeight = 38f;
    private const float ButtonTextSize = 17f;
    private const float ButtonSpacing = 8f;

    private static readonly Color KilledTint = new(1f, 1f, 1f, 0.4f);

    private readonly Pilot _pilot;
    private readonly TMP_Text _points;
    private readonly List<(PilotSkill Skill, Button Button)> _raises = [];

    /// <summary>Adds the row of <paramref name="pilot" />, who came out of the contract as <paramref name="fate" /> says, to <paramref name="parent" />; a skill's button runs <paramref name="raise" />.</summary>
    public PilotFateRow(Transform parent, FaceBook faces, Pilot pilot, PilotFate fate, Action<PilotSkill> raise)
    {
        _pilot = pilot;
        var killed = fate.Fate == PilotFateKind.Killed;
        var row = NativeWidgets.Row(parent, Spacing, false);
        var group = row.GetComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset((int)Spacing, (int)Spacing, 0, 0);
        group.childAlignment = TextAnchor.MiddleLeft;
        var layout = NativeWidgets.Layout(row);
        layout.minHeight = layout.preferredHeight = Height;

        PilotPicture.Create(row, faces, pilot.Profile.Face, new Vector2(FaceWidth, Height - 2f * FaceTop + FrameWidth), killed ? KilledTint : Color.white);
        var texts = NativeWidgets.Column(row, 0f);
        var width = NativeWidgets.Layout(texts);
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
        PilotCard.Name(texts, pilot.Nickname ?? pilot.Name, PilotRow.NameSize);
        var line = NativeWidgets.Row(texts, PointsSpacing, false);
        var status = MercText.Fate(fate);
        var statusText = PilotCard.Line(line, status.Text, StatusSize, HubRows.ToneColor(status.Tone) ?? Color.white);
        statusText.enableAutoSizing = true;
        statusText.fontSizeMin = SmallestStatus;
        statusText.fontSizeMax = StatusSize;
        _points = PilotCard.Line(line, "", StatusSize, NativeWidgets.SelectedColor);

        if (!killed && pilot.SkillPoints > 0)
            BuildRaises(row, raise);
        _ = new EdgeFrame(row, PilotRow.FrameColor, FrameWidth);
        Show();
    }

    /// <summary>Shows the skill points left and the skills they can raise.</summary>
    public void Show()
    {
        var points = _raises.Count > 0 ? _pilot.SkillPoints : 0;
        _points.gameObject.SetActive(points > 0);
        _points.text = Formats.Count(points, "skill point");
        // They keep their room, so a long name of the unit gives way.
        NativeWidgets.Layout(_points).minWidth = _points.preferredWidth;
        foreach (var (skill, button) in _raises)
        {
            var open = _pilot.Refusal(skill) == ImproveRefusal.None;
            button.gameObject.SetActive(open);
            if (open)
                NativeWidgets.SetLabel(button, $"{skill} {_pilot.Skills[skill] + 1}");
        }
    }

    private void BuildRaises(Transform row, Action<PilotSkill> raise)
    {
        var buttons = NativeWidgets.Row(row, ButtonSpacing, false);
        NativeWidgets.Layout(buttons).flexibleWidth = 0f;
        foreach (var skill in PilotRow.Skills)
        {
            var room = NativeWidgets.Row(buttons, 0f);
            var layout = NativeWidgets.Layout(room);
            layout.minWidth = layout.preferredWidth = ButtonWidth;
            layout.minHeight = layout.preferredHeight = ButtonHeight;
            layout.flexibleWidth = 0f;
            var button = NativeWidgets.Button(room, skill.ToString(), () => raise(skill));
            button.GetComponentInChildren<TMP_Text>(true).fontSize = ButtonTextSize;
            _raises.Add((skill, button));
        }
    }
}
