using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Economy;

public class StockDrawTests
{
    private static readonly ChassisPieceStock NoPieces = new([]);

    // Ten units, weapons and modules of each grade, and two pieces of grade 1.
    private static readonly IReadOnlyDictionary<ListingKind, IReadOnlyList<Listing>> Pools = new Dictionary<ListingKind, IReadOnlyList<Listing>>
    {
        [ListingKind.Unit] = Graded("unit", ListingKind.Unit),
        [ListingKind.Weapon] = Graded("weapon", ListingKind.Weapon),
        [ListingKind.Module] = Graded("module", ListingKind.Module),
        [ListingKind.Piece] = [new Listing("piece:a", ListingKind.Piece, 1, 1), new Listing("piece:b", ListingKind.Piece, 1, 1)]
    };

    private static IReadOnlyList<Listing> Graded(string name, ListingKind kind) =>
        Enumerable.Range(1, StockRules.Grades).SelectMany(grade => Enumerable.Range(1, 10).Select(i => new Listing($"{name}-{grade}-{i}", kind, grade, 1))).ToList();

    private static IReadOnlyList<StockEntry> Draw(int number, int ceiling = 2, ChassisPieceStock? held = null, StockRules? rules = null) =>
        StockDraw.Offers(Pools, rules ?? StockFixtures.Rules(), ceiling, held ?? NoPieces, 42, number);

    private static int GradeOf(StockEntry entry) => Pools[entry.Kind].Single(listing => listing.Key == entry.Key).Grade;

    [Test]
    public void Offers_AreTheSameForTheSameSeedAndRestock()
    {
        Draw(3).Should().Equal(Draw(3));
        Draw(4).Should().NotEqual(Draw(3));
        StockDraw.Offers(Pools, StockFixtures.Rules(), 2, NoPieces, 43, 3).Should().NotEqual(Draw(3));
    }

    [Test]
    public void Offers_FillEachKindsSlotsWithDifferentListingsAsFarAsItsPoolGoes()
    {
        var offers = Draw(1, rules: StockFixtures.Rules(pieces: 3));

        offers.Should().OnlyContain(entry => entry.List == StockEntry.Offers);
        offers.Select(entry => entry.Key).Should().OnlyHaveUniqueItems();
        offers.GroupBy(entry => entry.Kind).ToDictionary(group => group.Key, group => group.Count()).Should().BeEquivalentTo(
            new Dictionary<ListingKind, int> { [ListingKind.Unit] = 5, [ListingKind.Weapon] = 7, [ListingKind.Module] = 4, [ListingKind.Piece] = 2 });
    }

    [Test]
    public void Offers_DrawOnlyTheGradesTheCeilingWeighs()
    {
        var low = Enumerable.Range(1, 50).SelectMany(number => Draw(number)).Where(entry => entry.Kind != ListingKind.Piece).Select(GradeOf).ToList();
        var high = Enumerable.Range(1, 50).SelectMany(number => Draw(number, 8)).Where(entry => entry.Kind != ListingKind.Piece).Select(GradeOf).ToList();

        low.Should().OnlyContain(grade => grade <= 2).And.Contain(1).And.Contain(2);
        high.Should().Contain(4);
    }

    [Test]
    public void Offers_FavourPiecesOfChassisTheOutfitHoldsPiecesOf()
    {
        var held = new ChassisPieceStock([new ChassisPieceCount(new ChassisPiece("b"), 1), new ChassisPieceCount(new ChassisPiece("a", "a-variant"), 2)]);
        var rules = StockFixtures.Rules(pieces: 1);

        var drawn = Enumerable.Range(1, 400).Select(number => Draw(number, held: held, rules: rules).Single(entry => entry.Kind == ListingKind.Piece).Key).ToList();

        // Plain pieces of b weigh 3, a's weigh 1, as the outfit holds only variant pieces of a.
        drawn.Count(key => key == "piece:b").Should().BeInRange(260, 340);
    }

    [Test]
    public void Offers_HoldAQuantityByKindAndGrade()
    {
        var offers = Enumerable.Range(1, 30).SelectMany(number => Draw(number, 8)).ToList();

        offers.Where(entry => entry.Kind == ListingKind.Unit).Should().OnlyContain(entry => entry.Count == 1);
        offers.Where(entry => entry.Kind == ListingKind.Piece).Select(entry => entry.Count).Distinct().Should().BeEquivalentTo([1, 2]);
        offers.Where(entry => entry.Kind == ListingKind.Weapon && GradeOf(entry) == 1).Select(entry => entry.Count).Distinct().Should().BeEquivalentTo([2, 3, 4]);
        offers.Where(entry => entry.Kind == ListingKind.Module && GradeOf(entry) == 4).Should().OnlyContain(entry => entry.Count == 1);
    }
}
