using Deed.Application.UtilityBills.Commands.Pay;
using Deed.Domain.Providers;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.UtilityBills.Commands;

public sealed class PayUtilityBillCommandValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly IDateTimeProvider _provider = Substitute.For<IDateTimeProvider>();
    private readonly PayUtilityBillCommandValidator _validator;

    public PayUtilityBillCommandValidatorTests()
    {
        _provider.UtcNow.Returns(Now);
        _validator = new PayUtilityBillCommandValidator(_provider);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-40)]
    public async Task Validate_PaymentDateNowOrPast_PassesValidation(int daysFromNow)
    {
        // Arrange
        var command = new PayUtilityBillCommand(1, 100m, Now.AddDays(daysFromNow));

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_PaymentDateInFuture_FailsValidation()
    {
        // Arrange
        var command = new PayUtilityBillCommand(1, 100m, Now.AddMinutes(1));

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_ZeroIdOrNonPositiveAmount_FailsValidation()
    {
        // Arrange
        var zeroId = new PayUtilityBillCommand(0, 100m, null);
        var zeroAmount = new PayUtilityBillCommand(1, 0m, null);
        var negativeAmount = new PayUtilityBillCommand(1, -5m, null);

        // Act
        var idResult = await _validator.TestValidateAsync(zeroId);
        var zeroResult = await _validator.TestValidateAsync(zeroAmount);
        var negativeResult = await _validator.TestValidateAsync(negativeAmount);

        // Assert
        idResult.ShouldHaveValidationErrorFor(c => c.Id);
        zeroResult.ShouldHaveValidationErrorFor(c => c.Amount);
        negativeResult.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public async Task Validate_MeteredReadingsWithoutAmount_PassesValidation()
    {
        // Arrange
        var command = new PayUtilityBillCommand(1, 0m, null, 6693m, 6692m);

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000_000_000)]
    public async Task Validate_MeterReadingOutOfRange_FailsValidation(long reading)
    {
        // Arrange
        var command = new PayUtilityBillCommand(1, 0m, null, reading);

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.MeterReading);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_000_000_000_000)]
    public async Task Validate_PreviousMeterReadingOutOfRange_FailsValidation(long previous)
    {
        // Arrange
        var command = new PayUtilityBillCommand(1, 0m, null, 6693m, previous);

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.PreviousMeterReading);
    }
}
