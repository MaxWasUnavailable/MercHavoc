using System.Collections.Generic;
using MercHavoc.Core.Pilots;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     A pilot's face (<see cref="PilotFace" />) in a box of its own: its lines in white on what is behind it, on the box's
///     lower edge, at the largest size that fits with a whole number of screen pixels for each of the face's, so its lines
///     are all as wide. A change of the screen's resolution sizes it anew.
/// </summary>
internal sealed class PilotPicture : UIBehaviour
{
    // What a size may fall short of a whole pixel by, as the canvas scale is a rounded fraction.
    private const float Tolerance = 0.01f;

    private static readonly Dictionary<(bool BaseCrew, int Number), Texture2D> Textures = new();
    private static FaceBook? _texturesOf;

    private RectTransform _face = null!;
    private Canvas _root = null!;
    private Vector2 _box;
    private float _scale;

    /// <summary>The face's lines, white on nothing.</summary>
    public Texture Lines { get; private set; } = null!;

    /// <summary>
    ///     Adds the face drawn from <paramref name="number" />, or the base crew's for null, to <paramref name="parent" />, in
    ///     a box of <paramref name="size" /> units, its lines in <paramref name="tint" /> rather than white if given.
    /// </summary>
    public static RectTransform Create(Transform parent, FaceBook faces, int? number, Vector2 size, Color? tint = null)
    {
        var box = new GameObject("MercHavoc.PilotPicture", typeof(RectTransform));
        box.transform.SetParent(parent, false);
        var layout = NativeWidgets.Layout(box.transform);
        layout.minWidth = layout.preferredWidth = size.x;
        layout.minHeight = layout.preferredHeight = size.y;

        var image = new GameObject("MercHavoc.Face", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(box.transform, false);
        image.texture = TextureOf(faces, number);
        image.color = tint ?? Color.white;
        image.raycastTarget = false;
        var picture = box.AddComponent<PilotPicture>();
        picture.Lines = image.texture;
        picture._face = image.rectTransform;
        picture._face.anchorMin = picture._face.anchorMax = picture._face.pivot = new Vector2(0.5f, 0f);
        picture._face.anchoredPosition = Vector2.zero;
        picture._root = parent.GetComponentInParent<Canvas>().rootCanvas;
        picture._box = size;
        picture.Fit();
        return (RectTransform)box.transform;
    }

    private void Update()
    {
        if (_root.scaleFactor != _scale)
            Fit();
    }

    private void Fit()
    {
        _scale = _root.scaleFactor;
        var pixels = Mathf.Max(1f, Mathf.Floor(Mathf.Min(_box.x / PilotFace.Width, _box.y / PilotFace.Height) * _scale + Tolerance));
        _face.sizeDelta = new Vector2(PilotFace.Width, PilotFace.Height) * (pixels / _scale);
    }

    // The lit pixels of a face, white on nothing; made once for each number and book.
    private static Texture2D TextureOf(FaceBook faces, int? number)
    {
        if (_texturesOf != faces)
        {
            foreach (var old in Textures.Values)
                Destroy(old);
            Textures.Clear();
            _texturesOf = faces;
        }

        var key = (number == null, number ?? 0);
        if (Textures.TryGetValue(key, out var texture))
            return texture;
        var face = number is { } drawn ? faces.Of(drawn) : faces.BaseCrew;
        var pixels = new Color32[PilotFace.Width * PilotFace.Height];
        for (var y = 0; y < PilotFace.Height; y++)
        for (var x = 0; x < PilotFace.Width; x++)
            pixels[(PilotFace.Height - 1 - y) * PilotFace.Width + x] = new Color32(255, 255, 255, face[x, y] == FacePixel.Lit ? (byte)255 : (byte)0);
        texture = new Texture2D(PilotFace.Width, PilotFace.Height, TextureFormat.RGBA32, false)
        {
            name = $"MercHavoc.Face {number?.ToString() ?? "base crew"}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Textures[key] = texture;
    }
}
