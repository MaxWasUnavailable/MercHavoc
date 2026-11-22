using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class DamageShadesTests
{
    [TestCase(1.0, DamageShade.Healthy)]
    [TestCase(0.85, DamageShade.Healthy)]
    [TestCase(0.849, DamageShade.LightlyDamaged)]
    [TestCase(0.65, DamageShade.LightlyDamaged)]
    [TestCase(0.649, DamageShade.Damaged)]
    [TestCase(0.55, DamageShade.Damaged)]
    [TestCase(0.40, DamageShade.Damaged)]
    [TestCase(0.399, DamageShade.HeavilyDamaged)]
    [TestCase(0.20, DamageShade.HeavilyDamaged)]
    [TestCase(0.199, DamageShade.Critical)]
    [TestCase(0.004, DamageShade.Critical)]
    [TestCase(0.0, DamageShade.Destroyed)]
    public void Of_GradesTheStructureLeft(double structure, DamageShade shade)
    {
        DamageShades.Of(structure).Should().Be(shade);
    }

    [Test]
    public void Of_FollowsTheShownPercentageOfAFractionStoredJustBelowIt()
    {
        DamageShades.Of(0.65 - 1e-12).Should().Be(DamageShade.LightlyDamaged, "it reads 65%");
    }

    [Test]
    public void Color_IsDistinctForEachShade()
    {
        var shades = Enum.GetValues(typeof(DamageShade)).Cast<DamageShade>().ToList();

        shades.Select(DamageShades.Color).Should().OnlyHaveUniqueItems();
    }
}
