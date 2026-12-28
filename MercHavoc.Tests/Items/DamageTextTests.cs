using System;
using FluentAssertions;
using MercHavoc.Core.Items;

namespace MercHavoc.Tests.Items;

public class DamageTextTests
{
    [TestCase("28", 1.25, "35")]
    [TestCase("4", 0.8, "3.2")]
    [TestCase("150/s", 0.65, "97.5/s")]
    [TestCase("36 [12 x 3]", 0.65, "23.4 [12 x 1.95]")]
    [TestCase("40 [8*5]", 1.5, "60 [8*7.5]")]
    [TestCase("280 [8 * 35]", 0.5, "140 [8 * 17.5]")]
    [TestCase("7.5", 2, "15")]
    public void Scale_ScalesEveryPart_AndKeepsTheForm(string text, double factor, string scaled) =>
        DamageText.Scale(text, damage => damage * factor).Should().Be(scaled);

    [Test, SetCulture("de-DE")]
    public void Scale_ReadsAndWritesADecimalPoint_WhateverTheCulture() =>
        DamageText.Scale("7.5 [3*2.5]", damage => damage * 0.5).Should().Be("3.75 [3*1.25]");

    [Test]
    public void Scale_AddsUpWhatEachPartDeals() =>
        DamageText.Scale("360 [24*15]", damage => Math.Round(damage * 1.1, MidpointRounding.AwayFromZero)).Should().Be("408 [24*17]");

    [TestCase("")]
    [TestCase(null)]
    [TestCase("high")]
    [TestCase("25 - 80")]
    [TestCase("40 [8*5")]
    [TestCase("41 [8*5]")]
    [TestCase("40 [8*5] + 10")]
    [TestCase("150/min")]
    public void Scale_ReturnsNull_ForATextItCannotRead(string? text) =>
        DamageText.Scale(text, damage => damage * 2).Should().BeNull();
}
