using System.Globalization;
using FluentAssertions;
using MercHavoc.Core.Traits;

namespace MercHavoc.Tests.Traits;

public class StatRoundingTests
{
    [TestCase(0.88000001, 0.88)]
    [TestCase(0.8800001, 0.88)]
    [TestCase(4.5000005, 4.5)]
    [TestCase(0.945, 0.945)]
    [TestCase(80.00001, 80)]
    [TestCase(-0.1500001, -0.15)]
    [TestCase(0.123456, 0.12346)]
    [TestCase(1234.56, 1234.6)]
    [TestCase(12, 12)]
    [TestCase(150, 150)]
    [TestCase(0, 0)]
    public void Round_KeepsFiveSignificantDigits(double value, double expected) =>
        StatRounding.Round(value).Should().Be(expected);

    [Test]
    public void Round_OfASingle_PrintsTheCleanNumber() =>
        ((float)StatRounding.Round(0.88000001f)).ToString(CultureInfo.InvariantCulture).Should().Be("0.88");

    [TestCase(double.NaN)]
    [TestCase(double.PositiveInfinity)]
    public void Round_LeavesNonFiniteValuesAlone(double value) =>
        StatRounding.Round(value).Should().Be(value);
}
