using System;
using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Outfits;

public class CompanyAssemblyTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Cannon = "cannon-guid";

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000, [new UnitSpec("Creaker", Mech, 1, [], [])], []);

    private static readonly SalvageRules Rules = new(3, new Dictionary<string, int>(), 0.3, [], 1);

    // A Badger G-2 "Rivet": a cannon locked on its retyped mount 1, a gun that comes off, and a trait.
    private static readonly Variant Rivet = new("badger-g2", "Badger G-2", "Rivet", Mech,
        new UnitLoadout([new WeaponFit(0, Gun), new WeaponFit(1, Cannon)], [], []), [VariantAvailability.Market])
    {
        Changes = new ChassisChanges([new WeaponMountOverride(1, new EquipmentMountSpec(["Heavy"], ["Ballistic"]))], [],
            UnitLoadout.Empty with { Weapons = [new WeaponFit(1, Cannon)] },
            [new Trait("patchwork-frame", "Patchwork frame", "Bolted together from wrecks.", [new TraitEffect(TraitEffectKind.Speed, -5)])])
    };

    private static readonly ChassisBuilds Builds = new(new VariantBook([Rivet]), id => id == Mech ? "Badger" : id);

    private static Company WithPieces(params ChassisPieceCount[] pieces)
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        foreach (var entry in pieces)
            company.ChassisPieces.Add(entry.Piece, entry.Count);
        return company;
    }

    [Test]
    public void Assemble_UsesOneFullSetForAStrippedUnitOfThePlainChassis()
    {
        var company = WithPieces(new ChassisPieceCount(new ChassisPiece(Mech), 7));

        var outcome = company.Assemble(new ChassisPiece(Mech), Rules, Builds);

        outcome.Succeeded.Should().BeTrue();
        outcome.Unit.Should().BeEquivalentTo(new
            { Id = 2, Name = "Badger", Chassis = Mech, Variant = (string?)null, Condition = 0.3, Wrecked = true, Loadout = UnitLoadout.Empty });
        company.Units.Should().HaveCount(2);
        company.ChassisPieces.Count(new ChassisPiece(Mech)).Should().Be(4);
    }

    [Test]
    public void Assemble_BuildsABareBuildOfAVariantFromItsPieces_LeavingPlainPiecesAlone()
    {
        var company = WithPieces(new ChassisPieceCount(new ChassisPiece(Mech, Rivet.Id), 3), new ChassisPieceCount(new ChassisPiece(Mech), 2));

        var outcome = company.Assemble(new ChassisPiece(Mech, "BADGER-G2"), Rules, Builds);

        outcome.Unit.Should().BeEquivalentTo(new
        {
            Id = 2, Name = "Badger G-2 \"Rivet\"", Chassis = Mech, Variant = Rivet.Id, Changes = Rivet.Changes, Condition = 0.3, Wrecked = true,
            Loadout = UnitLoadout.Empty with { Weapons = [new WeaponFit(1, Cannon)] }
        });
        company.ChassisPieces.Items.Should().Equal(new ChassisPieceCount(new ChassisPiece(Mech), 2));
    }

    [Test]
    public void Assemble_RefusesAnIncompleteSet_ChangingNothing()
    {
        var company = WithPieces(new ChassisPieceCount(new ChassisPiece(Mech), 2), new ChassisPieceCount(new ChassisPiece(Mech, Rivet.Id), 3));

        var outcome = company.Assemble(new ChassisPiece(Mech), Rules, Builds);

        outcome.Should().BeEquivalentTo(new { Succeeded = false, Unit = (UnitInstance?)null, InStock = 2, Needed = 3 });
        company.Units.Should().HaveCount(1);
        company.ChassisPieces.Count(new ChassisPiece(Mech)).Should().Be(2);
    }

    [Test]
    public void Assemble_InAnEndedOutfit_Throws()
    {
        var company = WithPieces(new ChassisPieceCount(new ChassisPiece(Mech), 3));
        company.Retire();

        company.Invoking(c => c.Assemble(new ChassisPiece(Mech), Rules, Builds)).Should().Throw<InvalidOperationException>();
    }
}
