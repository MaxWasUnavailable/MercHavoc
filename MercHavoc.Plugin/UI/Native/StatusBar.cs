using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The outfit's status bar in the main game menu's header, right of the tab toggles where the game's resource
///     counters were: the outfit, the date, the funds, the next upkeep and the next job when it comes first
///     (<see cref="OutfitStatus" />), each a value over a caption in the game's font, behind a thin rule, the value and
///     caption coloured by their <see cref="StatusTone" />. Installed with the menu tabs, it follows the outfit a few
///     times a second and the toggles' extent every frame. When the fields don't fit, the next job and then the outfit's
///     name shrink with an ellipsis, then drop out; a shrinking field shows its full value and caption in a hover card.
/// </summary>
[Feature(MenuTabs.FeatureName)]
internal sealed class StatusBar : MonoBehaviour
{
    private const float ValueSize = 20f;
    private const float CaptionSize = 15f;
    private const float FieldSpacing = 16f;
    private const float RuleWidth = 2f;
    private const float RuleGap = 8f;
    private const float ToggleGap = 16f;
    private const float ShrunkWidth = 72f;
    private const float LineOverhang = 8f;
    private const float RefreshSeconds = 0.25f;
    private const float HoverWidth = 460f;
    private static readonly Color RuleColor = new(0.7f, 0.7f, 0.7f, 0.45f);

    private static StatusBar? _shown;
    private static string _status = "not installed";

    private readonly Vector3[] _corners = new Vector3[4];
    private RectTransform _rect = null!;
    private Field _outfit = null!;
    private Field _date = null!;
    private Field _funds = null!;
    private Field _upkeep = null!;
    private Field _job = null!;
    private List<RectTransform> _toggles = [];
    private Color _textColor;
    private float _fittedWidth = -1f;
    private float _nextRefresh;
    private string _describe = "";

    private IEnumerable<Field> Fields => [_outfit, _date, _funds, _upkeep, _job];

    internal static void Initialize()
    {
        DebugState.Register("status-bar", () => _shown != null ? _shown._describe : _status);
        if (!Features.IsEnabled(typeof(StatusBar)))
        {
            _status = "disabled";
            return;
        }

        MenuTabs.Installed += Install;
    }

    private static void Install()
    {
        _status = "failed";
        var row = MenuTabs.ToggleRow;
        if (row == null)
            throw new InvalidOperationException("The menu tabs have no toggle row.");
        var rect = (RectTransform)new GameObject("MercHavoc.StatusBar", typeof(RectTransform)).transform;
        try
        {
            rect.SetParent(row, false);
            var bar = rect.gameObject.AddComponent<StatusBar>();
            bar.Build(rect);
            bar.Refresh();
            _shown = bar;
            _status = "shown";
        }
        catch
        {
            Object.Destroy(rect.gameObject);
            throw;
        }
    }

    private void Build(RectTransform rect)
    {
        _rect = rect;
        _toggles = MenuTabs.ToggleRects.ToList();
        // The toggle row lays out its toggles; the bar places itself beside them.
        NativeWidgets.Layout(rect).ignoreLayout = true;
        rect.anchorMin = rect.anchorMax = ((RectTransform)rect.parent).pivot;
        rect.pivot = Vector2.zero;
        var group = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.spacing = FieldSpacing;
        group.childAlignment = TextAnchor.MiddleRight;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = false;
        group.childForceExpandHeight = true;

        _outfit = new Field(rect, "Outfit", true);
        _date = new Field(rect, "Date", false);
        _funds = new Field(rect, "Funds", false);
        _upkeep = new Field(rect, "Upkeep", false);
        _job = new Field(rect, "Job", true);
        _textColor = _outfit.Value.color;
    }

    private void OnDestroy()
    {
        if (_shown == this)
        {
            _shown = null;
            _status = "not installed";
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= _nextRefresh)
            Refresh();
    }

    private void LateUpdate() => Place();

    private void Refresh()
    {
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        if (ActiveOutfit.Company is not { } company)
            return;

        var status = OutfitStatus.Of(company, EconomyRates.Upkeep);
        _outfit.Show(new StatusField(ActiveOutfit.Name ?? "", "Outfit"), this);
        _date.Show(status.Date, this);
        _funds.Show(status.Funds, this);
        _upkeep.Show(status.Upkeep, this);
        _job.Show(status.NextJob, this);
        _describe = "shown: " + string.Join(" | ", Fields.Where(f => f.Shown).Select(f => f.Describe()));
        Fit();
    }

    // Spans the toggle row's height at the toggles' extent, from beside the last toggle to the row's padding on the
    // right; lays out and fits the fields again when its size changes. The row's layout group ignores the bar, and a
    // layout group under another one isn't marked dirty by its own resizing, so the bar marks its layout itself.
    private void Place()
    {
        var row = (RectTransform)_rect.parent;
        var rowGroup = row.GetComponent<HorizontalOrVerticalLayoutGroup>();
        var right = row.rect.xMax - (rowGroup == null ? 0 : rowGroup.padding.left);
        float left = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        foreach (var toggle in _toggles)
        {
            if (!toggle.gameObject.activeInHierarchy)
                continue;
            toggle.GetWorldCorners(_corners);
            var min = row.InverseTransformPoint(_corners[0]);
            var max = row.InverseTransformPoint(_corners[2]);
            left = Mathf.Max(left, max.x + ToggleGap);
            bottom = Mathf.Min(bottom, min.y);
            top = Mathf.Max(top, max.y);
        }

        if (left == float.MinValue)
            return;
        _rect.anchoredPosition = new Vector2(left, bottom);
        var size = new Vector2(Mathf.Max(0f, right - left), top - bottom);
        if (_rect.sizeDelta == size)
            return;
        _rect.sizeDelta = size;
        LayoutRebuilder.MarkLayoutForRebuild(_rect);
        if (!Mathf.Approximately(size.x, _fittedWidth))
            Fit();
    }

    // Shows every field with a value, less the job and then the outfit's name while the fields don't fit even shrunk.
    private void Fit()
    {
        _fittedWidth = _rect.sizeDelta.x;
        Field[] optional = [_job, _outfit];
        var dropped = 0;
        while (dropped < optional.Length && MinWidth(optional.Take(dropped).ToList()) > _fittedWidth)
            dropped++;
        for (var i = 0; i < optional.Length; i++)
            optional[i].Fits = i >= dropped;
    }

    private float MinWidth(IReadOnlyCollection<Field> dropped)
    {
        var shown = Fields.Where(f => f.HasValue && !dropped.Contains(f)).ToList();
        return shown.Sum(f => f.MinWidth) + FieldSpacing * Mathf.Max(0, shown.Count - 1);
    }

    private Color ColorOf(StatusTone tone, bool caption) => HubRows.ToneColor(tone) ?? (caption ? NativeWidgets.MutedColor : _textColor);

    // A rule and a column of a value over a caption; a shrinking field gives way to the others down to a few letters.
    private sealed class Field
    {
        private readonly GameObject _root;
        private readonly LayoutElement _layout;
        private readonly TMP_Text _caption;
        private readonly bool _shrinks;
        private StatusField? _field;
        private bool _fits = true;

        public Field(Transform parent, string name, bool shrinks)
        {
            _shrinks = shrinks;
            var row = NativeWidgets.Row(parent, RuleGap, false);
            row.name = $"MercHavoc.Status {name}";
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
            _root = row.gameObject;
            _layout = NativeWidgets.Layout(row);
            _layout.flexibleWidth = 0f;

            var rule = new GameObject("MercHavoc.Rule", typeof(RectTransform)).AddComponent<Image>();
            rule.transform.SetParent(row, false);
            rule.color = RuleColor;
            rule.raycastTarget = false;
            NativeWidgets.Layout(rule).minWidth = NativeWidgets.Layout(rule).preferredWidth = RuleWidth;

            var column = NativeWidgets.Column(row, 0f);
            var columnGroup = column.GetComponent<VerticalLayoutGroup>();
            columnGroup.childAlignment = TextAnchor.MiddleLeft;
            Value = Line(column, ValueSize);
            _caption = Line(column, CaptionSize);
            if (shrinks)
                HoverCard.Attach(_root, name, ShowFull, HoverWidth, HoverSide.Below);
        }

        public TMP_Text Value { get; }

        public bool HasValue => _field != null;

        public bool Shown => HasValue && _fits;

        public bool Fits
        {
            set
            {
                _fits = value || !_shrinks;
                _root.SetActive(Shown);
            }
        }

        public float MinWidth => _layout.minWidth;

        public void Show(StatusField? field, StatusBar bar)
        {
            _field = field;
            _root.SetActive(Shown);
            if (field == null)
                return;

            Value.text = field.Value;
            Value.color = bar.ColorOf(field.ValueTone, false);
            _caption.text = field.Caption;
            _caption.color = bar.ColorOf(field.CaptionTone, true);
            var width = Mathf.Ceil(Mathf.Max(Value.GetPreferredValues(field.Value).x, _caption.GetPreferredValues(field.Caption).x));
            _layout.preferredWidth = width + RuleWidth + RuleGap;
            _layout.minWidth = _shrinks ? Mathf.Min(width, ShrunkWidth) + RuleWidth + RuleGap : _layout.preferredWidth;
        }

        private void ShowFull(Transform card)
        {
            if (_field == null)
                return;
            NativeWidgets.Label(card, _field.Value);
            NativeWidgets.Label(card, _field.Caption, NativeWidgets.MutedColor);
        }

        public string Describe() => $"{_field!.Value} [{_field.ValueTone}] / {_field.Caption} [{_field.CaptionTone}]";

        private static TMP_Text Line(Transform parent, float size)
        {
            var text = NativeWidgets.Label(parent, "");
            text.fontSize = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            // The two lines share the toggles' height, less than two of the font's line heights; an ellipsised line that
            // overflows its rect vertically isn't drawn, so the text may extend past it.
            text.margin = new Vector4(0f, -LineOverhang, 0f, -LineOverhang);
            return text;
        }
    }
}
