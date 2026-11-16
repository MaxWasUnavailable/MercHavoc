using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Contracts;

public class EmployerStandingTests
{
    private static ContractRecord Record(string employerId, string employerName) =>
        new("c-0", "Old job", employerId, employerName, ContractEnding.Completed, 1000, 2, 1, CalendarDate.First);

    [Test]
    public void Of_NamesEachEmployerFromTheBookAndOrdersByName()
    {
        var standing = new Dictionary<string, int> { ["militia"] = 3, ["industrial"] = -2, ["gone"] = 1 };
        var book = new ContractBook(7, [ContractFixtures.Contract()], null, standing, [Record("industrial", "HIVE Industrial")]);

        EmployerStanding.Of(book).Should().Equal(
            new EmployerStanding("gone", "gone", 1),
            new EmployerStanding("industrial", "HIVE Industrial", -2),
            new EmployerStanding("militia", "Planetary Militia", 3));
    }

    [Test]
    public void Of_AnEmptyBook_IsEmpty() =>
        EmployerStanding.Of(ContractBook.New(7)).Should().BeEmpty();
}
