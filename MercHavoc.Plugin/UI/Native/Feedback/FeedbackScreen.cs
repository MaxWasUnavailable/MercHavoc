using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Feedback;
using MercHavoc.Damage;
using MercHavoc.Plugin.Feedback;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native.Hub;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.Feedback;

/// <summary>
///     The feedback form, a <see cref="ModalScreen" /> over the escape menu: what the feedback is about, the player's text,
///     whether the outfit's data goes with it, and beside them the report (<see cref="FeedbackReport" />) as it is saved to
///     the reports' folder or copied to the clipboard. The outfit is read once, as the form opens. The text stays when the
///     form closes, until it was saved or copied. Escape and Back close the form, back to the menu.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnBackAction))]
internal sealed class FeedbackScreen : ModalScreen
{
    /// <summary>The self-check feature of the feedback form and its button.</summary>
    internal const string FeatureName = "Feedback";

    private const int MaxTextLength = 4000;
    private const int PreviewPartLength = 2500;
    private const float PreviewFontSize = 15f;
    private const float Spacing = 8f;
    private const float PaneSpacing = 24f;
    private const float ActionWidth = 200f;
    private static readonly Vector2 WindowMin = new(0.1f, 0.08f);
    private static readonly Vector2 WindowMax = new(0.9f, 0.92f);

    private static ILogger _logger = null!;
    private static FeedbackFolder _folder = null!;
    private static FeedbackScreen? _open;
    private static FeedbackCategory _category;
    private static string _draft = "";
    private static bool _kept;

    private readonly List<TMP_Text> _previewParts = [];
    private FeedbackBuild _build = null!;
    private FeedbackOutfit _outfit = null!;
    private Func<string, string> _names = null!;
    private IReadOnlyList<string> _identities = [];
    private DateTime _written;
    private bool _includeOutfit = true;
    private string _report = "";
    private RectTransform _preview = null!;
    private TMP_Text _status = null!;
    private List<HudHider> _hudHiders = [];
    private bool _dollHidden;
    private bool _done;

    /// <summary>True if the form can open in this scene: an outfit is being played and the main game menu's widgets were found.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(FeedbackScreen)) && NativeTemplates.Current != null && ActiveOutfit.Company != null;

    internal static void Initialize(ILogger logger, string folder)
    {
        _logger = logger;
        _folder = new FeedbackFolder(folder, logger);
        DebugState.Register("feedback", () => _open == null ? "closed" : $"open, {_open._report.Length} characters");
        if (!Features.IsEnabled(typeof(FeedbackScreen)))
            logger.Warn($"Feature '{FeatureName}' is unavailable; the escape menu has no Feedback button");
    }

    /// <summary>Opens the form over the root canvas <paramref name="canvas" />, unless it is open.</summary>
    /// <exception cref="InvalidOperationException">No outfit is being played, or the form can't be built.</exception>
    public static void Show(Canvas canvas)
    {
        if (_open != null)
            return;
        _open = Open<FeedbackScreen>("MercHavoc.Feedback", WindowMin, WindowMax, _logger, screen =>
        {
            screen.CoverHud();
            screen.Read();
        }, canvas);
    }

    protected override void Build(PageContext context)
    {
        var column = NativeWidgets.Column(context.Root, Spacing);
        var panes = NativeWidgets.Row(column, PaneSpacing);
        NativeWidgets.Layout(panes).flexibleHeight = 1f;
        BuildForm(HubRows.Pane(panes, 2f, true));
        var preview = HubRows.Pane(panes, 3f, true);
        NativeWidgets.Header(preview, "Preview");
        _preview = NativeWidgets.ScrollList(preview, 0f);
        _previewParts.Clear();

        var actions = NativeWidgets.Row(column, Spacing, false);
        Action(actions, "Save", Save);
        Action(actions, "Copy", Copy);
        Action(actions, "Open Folder", () =>
        {
            _folder.Open();
            return "";
        });
        _status = NativeWidgets.Label(actions, "");
        _status.alignment = TextAlignmentOptions.Left;
        _status.richText = false;
        _status.textWrappingMode = TextWrappingModes.NoWrap;
        var status = NativeWidgets.Layout(_status);
        status.preferredWidth = 0f;
        status.flexibleWidth = 1f;
        Action(actions, "Close", () =>
        {
            _done = true;
            return "";
        });
        Refresh();
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, "The form failed to build; see the log.", NativeWidgets.RefusalColor);
        NativeWidgets.Layout(NativeWidgets.Button(NativeWidgets.Row(column, expandWidth: false), "Close", () => _done = true)).preferredWidth = ActionWidth;
    }

    protected override void LateUpdate()
    {
        if (_done)
        {
            Close();
            return;
        }

        base.LateUpdate();
    }

    protected override void OnClosed()
    {
        if (_open == this)
            _open = null;
        if (_kept)
            _draft = "";
        _kept = false;
    }

    private void BuildForm(Transform column)
    {
        NativeWidgets.Header(column, "Feedback");
        NativeFields.Dropdown(column, Enum.GetNames(typeof(FeedbackCategory)), (int)_category, index =>
        {
            _category = (FeedbackCategory)index;
            Changed();
        });
        NativeFields.TextArea(column, "Your feedback", _draft, MaxTextLength, text =>
        {
            _draft = text;
            Changed();
        });
        Button include = null!;
        include = NativeWidgets.FilterButton(column, "Include outfit data", () =>
        {
            _includeOutfit = !_includeOutfit;
            NativeWidgets.Mark(include, _includeOutfit);
            Changed();
        }, _includeOutfit);
    }

    // A button that runs an action and shows what it returns, or why it failed, beside the buttons.
    private void Action(Transform row, string label, Func<string> action) =>
        NativeWidgets.Layout(NativeWidgets.Button(row, label, () =>
        {
            var done = "";
            var failure = MenuAction.Run(() => done = action(), Logger);
            _status.text = failure ?? done;
            _status.color = failure == null ? NativeWidgets.MutedColor : NativeWidgets.RefusalColor;
        })).preferredWidth = ActionWidth;

    private string Save()
    {
        var name = FeedbackReport.FileName(DateTime.Now, _includeOutfit ? ActiveOutfit.SlotId?.Value : null);
        _folder.Save(name, _report);
        _kept = true;
        return $"Saved {name}";
    }

    private string Copy()
    {
        GUIUtility.systemCopyBuffer = _report;
        _kept = true;
        return "Copied";
    }

    private void Changed()
    {
        _kept = false;
        _status.text = "";
        Refresh();
    }

    private void Read()
    {
        _build = FeedbackSource.Build(Logger);
        _outfit = FeedbackSource.Outfit(Logger) ?? throw new InvalidOperationException("No outfit is being played.");
        _names = FeedbackSource.Names(Logger);
        _identities = FeedbackSource.Identities();
        _written = DateTime.Now;
    }

    // The preview is the report itself, in parts of whole lines, as one text can't show that many letters.
    private void Refresh()
    {
        _report = FeedbackReport.Write(new FeedbackInput(_category, _draft, _written, _build, _includeOutfit ? _outfit : null, _names, _identities));
        var parts = Parts(_report);
        while (_previewParts.Count < parts.Count)
        {
            var label = NativeWidgets.Label(_preview, "");
            label.richText = false;
            label.fontSize = PreviewFontSize;
            _previewParts.Add(label);
        }

        for (var i = 0; i < _previewParts.Count; i++)
        {
            _previewParts[i].gameObject.SetActive(i < parts.Count);
            if (i < parts.Count && _previewParts[i].text != parts[i])
                _previewParts[i].text = parts[i];
        }
    }

    private static List<string> Parts(string report)
    {
        var parts = new List<string>();
        var part = new List<string>();
        foreach (var line in report.TrimEnd('\n').Split('\n'))
        {
            if (part.Count > 0 && part.Sum(l => l.Length) + line.Length > PreviewPartLength)
            {
                parts.Add(string.Join("\n", part));
                part.Clear();
            }

            part.Add(line);
        }

        parts.Add(string.Join("\n", part));
        return parts;
    }

    // The mission's HUD shows over a canvas; the game's Home key, which would hide it, is a key of the text field.
    private void CoverHud()
    {
        _dollHidden = SectionDamage.PaperDollHidden;
        SectionDamage.PaperDollHidden = true;
        _hudHiders = FindObjectsByType<HudHider>(FindObjectsSortMode.None).Where(h => h.enabled).ToList();
        foreach (var hider in _hudHiders)
            hider.enabled = false;
    }

    private void OnEnable()
    {
        PlayerInputController.OnEscape += OnEscape;
        PlayerInputController.OnBackAction += OnEscape;
    }

    private void OnDisable()
    {
        SectionDamage.PaperDollHidden = _dollHidden;
        foreach (var hider in _hudHiders.Where(h => h != null))
            hider.enabled = true;
        PlayerInputController.OnEscape -= OnEscape;
        PlayerInputController.OnBackAction -= OnEscape;
    }

    private void OnEscape()
    {
        if (!EscapeGuard.Holding)
            _done = true;
    }
}
