using MercHavoc.Core.Bases;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The box of the base's drawing in a column. It takes the height of the <see cref="Canvas" /> it holds, which it
///     centres on whole screen pixels at the largest size that fits its width and what <c>below</c> leaves of the page's
///     height, with a whole number of screen pixels for each of the drawing's, so its lines are all as wide. A change of the
///     screen's resolution lays it out anew.
/// </summary>
internal sealed class BaseDrawingBox : UIBehaviour, ILayoutElement, ILayoutController
{
    private BaseDrawing _drawing = null!;
    private RectTransform _page = null!;
    private Canvas _root = null!;
    private float _below;
    private float _scale;

    /// <summary>The drawing's canvas; what is anchored to a part of it stays there at any size.</summary>
    public RectTransform Picture { get; private set; } = null!;

    public float minWidth => -1f;
    public float preferredWidth => -1f;
    public float flexibleWidth => -1f;
    public float minHeight => preferredHeight;
    public float preferredHeight { get; private set; }
    public float flexibleHeight => -1f;
    public int layoutPriority => 1;

    private RectTransform Rect => (RectTransform)transform;

    /// <summary>Adds a box for <paramref name="drawing" /> to <paramref name="parent" />, on <paramref name="page" />, which needs <paramref name="below" /> units of its height for other things.</summary>
    public static BaseDrawingBox Create(Transform parent, BaseDrawing drawing, RectTransform page, float below)
    {
        var holder = new GameObject("MercHavoc.BaseDrawing", typeof(RectTransform));
        holder.SetActive(false);
        holder.transform.SetParent(parent, false);
        var box = holder.AddComponent<BaseDrawingBox>();
        box._drawing = drawing;
        box._page = page;
        box._below = below;
        box._root = parent.GetComponentInParent<Canvas>().rootCanvas;
        box.Picture = (RectTransform)new GameObject("MercHavoc.Canvas", typeof(RectTransform)).transform;
        box.Picture.SetParent(holder.transform, false);
        box.Picture.anchorMin = box.Picture.anchorMax = box.Picture.pivot = new Vector2(0f, 1f);
        holder.SetActive(true);
        return box;
    }

    public void CalculateLayoutInputHorizontal()
    {
    }

    public void CalculateLayoutInputVertical()
    {
        _scale = _root.scaleFactor;
        var pixel = _drawing.PixelSize(Rect.rect.width, _page.rect.height - _below, _scale) / _scale;
        Picture.sizeDelta = new Vector2(_drawing.Width * pixel, _drawing.Height * pixel);
        preferredHeight = Mathf.Ceil(Picture.sizeDelta.y);
    }

    public void SetLayoutHorizontal()
    {
    }

    public void SetLayoutVertical()
    {
        var root = (RectTransform)_root.transform;
        var rect = Rect.rect;
        var corner = new Vector3(rect.xMin + (rect.width - Picture.sizeDelta.x) / 2f, rect.yMax);
        var onScreen = ((Vector2)root.InverseTransformPoint(transform.TransformPoint(corner)) - root.rect.min) * _scale;
        var whole = new Vector2(Mathf.Round(onScreen.x), Mathf.Round(onScreen.y));
        Picture.anchoredPosition = new Vector2(corner.x - rect.xMin, 0f) + (whole - onScreen) / _scale;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        LayoutRebuilder.MarkLayoutForRebuild(Rect);
    }

    private void Update()
    {
        if (_root.scaleFactor != _scale)
            LayoutRebuilder.MarkLayoutForRebuild(Rect);
    }
}
