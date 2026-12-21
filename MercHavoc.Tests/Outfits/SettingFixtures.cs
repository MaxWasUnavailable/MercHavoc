using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Outfits;

/// <summary>A catalog of one setting of each kind: the market's restock interval, a toggle and a choice.</summary>
internal static class SettingFixtures
{
    public const string Toggle = "test.toggle";
    public const string Choice = "test.choice";

    public static readonly SettingDefinition RestockDays =
        new(Market.RestockDaysSetting, "Market restock", SettingKind.Number, "7", 1, 30, Unit: "days");

    public static readonly SettingCatalog Catalog = new([
        RestockDays,
        new SettingDefinition(Toggle, "Toggle", SettingKind.Toggle, "off"),
        new SettingDefinition(Choice, "Choice", SettingKind.Choice, "normal", Choices: [new SettingChoice("normal", "Normal"), new SettingChoice("hard", "Hard")])
    ]);
}
