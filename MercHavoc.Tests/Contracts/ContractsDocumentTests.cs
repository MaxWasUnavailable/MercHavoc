using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class ContractsDocumentTests
{
    [Test]
    public void RoundTrip_KeepsBoardAcceptedStandingAndHistory()
    {
        var accepted = ContractFixtures.Contract(600);
        var book = new ContractBook(-5, [ContractFixtures.Contract() with { Id = "c-2" }], accepted,
            new Dictionary<string, int> { ["militia"] = 4 },
            [new ContractRecord("c-0", "Town sweep", "militia", "Planetary Militia", ContractEnding.UnitLost, 0, -2, 2, new CalendarDate(3))]);

        var json = JsonConvert.SerializeObject(ContractsDocument.From(book));
        var read = ContractsDocument.Read(json);

        read.Failure.Should().Be(ContractsReadFailure.None);
        read.Book.Should().BeEquivalentTo(book);
        json.Should().Contain("\"UnitLost\"");
    }

    [Test]
    public void Read_ReportsMissingAndUnsupportedDocuments()
    {
        ContractsDocument.Read(null).Failure.Should().Be(ContractsReadFailure.Missing);
        ContractsDocument.Read("""{ "SchemaVersion": 99 }""").Failure.Should().Be(ContractsReadFailure.UnsupportedVersion);
        ContractsDocument.Read("[]").Failure.Should().Be(ContractsReadFailure.Malformed);
    }
}
