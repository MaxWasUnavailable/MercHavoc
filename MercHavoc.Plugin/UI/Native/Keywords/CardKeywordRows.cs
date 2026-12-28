using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Plugin.Items;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     The tooltips of stat rows' names: a name with one has a dotted underline (<see cref="KeywordUnderline" />) and shows it
///     under the pointer (<see cref="Explain" />, which the <see cref="StatTable" /> uses). In the game's own lists of an
///     item's extra properties the rows of card keywords (<see cref="CardKeywordLines" />) get theirs as the list is built.
///     The vehicle builder's item panel, which the pointer can't reach, shows its rule keywords' tooltips under it
///     (<see cref="KeywordStack" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._itemPropertyTypeData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._content))]
internal static class CardKeywordRows
{
    /// <summary>The self-check feature of the card keywords.</summary>
    public const string FeatureName = "Card keywords";

    /// <summary>Puts the keywords of <paramref name="item" /> on the rows <paramref name="list" /> has just built for it.</summary>
    public static void Decorate(ItemPropertiesList list, ItemData item)
    {
        var content = list.ContentList != null ? list.ContentList : list.transform;
        foreach (var row in content.GetComponentsInChildren<ItemPropertyCardHandler>(true))
        {
            // The game destroys the last item's rows at the end of the frame only; they are decorated already.
            if (row._nameText == null || row._nameText.GetComponent<KeywordHover>() != null)
                continue;
            if (CardKeywordLines.NameOf(row._itemPropertyTypeData) is { } keyword)
                Explain(row, keyword);
        }

        if (Unreachable(list) is { } card)
            KeywordStack.Show(card, (item.Properties ?? []).Select(p => p == null || !CardKeywordLines.IsRule(p.PropertyTypeData) ? null : CardKeywordLines.NameOf(p.PropertyTypeData))
                .Where(keyword => keyword != null).Select(keyword => keyword!).Distinct().ToList());
    }

    /// <summary>Shows <paramref name="keyword" /> while the pointer is over the name of <paramref name="row" />, which is underlined; nothing while the feature is disabled.</summary>
    public static void Explain(ItemPropertyCardHandler row, KeywordText keyword)
    {
        if (!Features.IsEnabled(typeof(CardKeywordRows)))
            return;
        var name = row._nameText;
        name.raycastTarget = true;
        KeywordUnderline.Attach(name);
        KeywordHover.Attach(name.gameObject, keyword);
    }

    // The card a list is on when it is the vehicle builder's item panel, which closes as the pointer leaves the item it shows.
    private static RectTransform? Unreachable(ItemPropertiesList list)
    {
        var panel = list.GetComponentInParent<ItemInformationPanel>();
        if (panel == null || !panel.enabled || panel._content == null)
            return null;
        // The panel's content fills the builder, and its window is a point at the card's top; the card is the window's
        // part that holds the list.
        var card = list.transform;
        while (card.parent != null && card.parent.parent != panel._content.transform)
            card = card.parent;
        return card.parent == null ? null : (RectTransform)card;
    }
}
