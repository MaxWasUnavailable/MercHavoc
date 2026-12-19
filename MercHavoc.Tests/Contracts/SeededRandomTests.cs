using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class SeededRandomTests
{
    [Test]
    public void Copy_GivesTheNextValuesApartFromTheOriginal()
    {
        var random = new SeededRandom(42);
        random.NextULong();

        var copy = random.Copy();
        var fromCopy = Enumerable.Range(0, 3).Select(_ => copy.NextULong()).ToList();

        Enumerable.Range(0, 3).Select(_ => random.NextULong()).Should().Equal(fromCopy);
    }
}
