using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Debriefs;

public class AfterActionReportTests
{
    private const string Mech = "mech-guid";
    private const string Scout = "scout-guid";
    private const string Gun = "gun-guid";

    private static readonly Func<string, string> Names = id => id;
    private static readonly RepairRates Rates = new(1000, 200, 1, 3, 4000, 10);

    // Unit 1 deploys as the main unit, unit 2 as a squadmate; unit 3 stays home.
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000,
        [new UnitSpec("Creaker", Mech, 1, [], []), new UnitSpec("Rattler", Mech, 1, [], []), new UnitSpec("Spare", Mech, 1, [], [])], []);

    // A totaled unit is always recovered; a mech takes 3 pieces, a scout 2. The tests set the salvage pool themselves.
    private static DebriefRules Rules() =>
        new(new LossRules(1, 1, 0.1, 1, 1),
            new SalvageRules(3, new Dictionary<string, int> { [Scout] = 2 }, 0.3, [], 1),
            new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>>()));

    private static Debrief Debrief(Company company, params Salvage[] pool) =>
        Debrief(company, pool.Length, pool);

    private static Debrief Debrief(Company company, int picks, IReadOnlyList<Salvage> pool, double mainHull = 1, bool squadmateDestroyed = false)
    {
        var record = new ContractRecord("c1", "Raid", "militia", "Militia", ContractEnding.Completed, 9000, 1, 2, CalendarDate.First);
        var outcome = new MissionOutcome(1, false, [new SquadmateOutcome(2, squadmateDestroyed, squadmateDestroyed ? 0 : 1, 1)], [], 0, mainHull);
        var debrief = Debriefing.Resolve(company, record, outcome, Rules()) with { SalvagePool = pool, Picks = picks };
        company.Debrief = debrief;
        return debrief;
    }

    private static Salvage Piece(string chassis, string? variant = null) => new(SalvageKind.ChassisPiece, chassis, variant);

    private static Salvage Item(string id) => new(SalvageKind.Item, id);

    [Test]
    public void Toggle_PicksUpToTheShareAndDropsAPickedPiece()
    {
        var picks = new SalvagePicks(Debrief(Company.Found(Scenario, BaseFixtures.Catalog), 2, [Item(Gun), Item(Gun), Item(Gun)]));

        picks.Toggle(0);
        picks.Left.Should().Be(1);
        picks.Toggle(2);
        picks.Left.Should().Be(0);
        var pickPastTheShare = () => picks.Toggle(1);

        pickPastTheShare.Should().Throw<InvalidOperationException>().WithMessage("No picks left.");
        picks.Picked.Should().Equal(0, 2);
        picks.Toggle(0);
        picks.Picked.Should().Equal(2);
        picks.Contains(2).Should().BeTrue();
    }

    [Test]
    public void Left_IsNoMoreThanThePoolHas() =>
        new SalvagePicks(Debrief(Company.Found(Scenario, BaseFixtures.Catalog), 3, [Item(Gun)])).Left.Should().Be(1);

    [Test]
    public void Toggle_RefusesAPieceOutsideThePool()
    {
        var picks = new SalvagePicks(Debrief(Company.Found(Scenario, BaseFixtures.Catalog), Item(Gun)));

        var pick = () => picks.Toggle(1);

        pick.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void Assembly_CountsPiecesInStockAndPickedPerChassisInThePool()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.ChassisPieces.Add(new ChassisPiece(Mech), 2);
        var picks = new SalvagePicks(Debrief(company, Piece(Mech), Item(Gun), Piece(Scout), Piece(Mech)));
        picks.Toggle(0);

        var assembly = picks.Assembly(company, Rules().Salvage);

        assembly.Should().Equal(new ChassisAssembly(new ChassisPiece(Mech), 2, 1, 3), new ChassisAssembly(new ChassisPiece(Scout), 0, 0, 2));
        assembly.Select(a => (a.Total, a.Complete)).Should().Equal((3, true), (0, false));
    }

    [Test]
    public void Assembly_CountsAVariantsPiecesApartFromThoseOfItsChassis()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.ChassisPieces.Add(new ChassisPiece(Mech, "mech-g2"), 1);
        var picks = new SalvagePicks(Debrief(company, Piece(Mech), Piece(Mech, "mech-g2"), Piece(Mech, "MECH-G2")));
        picks.Toggle(1);
        picks.Toggle(2);

        var assembly = picks.Assembly(company, Rules().Salvage);

        assembly.Should().Equal(new ChassisAssembly(new ChassisPiece(Mech), 0, 0, 3), new ChassisAssembly(new ChassisPiece(Mech, "mech-g2"), 1, 2, 3));
        assembly[1].Complete.Should().BeTrue();
    }

    [Test]
    public void ChassisBuilds_NameAVariantsPiecesByItsDesignation()
    {
        var variant = new Variant("mech-g2", "Mech G-2", "Rivet", Mech, UnitLoadout.Empty, [VariantAvailability.Market]);
        var builds = new ChassisBuilds(new VariantBook([variant]), id => id == Mech ? "Mech" : id);

        builds.NameOf(new ChassisPiece(Mech, "mech-g2")).Should().Be("Mech G-2");
        builds.NameOf(new ChassisPiece(Mech)).Should().Be("Mech");
    }

    [Test]
    public void Assembly_TakesAtLeastOnePiecePerUnit()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var picks = new SalvagePicks(Debrief(company, Piece(Scout)));
        picks.Toggle(0);

        var assembly = picks.Assembly(company, new SalvageRules(3, new Dictionary<string, int> { [Scout] = 0 }, 0.3, [], 1));

        assembly.Should().Equal(new ChassisAssembly(new ChassisPiece(Scout), 0, 1, 1));
        assembly[0].Complete.Should().BeTrue();
    }

    [Test]
    public void Repairs_ListTheDeployedUnitsThatCameBackDamagedOrAsWrecks()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(3, [new SectionCondition("arm-left", 0.5, 1, [], [], [])]);
        var debrief = Debrief(company, 0, [], 0.5, true);

        var repairs = AfterActionReport.Repairs(company, debrief, Rates);

        repairs.Select(r => (r.Unit.Id, r.Fate)).Should().Equal((1, UnitFateKind.Returned), (2, UnitFateKind.Recovered));
        repairs[0].Quote.Lines.Should().ContainSingle().Which.Part.Should().Be(RepairQuote.Hull);
        repairs[1].Job.Should().BeNull();
    }

    [Test]
    public void Repairs_KeepAUnitRepairedSinceWithItsJob()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var debrief = Debrief(company, 0, [], 0.5);
        company.Repair(1, Rates);

        var repairs = AfterActionReport.Repairs(company, debrief, Rates);

        repairs.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Quote = new { IsEmpty = true }, Job = new { UnitId = 1 } });
    }
}
