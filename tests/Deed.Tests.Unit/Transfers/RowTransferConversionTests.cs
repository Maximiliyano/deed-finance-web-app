using Deed.Application.Transfers;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentAssertions;

namespace Deed.Tests.Unit.Transfers;

public sealed class RowTransferConversionTests
{
    private readonly Capital _row = new(1) { Name = "Row", Balance = 800m, Currency = CurrencyType.UAH };
    private readonly Capital _other = new(2) { Name = "Other", Balance = 500m, Currency = CurrencyType.UAH };

    [Fact]
    public void Apply_ExpenseRecalculating_OnlyTheOtherCapitalReceivesTheMoney()
    {
        // Arrange
        // Act
        var result = RowTransferConversion.Apply(_row, _other, 200m, null, true, false, "mono:1");

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SourceCapitalId.Should().Be(1);
        result.Value.DestinationCapitalId.Should().Be(2);
        result.Value.Amount.Should().Be(200m);
        result.Value.DestinationAmount.Should().Be(200m);
        result.Value.BankExternalId.Should().Be("mono:1");
        _row.Balance.Should().Be(800m);
        _other.Balance.Should().Be(700m);
    }

    [Fact]
    public void Apply_IncomeRecalculating_TheOtherCapitalIsTheSourceAndLosesTheMoney()
    {
        // Arrange
        // Act
        var result = RowTransferConversion.Apply(_row, _other, 300m, null, false, false, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.SourceCapitalId.Should().Be(2);
        result.Value.DestinationCapitalId.Should().Be(1);
        result.Value.Amount.Should().Be(300m);
        result.Value.DestinationAmount.Should().Be(300m);
        _row.Balance.Should().Be(800m);
        _other.Balance.Should().Be(200m);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_KeepingBalances_TouchesNoBalance(bool rowIsSource)
    {
        // Arrange
        // Act
        var result = RowTransferConversion.Apply(_row, _other, 200m, null, rowIsSource, true, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _row.Balance.Should().Be(800m);
        _other.Balance.Should().Be(500m);
    }

    [Fact]
    public void Apply_OtherCurrencyWithoutAnAmount_Fails()
    {
        // Arrange
        _other.Currency = CurrencyType.USD;

        // Act
        var result = RowTransferConversion.Apply(_row, _other, 400m, null, true, false, null);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.OtherAmountRequired.Code);
        _other.Balance.Should().Be(500m);
    }

    [Fact]
    public void Apply_OtherCurrencyWithAnAmount_UsesItAsTheOtherSide()
    {
        // Arrange
        _other.Currency = CurrencyType.USD;

        // Act
        var result = RowTransferConversion.Apply(_row, _other, 400m, 10m, true, false, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(400m);
        result.Value.DestinationAmount.Should().Be(10m);
        _other.Balance.Should().Be(510m);
    }

    [Fact]
    public void Apply_ManagedOtherCapitalWhileRecalculating_Fails()
    {
        // Arrange
        _other.IsManaged = true;

        // Act
        var result = RowTransferConversion.Apply(_row, _other, 200m, null, true, false, null);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Capital.Managed.Code);
        _other.Balance.Should().Be(500m);
    }

    [Fact]
    public void Apply_ManagedOtherCapitalWhileKeepingBalances_Succeeds()
    {
        // Arrange
        _other.IsManaged = true;

        // Act
        var result = RowTransferConversion.Apply(_row, _other, 200m, null, true, true, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _other.Balance.Should().Be(500m);
    }

    [Fact]
    public void Apply_SavingsOnlySource_Fails()
    {
        // Arrange
        _other.OnlyForSavings = true;

        // Act
        var result = RowTransferConversion.Apply(_row, _other, 200m, null, false, false, null);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Capital.ForSavingsOnly.Code);
        _other.Balance.Should().Be(500m);
    }

    [Fact]
    public void Apply_SameCapital_Fails()
    {
        // Arrange
        // Act
        var result = RowTransferConversion.Apply(_row, _row, 200m, null, true, false, null);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _row.Balance.Should().Be(800m);
    }
}
