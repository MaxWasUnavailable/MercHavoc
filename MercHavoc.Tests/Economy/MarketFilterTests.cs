using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;

namespace MercHavoc.Tests.Economy;

public class MarketFilterTests
{
    private const int Type = 0;
    private const int Size = 1;

    private static readonly FilterListing Cannon = Weapon("AC-20 Cannon", "Ballistic", 0, "Heavy", 3, 9000);
    private static readonly FilterListing Rifle = Weapon("MG7", "Ballistic", 0, "Light", 1, 2000);
    private static readonly FilterListing Laser = Weapon("Pulse Laser", "Energy", 1, "Medium", 2, 6000);
    private static readonly FilterListing[] Listings = [Cannon, Rifle, Laser];

    [Test]
    public void Options_AreTheListingsValuesInOrder_AndNoneForASingleValue()
    {
        var filter = new MarketFilter(2);

        filter.Options(Listings, Size).Should().Equal("Light", "Medium", "Heavy");
        filter.Options([Cannon, Rifle], Type).Should().BeEmpty();
    }

    [Test]
    public void Apply_KeepsTheListingsWithEverySelectedValueInTheirOrder()
    {
        var filter = new MarketFilter(2);
        filter.Select(Type, "Ballistic");

        filter.Apply(Listings, l => l, 0).Should().Equal(Cannon, Rifle);

        filter.Select(Size, "Light");
        filter.Apply(Listings, l => l, 0).Should().Equal(Rifle);
        filter.IsActive(Listings).Should().BeTrue();
    }

    [Test]
    public void Select_OfTheSelectedValue_KeepsIt()
    {
        var filter = new MarketFilter(2);
        filter.Select(Type, "Energy");
        filter.Select(Type, "Energy");

        filter.Apply(Listings, l => l, 0).Should().Equal(Laser);
    }

    [Test]
    public void Select_OfNull_ClearsTheValue()
    {
        var filter = new MarketFilter(2);
        filter.Select(Type, "Energy");
        filter.Select(Type, null);

        filter.Selected(Listings, Type).Should().BeNull();
        filter.Apply(Listings, l => l, 0).Should().Equal(Listings);
        filter.IsActive(Listings).Should().BeFalse();
    }

    [Test]
    public void Apply_OnlyAffordable_KeepsWhatTheFundsCover()
    {
        var filter = new MarketFilter(2);
        filter.ToggleAffordable();

        filter.Apply(Listings, l => l, 6000).Should().Equal(Rifle, Laser);
    }

    [Test]
    public void Apply_OnlyAffordableWithASelectedValue_KeepsWhatPassesBoth()
    {
        var filter = new MarketFilter(2);
        filter.Select(Type, "Ballistic");
        filter.ToggleAffordable();

        filter.Apply(Listings, l => l, 6000).Should().Equal(Rifle);
    }

    [Test]
    public void ASelectionNoListingHas_IsIgnoredButKept()
    {
        var filter = new MarketFilter(2);
        filter.Select(Size, "Medium");

        filter.Selected([Cannon, Rifle], Size).Should().BeNull();
        filter.Apply([Cannon, Rifle], l => l, 0).Should().Equal(Cannon, Rifle);
        filter.Selected(Listings, Size).Should().Be("Medium");
    }

    [TestCase("laser", "Pulse Laser")]
    [TestCase(" ac 20 ", "AC-20 Cannon")]
    [TestCase("energy", "Pulse Laser")]
    [TestCase("ballistic mg", "MG7")]
    [TestCase("heavy")]
    public void Search_KeepsTheListingsWhoseNameOrTypeHasEveryWord(string search, params string[] names)
    {
        var filter = new MarketFilter(2) { Search = search };

        filter.Apply(Listings, l => l, 0).Select(l => l.Name).Should().Equal(names);
        filter.IsActive(Listings).Should().BeTrue();
    }

    [Test]
    public void Search_WithASelectedValue_KeepsWhatPassesBoth()
    {
        var filter = new MarketFilter(2) { Search = "ballistic" };
        filter.Select(Size, "Light");

        filter.Apply(Listings, l => l, 0).Should().Equal(Rifle);
    }

    [Test]
    public void ABlankSearch_NarrowsNothing()
    {
        var filter = new MarketFilter(0) { Search = "  " };

        filter.IsSearching.Should().BeFalse();
        filter.IsActive(Listings).Should().BeFalse();
        filter.Apply(Listings, l => l, 0).Should().Equal(Listings);
    }

    private static FilterListing Weapon(string name, string type, int typeOrder, string size, int sizeOrder, int price) =>
        new(name, [new FacetValue(type, typeOrder), new FacetValue(size, sizeOrder)], price);
}
