using System;
using MercHavoc.Core.Pilots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>
///     The seat beside a unit on the squad selection, in the size of its tile: framed, with the face and the name of the
///     pilot or the base crew, or "You" beside the main unit.
/// </summary>
internal static class SeatCard
{
    private const float FrameWidth = 2f;
    private const float NameHeight = 22f;
    private const float NameSize = 18f;
    private const float SmallestName = 12f;
    private const float YouSize = 22f;
    private const int Inset = 6;
    private const int FaceTop = 3;

    private static readonly Color MutedFrame = new(1f, 1f, 1f, 0.4f);

    /// <summary>Leaves the room round the seat in <paramref name="holder" />, a tile's cell, that a tile leaves round its box.</summary>
    public static void Fit(GridLayoutGroup holder)
    {
        holder.padding = new RectOffset(5, 5, 2, 3);
        holder.cellSize -= new Vector2(holder.padding.horizontal, holder.padding.vertical);
    }

    /// <summary>Adds the seat <paramref name="crew" /> has to <paramref name="holder" />; pressing a pilot's runs <paramref name="onClick" />, the base crew's can't be pressed.</summary>
    public static Button Create(RectTransform holder, FaceBook faces, Crew crew, Action onClick)
    {
        var cell = holder.GetComponent<GridLayoutGroup>().cellSize;
        TMP_Text name = null!;
        var seat = NativeWidgets.BareButton(holder, crew.Name, onClick, (button, text) =>
        {
            name = text;
            var group = button.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(Inset, Inset, FaceTop, 0);
            group.childAlignment = TextAnchor.UpperCenter;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = group.childForceExpandHeight = false;
            ButtonStyle.Card.Apply(button);
            button.interactable = crew.Pilot != null;
        });
        PilotPicture.Create(seat.transform, faces, crew.Pilot?.Profile.Face, new Vector2(cell.x - 2f * Inset, cell.y - FaceTop - NameHeight)).SetAsFirstSibling();
        name.fontSize = NameSize;
        name.color = crew.Pilot == null ? NativeWidgets.MutedColor : Color.white;
        name.alignment = TextAlignmentOptions.Center;
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.overflowMode = TextOverflowModes.Ellipsis;
        name.enableAutoSizing = true;
        name.fontSizeMin = SmallestName;
        name.fontSizeMax = NameSize;
        var room = NativeWidgets.Layout(name);
        room.preferredWidth = cell.x - 2f * Inset;
        room.flexibleHeight = 1f;
        _ = new EdgeFrame(seat.transform, crew.Pilot == null ? MutedFrame : Color.white, FrameWidth);
        return seat;
    }

    /// <summary>Adds the main unit's seat to <paramref name="holder" />.</summary>
    public static void You(RectTransform holder)
    {
        var box = NativeWidgets.Fill(holder, "MercHavoc.Seat", Color.clear);
        var you = NativeWidgets.Label(box, "You", NativeWidgets.MutedColor);
        you.fontSize = YouSize;
        you.alignment = TextAlignmentOptions.Center;
        you.rectTransform.anchorMin = Vector2.zero;
        you.rectTransform.anchorMax = Vector2.one;
        you.rectTransform.offsetMin = you.rectTransform.offsetMax = Vector2.zero;
        _ = new EdgeFrame(box, MutedFrame, FrameWidth);
    }
}
