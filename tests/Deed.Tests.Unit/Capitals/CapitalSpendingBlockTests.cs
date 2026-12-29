using Deed.Application.Capitals;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentAssertions;

namespace Deed.Tests.Unit.Capitals;

public sealed class CapitalSpendingBlockTests
{
    [Fact]
    public void GetSpendingBlock_ForAnOrdinaryCapital_ReturnsNull()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Main", Balance = 0m, Currency = CurrencyType.UAH };

        // Act
        var block = capital.GetSpendingBlock();

        // Assert
        block.Should().BeNull();
    }

    [Fact]
    public void GetSpendingBlock_ForAManagedCapital_ReturnsManaged()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Bank", Balance = 0m, Currency = CurrencyType.UAH, IsManaged = true, OnlyForSavings = true };

        // Act
        var block = capital.GetSpendingBlock();

        // Assert
        block.Should().Be(DomainErrors.Capital.Managed);
    }

    [Fact]
    public void GetSpendingBlock_ForASavingsOnlyCapital_ReturnsForSavingsOnly()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Savings", Balance = 0m, Currency = CurrencyType.UAH, OnlyForSavings = true };

        // Act
        var block = capital.GetSpendingBlock();

        // Assert
        block.Should().Be(DomainErrors.Capital.ForSavingsOnly);
    }
}
