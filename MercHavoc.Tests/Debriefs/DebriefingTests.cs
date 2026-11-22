using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Debriefs;

public class DebriefingTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Plate = "plate-guid";
    private const string Cannon = "cannon-guid";
    private const string Hound = "Hound";

    private static readonly Func<string, string> Names = id => id == Mech ? "Badger" : id;
    private static readonly ChassisBuilds Builds = new(VariantBook.Empty, Names);

    // Unit 1 deploys as the main unit, unit 2 as a squadmate; unit 3 stays home.
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000,
        [
            new UnitSpec("Creaker", Mech, 1, [new WeaponFit(0, Gun)], [new ModuleFit(0, 0, Plate)]),
            new UnitSpec("Rattler", Mech, 1, [new WeaponFit(0, Gun)], []),
            new UnitSpec("Spare", Mech, 1, [], [])
        ],
        []);

    // Rolls with a chance of 0 or 1 always fail or succeed, whatever the seed.
    private static DebriefRules Rules(double recovery = 0, double itemSurvival = 1, double sectionItemSurvival = 1,
        IReadOnlyList<LootEntry>? hound = null, IReadOnlyList<LootEntry>? reward = null, int wreckPieces = 1) =>
        new(new LossRules(recovery, recovery, 0.1, itemSurvival, sectionItemSurvival),
            new SalvageRules(3, new Dictionary<string, int>(), 0.3, reward ?? [], wreckPieces),
            new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>> { [Hound] = hound ?? [new LootEntry(new Salvage(SalvageKind.Item, Gun), 1)] }));

    private static ContractRecord Record(ContractEnding ending) =>
        new("c1", "Raid", "militia", "Militia", ending, ending == ContractEnding.Completed ? 9000 : 0, 1, 2, CalendarDate.First,
            ending == ContractEnding.Completed ? 1000 : 0);

    private static MissionOutcome Outcome(bool squadmateDestroyed = false, int kills = 0, int share = 50, bool mainDestroyed = false,
        double? mainHull = null, double squadmateHealth = 1) =>
        Outcome([..Enumerable.Repeat<Kill>(new CoreKill(Hound), kills)], share, squadmateDestroyed, mainDestroyed, mainHull, squadmateHealth);

    private static MissionOutcome Outcome(IReadOnlyList<Kill> kills, int share = 100, bool squadmateDestroyed = false, bool mainDestroyed = false,
        double? mainHull = null, double squadmateHealth = 1) =>
        new(1, mainDestroyed, [new SquadmateOutcome(2, squadmateDestroyed, squadmateDestroyed ? 0 : squadmateHealth, 1)], kills, share, mainHull);

    // An enemy Badger G-2 with a gun on each arm and an armour plate, destroyed with the given sections.
    private static VehicleKill Foe(string name = "Badger G-2", params SectionCondition[] sections) =>
        new(name, new VehicleWreck(Mech, new UnitLoadout([new WeaponFit(0, Gun), new WeaponFit(1, Gun)], [new ModuleFit(0, 0, Plate)], []), sections));

    private static Salvage Item(string id) => new(SalvageKind.Item, id);

    private static Salvage Piece(string chassis, string? variant = null) => new(SalvageKind.ChassisPiece, chassis, variant);

    // A Badger G-2 "Rivet": a cannon locked on its retyped mount 1, a gun on mount 0 and a plate that come off, and a trait.
    private static readonly Variant Rivet = new("badger-g2", "Badger G-2", "Rivet", Mech,
        new UnitLoadout([new WeaponFit(0, Gun), new WeaponFit(1, Cannon)], [new ModuleFit(0, 0, Plate)], []), [VariantAvailability.Market])
    {
        Changes = new ChassisChanges([new WeaponMountOverride(1, new EquipmentMountSpec(["Heavy"], ["Ballistic"]))], [],
            UnitLoadout.Empty with { Weapons = [new WeaponFit(1, Cannon)] },
            [new Trait("patchwork-frame", "Patchwork frame", "Bolted together from wrecks.", [new TraitEffect(TraitEffectKind.Speed, -5)])])
    };

    private static readonly Variant Scrapper = new("badger-g3", "Badger G-3", null, Mech, UnitLoadout.Empty, [VariantAvailability.Market]);

    private static readonly ChassisBuilds VariantBuilds = new(new VariantBook([Rivet, Scrapper]), Names);

    // A destroyed enemy unit of the variant.
    private static VehicleKill VariantFoe(Variant variant) => new(variant.Name, new VehicleWreck(Mech, variant.Loadout, [], variant.Id));

    [Test]
    public void Resolve_LosesATotaledMainUnit_KeepingItsSurvivingItems()
    {
        var company = Company.Found(Scenario);

        var debrief = Debriefing.Resolve(company, Record(ContractEnding.UnitLost), Outcome(), Rules(), Builds);

        company.Units.Should().NotContain(unit => unit.Id == 1);
        company.Stock.Count(Gun).Should().Be(1);
        company.Stock.Count(Plate).Should().Be(1);
        debrief.Units[0].Should().BeEquivalentTo(new { UnitId = 1, Fate = UnitFateKind.Lost, ItemsKept = new[] { Gun, Plate }, ItemsLost = Array.Empty<string>() });
        debrief.Units[1].Fate.Should().Be(UnitFateKind.Returned);
    }

    [Test]
    public void Resolve_TotalsAMainUnitDestroyedAfterTheMissionWasCompleted()
    {
        var company = Company.Found(Scenario);

        var debrief = Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(mainDestroyed: true), Rules(), Builds);

        company.Units.Should().NotContain(unit => unit.Id == 1);
        debrief.Should().BeEquivalentTo(new { Ending = ContractEnding.Completed, Pay = 9000, Bonus = 1000 });
        debrief.Units[0].Fate.Should().Be(UnitFateKind.Lost);
    }

    [Test]
    public void Resolve_RecoversATotaledSquadmateAsAWreckThatLostItsItems()
    {
        var company = Company.Found(Scenario);

        var debrief = Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(squadmateDestroyed: true), Rules(recovery: 1, itemSurvival: 0),
            Builds);

        company.Unit(2).Should().BeEquivalentTo(new { Wrecked = true, Condition = 0.1, Loadout = UnitLoadout.Empty });
        company.Stock.Count(Gun).Should().Be(0);
        debrief.Units[1].Should().BeEquivalentTo(new { UnitId = 2, Fate = UnitFateKind.Recovered, ItemsLost = new[] { Gun } });
    }

    [Test]
    public void Resolve_RecordsTheHullLeftOnTheUnitsThatCameBackAsTheirCondition()
    {
        var company = Company.Found(Scenario);

        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(mainHull: 0.42f, squadmateHealth: 0.7), Rules(), Builds);

        company.Units.Select(unit => unit.Condition).Should().Equal(0.42, 0.7, 1);
    }

    [Test]
    public void Resolve_KeepsTheConditionOfAMainUnitWhoseHullIsUnknown()
    {
        var company = Company.Found(Scenario);
        company.Unit(1).Condition = 0.55;

        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(), Rules(), Builds);

        company.Unit(1).Condition.Should().Be(0.55);
    }

    [Test]
    public void Resolve_RollsTheItemsOfDestroyedSectionsOnAUnitThatCameBack()
    {
        var company = Company.Found(Scenario);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0, [Gun], [0], [])]);

        var debrief = Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(), Rules(sectionItemSurvival: 0), Builds);

        company.Unit(1).Loadout.Weapons.Should().BeEmpty();
        company.Unit(1).Sections.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Destroyed = true, Items = Array.Empty<string>() });
        debrief.Units[0].Should().BeEquivalentTo(new { Fate = UnitFateKind.Returned, ItemsLost = new[] { Gun } });
    }

    [Test]
    public void Resolve_DropsALostSectionItemFromItsOwnMount_KeepingTheSameItemElsewhere()
    {
        var company = Company.Found(Scenario);
        company.Unit(1).Loadout = company.Unit(1).Loadout with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)] };
        company.RecordSections(1, [new SectionCondition("arm-right", 0, 0, [Gun], [1], [])]);

        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(), Rules(sectionItemSurvival: 0), Builds);

        company.Unit(1).Loadout.Weapons.Should().Equal(new WeaponFit(0, Gun));
    }

    [Test]
    public void Resolve_LosingEveryUnitLeavesTheOutfitRunning()
    {
        var company = new Company("broke", CalendarDate.First, [new UnitInstance(1, "Creaker", Mech, 1, UnitLoadout.Empty)], 2,
            new Stock([]), new Core.Economy.Ledger([]), new Timeline([]), null, new ChassisPieceStock([]), null);

        Debriefing.Resolve(company, Record(ContractEnding.UnitLost), new MissionOutcome(1, false, [], [], 0), Rules(), Builds);

        company.Units.Should().BeEmpty();
        company.HasEnded.Should().BeFalse();
    }

    [Test]
    public void Resolve_OffersTheKillsSalvageWithPicksByTheShare_OnlyOnCompletion()
    {
        var completed = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome(kills: 5, share: 40), Rules(), Builds);
        var failed = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Withdrawn), Outcome(kills: 5, share: 40), Rules(), Builds);

        completed.SalvagePool.Should().HaveCount(5).And.AllBeEquivalentTo(new Salvage(SalvageKind.Item, Gun));
        completed.Picks.Should().Be(2);
        completed.Closed.Should().BeFalse();
        failed.SalvagePool.Should().BeEmpty();
        failed.Picks.Should().Be(0);
    }

    [Test]
    public void Resolve_PoolsADestroyedEnemyVehiclesChassisPiecesAndItems()
    {
        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([Foe()]), Rules(wreckPieces: 2), Builds);

        debrief.SalvagePool.Should().Equal(Piece(Mech), Piece(Mech), Item(Gun), Item(Gun), Item(Plate));
        debrief.Picks.Should().Be(5);
        debrief.Kills.Should().Equal("Badger G-2");
    }

    [Test]
    public void Resolve_PoolsPiecesOfADestroyedEnemyVariantAsPiecesOfItsVariant()
    {
        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([VariantFoe(Rivet)]),
            Rules(itemSurvival: 0, wreckPieces: 2), VariantBuilds);

        debrief.SalvagePool.Should().Equal(Piece(Mech, Rivet.Id), Piece(Mech, Rivet.Id));
    }

    [Test]
    public void Resolve_LeavesOutTheItemsOnAnEnemyVehiclesDestroyedSections()
    {
        var foe = Foe(sections: [new SectionCondition("arm-right", 0, 0, [Gun], [1], []), new SectionCondition("arm-left", 0.5, 1, [Gun], [0], [])]);

        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([foe]), Rules(), Builds);

        debrief.SalvagePool.Should().Equal(Piece(Mech), Item(Gun), Item(Plate));
    }

    [Test]
    public void Resolve_LeavesOutOnlyTheWeaponOnAnEnemyVehiclesDestroyedArm()
    {
        var loadout = new UnitLoadout([new WeaponFit(0, Gun), new WeaponFit(1, Cannon)], [new ModuleFit(0, 0, Plate)], []);
        var foe = new VehicleKill("Badger G-2", new VehicleWreck(Mech, loadout,
            [new SectionCondition("arm-left", 0, 0, [Gun], [0], []), new SectionCondition("arm-right", 0.5, 1, [Cannon], [1], [])]));

        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([foe]), Rules(), Builds);

        debrief.SalvagePool.Should().Equal(Piece(Mech), Item(Cannon), Item(Plate));
    }

    [Test]
    public void Resolve_LeavesNoChassisPiecesOfAnEnemyVehicle_WithoutWreckPieces()
    {
        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([Foe()]), Rules(wreckPieces: 0), Builds);

        debrief.SalvagePool.Should().Equal(Item(Gun), Item(Gun), Item(Plate));
    }

    [Test]
    public void Resolve_RollsEachOfAnEnemyVehiclesItemsForSurvival()
    {
        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome([Foe()]), Rules(itemSurvival: 0), Builds);

        debrief.SalvagePool.Should().Equal(Piece(Mech));
    }

    [Test]
    public void Resolve_SalvagesAnEnemyVehicleOnlyFromItsWreck_NeverFromTheLootTableOfItsName()
    {
        var kills = new Kill[] { new VehicleKill(Hound, null), Foe(Hound), new CoreKill(Hound) };

        var debrief = Debriefing.Resolve(Company.Found(Scenario), Record(ContractEnding.Completed), Outcome(kills),
            Rules(hound: [new LootEntry(Item(Plate), 1)]), Builds);

        debrief.SalvagePool.Should().Equal(Piece(Mech), Item(Gun), Item(Gun), Item(Plate), Item(Plate));
        debrief.Kills.Should().Equal(Hound, Hound, Hound);
    }

    [Test]
    public void Resolve_HappensOncePerContract()
    {
        var company = Company.Found(Scenario);
        var first = Debriefing.Resolve(company, Record(ContractEnding.UnitLost), Outcome(), Rules(), Builds);

        var second = Debriefing.Resolve(company, Record(ContractEnding.UnitLost), Outcome(), Rules(), Builds);

        second.Should().BeSameAs(first);
        company.Stock.Count(Gun).Should().Be(1);
    }

    [Test]
    public void Close_ClaimsThePicksAndAssemblesAStrippedUnitFromEnoughChassisPieces()
    {
        var company = Company.Found(Scenario);
        var piece = new LootEntry(new Salvage(SalvageKind.ChassisPiece, Mech), 1);
        var rules = Rules(hound: [piece], reward: [piece]);
        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(kills: 4, share: 50), rules, Builds);

        var debrief = Debriefing.Close(company, [0, 3], rules.Salvage, Builds);

        var assembled = company.Units[^1];
        assembled.Should().BeEquivalentTo(new
            { Id = 4, Name = "Badger", Chassis = Mech, Variant = (string?)null, Condition = 0.3, Wrecked = true, Loadout = UnitLoadout.Empty });
        company.ChassisPieces.Count(new ChassisPiece(Mech)).Should().Be(0);
        debrief.Should().BeEquivalentTo(new { Closed = true, Claimed = new[] { 0, 3 }, Assembled = new[] { "#4 Badger" } });
    }

    [Test]
    public void Close_AssemblesABareBuildOfAVariantFromEnoughOfItsPieces()
    {
        var company = Company.Found(Scenario);
        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome([VariantFoe(Rivet)]), Rules(itemSurvival: 0, wreckPieces: 3), VariantBuilds);

        var debrief = Debriefing.Close(company, [0, 1, 2], Rules().Salvage, VariantBuilds);

        var assembled = company.Units[^1];
        assembled.Should().BeEquivalentTo(new
        {
            Id = 4, Name = "Badger G-2 \"Rivet\"", Chassis = Mech, Variant = Rivet.Id, Changes = Rivet.Changes, Condition = 0.3, Wrecked = true,
            Loadout = UnitLoadout.Empty with { Weapons = [new WeaponFit(1, Cannon)] }
        });
        company.ChassisPieces.Items.Should().BeEmpty();
        debrief.Assembled.Should().Equal("#4 Badger G-2 \"Rivet\"");
    }

    [Test]
    public void Close_KeepsPiecesOfDifferentVariantsAndPlainPiecesApart()
    {
        var company = Company.Found(Scenario);
        foreach (var piece in new[] { new ChassisPiece(Mech), new ChassisPiece(Mech, Rivet.Id), new ChassisPiece(Mech, Scrapper.Id) })
            company.ChassisPieces.Add(piece, 1);
        var plainFoe = new VehicleKill("Badger", new VehicleWreck(Mech, UnitLoadout.Empty, []));
        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome([VariantFoe(Rivet), VariantFoe(Scrapper), plainFoe]),
            Rules(itemSurvival: 0), VariantBuilds);

        var debrief = Debriefing.Close(company, [0, 1, 2], Rules().Salvage, VariantBuilds);

        debrief.Assembled.Should().BeEmpty();
        company.Units.Should().HaveCount(3);
        company.ChassisPieces.Items.Should().BeEquivalentTo(new[]
        {
            new ChassisPieceCount(new ChassisPiece(Mech), 2), new ChassisPieceCount(new ChassisPiece(Mech, Rivet.Id), 2),
            new ChassisPieceCount(new ChassisPiece(Mech, Scrapper.Id), 2)
        });
    }

    [Test]
    public void Close_RefusesMorePicksThanTheShareAllows()
    {
        var company = Company.Found(Scenario);
        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(kills: 4, share: 25), Rules(), Builds);

        var close = () => Debriefing.Close(company, [0, 1], Rules().Salvage, Builds);

        close.Should().Throw<InvalidOperationException>();
        company.Debrief!.Closed.Should().BeFalse();
    }

    [Test]
    public void Close_WithoutSalvageRules_ClosesWithoutPicks()
    {
        var company = Company.Found(Scenario);
        Debriefing.Resolve(company, Record(ContractEnding.Completed), Outcome(kills: 4), Rules(), Builds);

        Debriefing.Close(company, [], null, Builds).Closed.Should().BeTrue();
    }

    [TestCase(ContractEnding.Completed, false)]
    [TestCase(ContractEnding.UnitLost, true)]
    public void Preview_GivesTheUnitFatesTheResolveThenApplies_WithoutChangingTheCompany(ContractEnding ending, bool squadmateDestroyed)
    {
        var company = Company.Found(Scenario);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0, [Gun], [0], [])]);
        var rules = Rules(recovery: 0.5, itemSurvival: 0.5, sectionItemSurvival: 0.5);
        var outcome = Outcome(squadmateDestroyed, kills: 2, mainHull: 0.4);
        var before = JsonConvert.SerializeObject(CompanyDocument.From(company));

        var fates = Debriefing.Preview(company, Record(ending), outcome, rules.Losses);

        JsonConvert.SerializeObject(CompanyDocument.From(company)).Should().Be(before);
        fates.Should().BeEquivalentTo(Debriefing.Resolve(company, Record(ending), outcome, rules, Builds).Units, o => o.WithStrictOrdering());
    }
}
