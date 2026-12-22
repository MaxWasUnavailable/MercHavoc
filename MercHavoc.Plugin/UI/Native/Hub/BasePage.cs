using System.Linq;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's page of the outfit's base: its drawing (<see cref="BaseDrawingPicker" />) over the list of its sections
///     (<see cref="BaseSectionList" />), in both of which a section is selected, and beside them the selected one's entries, each with its effects, price, days and upkeep and its Install or Fit button, "Fitted" or the days
///     left, over the upkeep of all upgrades. A level below the fitted one shows its effects only. Selecting a section
///     changes the page in place; an entry that can't be installed has its button off.
/// </summary>
internal sealed class BasePage : IHubPage
{
    private const float PaneSpacing = 24f;
    private const float DrawingSpacing = 16f;
    private const float EntrySpacing = 16f;
    private const float StateHeight = 34f;

    private string? _selected;

    public string Title => "Base";

    public int Order => 40;

    public StatusLine? Status(Company company) => HubStatus.Base(company);

    public void Build(PageContext context)
    {
        var sections = context.Company.Base.Sections;
        if (sections.Count == 0)
        {
            NativeWidgets.Label(NativeWidgets.Column(context.Root), "Base upgrades unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        if (context.Entered || sections.All(section => section.Id != _selected))
            _selected = sections[0].Id;

        var row = NativeWidgets.Row(context.Root, PaneSpacing);
        var left = HubRows.Pane(row, 3f, true);
        var details = HubRows.Pane(row, 1f, true);
        left.GetComponent<VerticalLayoutGroup>().spacing = DrawingSpacing;
        var below = DrawingSpacing + BaseSectionList.Height(sections.Count);
        SelectionMarks<string>? drawing = null;
        SelectionMarks<string> list = null!;
        drawing = BaseDrawingPicker.Build(left, context.Root, below, context.Company.Base, _selected!, Select);
        list = BaseSectionList.Build(left, context.Company, _selected!, Select);
        BuildDetails(details);

        void Select(string id) => context.Change(() =>
        {
            _selected = id;
            drawing?.Select(id);
            if (list.Select(id))
                NativeWidgets.Refill(details, BuildDetails);
        });

        void BuildDetails(RectTransform column) => BuildSection(column, context, sections.Single(section => section.Id == _selected));
    }

    private static void BuildSection(Transform column, PageContext context, BaseSection section)
    {
        var company = context.Company;
        NativeWidgets.Header(column, section.Label);
        var list = NativeWidgets.ScrollList(column, EntrySpacing);
        var passed = section.Kind == BaseSectionKind.Levels && company.Base.EntryIn(section.Id) is { } level
            ? section.Entries.TakeWhile(entry => entry != level).ToList()
            : [];
        foreach (var entry in section.Entries)
            BuildEntry(NativeWidgets.Column(list), context, section, entry, passed.Contains(entry));

        NativeWidgets.SubHeader(column, "All Upgrades");
        NativeWidgets.PropertyRow(column, "Upkeep", MercText.Scrip(company.Base.UpkeepOn(company.Date)));
    }

    private static void BuildEntry(Transform column, PageContext context, BaseSection section, BaseEntry entry, bool passed)
    {
        var company = context.Company;
        NativeWidgets.SubHeader(column, entry.Label);
        for (var i = 0; i < entry.Effects.Count; i++)
            NativeWidgets.PropertyRow(column, i == 0 ? "Effect" : "", entry.Effects[i].Describe());
        if (passed)
            return;

        var fitted = entry == company.Base.EntryIn(section.Id);
        var work = company.Base.InstallationIn(section.Id);
        if (fitted || work?.EntryId == entry.Id)
        {
            Upkeep();
            State(fitted ? "Fitted" : $"{MercText.Days(work!.Completes.Day - company.Date.Day)} left");
            return;
        }

        var refusal = company.InstallRefusalOf(section, entry);
        var price = company.Base.PriceOf(section, entry);
        if (price > company.Funds)
            NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(price), NativeWidgets.RefusalColor);
        else if (price > 0)
            NativeWidgets.PropertyRow(column, "Price", MercText.Scrip(price));
        if (entry.InstallDays > 0)
            NativeWidgets.PropertyRow(column, "Install", MercText.Days(entry.InstallDays));
        Upkeep();
        NativeWidgets.Button(column, section.Kind == BaseSectionKind.Modules && price == 0 ? "Fit" : "Install",
            () => context.Run(() => BaseUpgrades.Install(section.Id, entry.Id)), refusal == InstallRefusal.None && !company.HasEnded);

        void Upkeep() => NativeWidgets.PropertyRow(column, "Upkeep", MercText.Scrip(entry.Upkeep));

        // In place of the button.
        void State(string text)
        {
            var label = NativeWidgets.Label(column, text, fitted ? HubRows.IncomeColor : NativeWidgets.SelectedColor);
            label.alignment = TextAlignmentOptions.Center;
            var layout = NativeWidgets.Layout(label);
            layout.minHeight = layout.preferredHeight = StateHeight;
        }
    }
}
