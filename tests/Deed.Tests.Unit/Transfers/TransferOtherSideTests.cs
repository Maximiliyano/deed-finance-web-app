using Deed.Application.Transfers;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.Transfers;

public sealed class TransferOtherSideTests
{
    private readonly Capital _source = new(1) { Name = "Source", Balance = 0m, Currency = CurrencyType.UAH };
    private readonly Capital _destination = new(2) { Name = "Destination", Balance = 0m, Currency = CurrencyType.UAH };

    [Fact]
    public void OtherSide_ForTheSourceCapital_ReturnsTheDestination()
    {
        // Arrange
        var transfer = NewTransfer();

        // Act
        var other = transfer.OtherSide(_source);

        // Assert
        other.Should().BeSameAs(_destination);
    }

    [Fact]
    public void OtherSide_ForTheDestinationCapital_ReturnsTheSource()
    {
        // Arrange
        var transfer = NewTransfer();

        // Act
        var other = transfer.OtherSide(_destination);

        // Assert
        other.Should().BeSameAs(_source);
    }

    private Transfer NewTransfer() => new()
    {
        Amount = 1m,
        DestinationAmount = 1m,
        SourceCapitalId = _source.Id,
        DestinationCapitalId = _destination.Id,
        SourceCapital = _source,
        DestinationCapital = _destination
    };
}
