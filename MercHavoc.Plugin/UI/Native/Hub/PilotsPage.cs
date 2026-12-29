using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's page of the outfit's pilots. Views: the roster, the candidates for hire and, once there are any, the
///     lost, each a list of rows (<see cref="PilotRow" />) with the selected one's profile beside it (<see cref="PilotCard" />).
///     The list says who, the profile the rest. A pilot's profile renames them in place, raises a skill for a skill point and
///     dismisses them, which asks first; a candidate's hires them, with the button off and the fee in the refusal colour
///     while the funds don't cover it. The page opens on the roster, or on the candidates without a pilot. Switching views,
///     selecting and asking change the page in place. After a hire no candidate is selected, so a second press on the same
///     spot hires nobody.
/// </summary>
internal sealed class PilotsPage : IHubPage
{
    private const float PaneSpacing = 82f;
    private const int Margin = 45;
    private const float ListShare = 5f;
    private const float ProfileShare = 6f;
    private const float RowSpacing = 10f;
    private const float ListSpacing = 8f;
    private const float NoteSize = 18f;
    private const float QuestionSize = 20f;
    private const float ActionSpacing = 16f;
    private const float ConfirmWidth = 150f;
    private const float HireSpacing = 32f;

    // The selection that is on none of the entries.
    private const string Nobody = "";

    private View _view;
    // The id of the selected entry, or null for the first one.
    private string? _selected;

    private enum View
    {
        Roster,
        Hire,
        Lost
    }

    public string Title => "Pilots";

    public int Order => 35;

    public StatusLine? Status(Company company) => HubStatus.Pilots(company);

    public void Build(PageContext context)
    {
        if (PilotContent.Book is not { } book)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), "Pilots unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var company = context.Company;
        OutfitMarket.Stocked(out _);
        var roster = company.Pilots;
        if (context.Entered)
        {
            _view = roster.Pilots.Count > 0 ? View.Roster : View.Hire;
            _selected = null;
        }

        if (_view == View.Lost && roster.Lost.Count == 0)
            _view = View.Roster;

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, Margin, 0, 0);
        var left = HubRows.Pane(row, ListShare, true);
        left.GetComponent<VerticalLayoutGroup>().spacing = ListSpacing;
        var tabs = NativeWidgets.Row(left, expandWidth: false);
        var viewTabs = new Dictionary<View, Button>();
        var viewMarks = new SelectionMarks<View>(_view, (view, marked) => TextTab.Mark(viewTabs[view], marked));
        var columns = NativeWidgets.Column(left);
        var list = NativeWidgets.ScrollList(left, RowSpacing);
        var profile = HubRows.Pane(row, ProfileShare, true);
        IReadOnlyList<Entry> entries = [];
        SelectionMarks<string> rowMarks = null!;
        TMP_Text note = null!;
        AddTab(View.Roster, "Roster", roster.Pilots.Count);
        AddTab(View.Hire, "For Hire", roster.Hiring.Candidates.Count);
        if (roster.Lost.Count > 0)
            AddTab(View.Lost, "Lost", roster.Lost.Count);
        note = PilotCard.Line(tabs, "", NoteSize, NativeWidgets.MutedColor);
        note.alignment = TextAlignmentOptions.Right;
        NativeWidgets.Layout(note).flexibleWidth = 1f;
        ShowView();

        void AddTab(View view, string label, int count) => viewTabs[view] = TextTab.Create(tabs, $"{label} {count}", () => context.Change(() =>
        {
            if (!viewMarks.Select(view))
                return;
            _view = view;
            _selected = null;
            list.anchoredPosition = Vector2.zero;
            ShowView();
        }), view == _view);

        void ShowView()
        {
            entries = Entries(context, book);
            var gone = _selected != Nobody && entries.All(entry => entry.Id != _selected);
            if (gone)
                _selected = entries.FirstOrDefault()?.Id;
            note.text = _view == View.Hire && company.End == null && company.Market.NextRestock(company.Date) is { } restock
                ? $"New list {MercText.DaysLeft(company.Date, restock)}"
                : "";
            NativeWidgets.Clear(columns);
            columns.gameObject.SetActive(entries.Count > 0);
            if (entries.Count > 0)
                PilotRow.Header(columns, list, _view == View.Hire);
            NativeWidgets.Refill(list, rows => BuildList(rows, gone));
            NativeWidgets.Refill(profile, BuildProfile);
        }

        void BuildList(RectTransform rows, bool showSelected)
        {
            if (entries.Count == 0)
            {
                NativeWidgets.Label(rows, _view == View.Hire ? "Nobody for hire" : "No pilots", NativeWidgets.MutedColor);
                return;
            }

            var byId = entries.ToDictionary(entry => entry.Id,
                entry => PilotRow.Create(rows, book.Faces, entry.Who.Face, entry.Who.Skills, entry.Name, entry.Line, entry.Fee, () => Select(entry.Id)));
            rowMarks = new SelectionMarks<string>(_selected!, (id, marked) =>
            {
                if (byId.TryGetValue(id, out var entry))
                    entry.Mark(marked);
            });
            if (!byId.TryGetValue(_selected!, out var selected))
                return;
            selected.Mark(true);
            if (showSelected)
                ScrollIntoView.Show(selected.Button);
        }

        void BuildProfile(RectTransform column) => entries.FirstOrDefault(entry => entry.Id == _selected)?.Profile(column);

        void Select(string id) => context.Change(() =>
        {
            _selected = id;
            if (rowMarks.Select(id))
                NativeWidgets.Refill(profile, BuildProfile);
        });
    }

    private IReadOnlyList<Entry> Entries(PageContext context, PilotBook book)
    {
        var roster = context.Company.Pilots;
        return _view switch
        {
            View.Roster => roster.Pilots.Select(pilot => OnRoster(context, book, pilot)).ToList(),
            View.Hire => roster.Hiring.Candidates.Select((candidate, index) => ForHire(context, book, candidate, index)).ToList(),
            _ => roster.Lost.Reverse().Select(lost => Killed(book, lost)).ToList()
        };
    }

    private Entry OnRoster(PageContext context, PilotBook book, Pilot pilot)
    {
        var unit = OutfitPilots.UnitOf(pilot.Id)?.ToString();
        var line = pilot.SkillPoints > 0
            ? new StatusLine(Formats.Count(pilot.SkillPoints, "skill point"), StatusTone.Warning)
            : new StatusLine(unit ?? "No unit");
        return new Entry($"{pilot.Id}", pilot.Profile, pilot.Nickname ?? pilot.Name, line, null, column =>
        {
            var running = !context.Company.HasEnded;
            TMP_InputField? name = null;
            PilotCard.Build(column, book, pilot.Profile, texts =>
            {
                if (running)
                    name = NativeFields.NameField(texts, pilot.NameWithCallsign, PilotCard.NameSize, pilot.Nickname ?? "", pilot.DefaultCallsign, UnitNickname.MaxLength,
                        text => context.Run(() => OutfitPilots.Rename(pilot.Id, text)));
                else
                    PilotCard.Name(texts, pilot.NameWithCallsign);
            }, Facts(unit, Formats.Count(pilot.Contracts, "contract"), Wage(pilot.Skills)), skill =>
                running && pilot.Refusal(skill) == ImproveRefusal.None ? () => context.Run(() => OutfitPilots.Improve(pilot.Id, skill)) : null);
            if (running)
                BuildActions(column, context, pilot, name!);
        });
    }

    private Entry ForHire(PageContext context, PilotBook book, PilotProfile candidate, int index)
    {
        var fee = book.Rules.FeeOf(candidate.Skills);
        var covered = fee <= context.Company.Funds;
        return new Entry($"{index}", candidate, candidate.Name, new StatusLine(book.Habits.Find(candidate.Habit)?.Name ?? ""), (fee, covered), column =>
        {
            PilotCard.Build(column, book, candidate, texts => PilotCard.Name(texts, candidate.Name), Facts(Wage(candidate.Skills)), _ => null);
            NativeWidgets.Spacer(column, HireSpacing);
            NativeWidgets.Button(column, $"Hire for {MercText.Scrip(fee)}", () => context.Run(() =>
            {
                OutfitPilots.Hire(index);
                _selected = Nobody;
            }), covered && !context.Company.HasEnded);
        });
    }

    private static Entry Killed(PilotBook book, LostPilot lost)
    {
        var pilot = lost.Pilot;
        return new Entry($"{pilot.Id}", pilot.Profile, pilot.Nickname ?? pilot.Name, new StatusLine(MercText.Day(lost.Date)), null, column =>
            PilotCard.Build(column, book, pilot.Profile, texts => PilotCard.Name(texts, pilot.NameWithCallsign),
                Facts(lost.Unit, Formats.Count(pilot.Contracts, "contract")), _ => null));
    }

    // Rename and Dismiss at the foot of the profile. Dismiss asks first, with the button that does it left of where it was
    // pressed and Cancel in its place.
    private static void BuildActions(Transform column, PageContext context, Pilot pilot, TMP_InputField name)
    {
        NativeWidgets.Layout(NativeWidgets.Spacer(column, 0f)).flexibleHeight = 1f;
        var row = NativeWidgets.Row(column, ActionSpacing, false);
        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
        var question = PilotCard.Line(row, $"Dismiss {pilot.Callsign}?", QuestionSize, NativeWidgets.SelectedColor);
        var confirm = NativeWidgets.Button(row, "Dismiss", () => context.Run(() => OutfitPilots.Dismiss(pilot.Id)));
        var confirmLayout = NativeWidgets.Layout(confirm);
        confirmLayout.minWidth = confirmLayout.preferredWidth = ConfirmWidth;
        var rename = TextTab.Action(row, "Rename", () => NativeFields.Edit(name));
        var asked = false;
        Button ask = null!;
        ask = TextTab.Action(row, "Dismiss", () => context.Change(() =>
        {
            asked = !asked;
            Show();
        }));
        Show();

        void Show()
        {
            question.gameObject.SetActive(asked);
            confirm.gameObject.SetActive(asked);
            rename.gameObject.SetActive(!asked);
            NativeWidgets.SetLabel(ask, asked ? "Cancel" : "Dismiss");
        }
    }

    // "1,200 a month", or null while the rates are unavailable.
    private static string? Wage(PilotSkills skills) => EconomyRates.Upkeep is { } upkeep ? $"{Formats.Amount(upkeep.WageOf(skills))} a month" : null;

    private static string Facts(params string?[] facts) => string.Join(" · ", facts.Where(fact => !string.IsNullOrEmpty(fact)));

    // A row of the list: the id the selection holds, who it is, the name and the line it shows, a candidate's fee and
    // whether the funds cover it, and what builds the profile.
    private sealed class Entry(string id, PilotProfile who, string name, StatusLine line, (int Amount, bool Covered)? fee, Action<Transform> profile)
    {
        public string Id { get; } = id;
        public PilotProfile Who { get; } = who;
        public string Name { get; } = name;
        public StatusLine Line { get; } = line;
        public (int Amount, bool Covered)? Fee { get; } = fee;
        public Action<Transform> Profile { get; } = profile;
    }
}
