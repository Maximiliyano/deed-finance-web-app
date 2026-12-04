using Deed.Application.Debts.Commands.Update;
using Deed.Domain.Enums;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Debts.Commands;

public sealed class UpdateDebtCommandValidatorTests
{
    private readonly UpdateDebtCommandValidator _validator = new();

    private static UpdateDebtCommand ValidCommand => new(
        1, "Laptop", 1500m, nameof(CurrencyType.USD),
        "John", "Me", DateTimeOffset.UtcNow,
        null, null, false, null);

    [Fact]
    public async Task Validate_ValidCommandAtMaxLengths_PassesValidation()
    {
        // Arrange
        var command = ValidCommand with
        {
            Item = new string('a', 64),
            Source = new string('a', 128),
            Recipient = new string('a', 128),
            Note = new string('a', 512)
        };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_EmptyOrTooLongTexts_FailsEachProperty()
    {
        // Arrange
        var empty = ValidCommand with { Item = "", Source = "", Recipient = "" };
        var tooLong = ValidCommand with
        {
            Item = new string('a', 65),
            Source = new string('a', 129),
            Recipient = new string('a', 129),
            Note = new string('a', 513)
        };

        // Act
        var emptyResult = await _validator.TestValidateAsync(empty);
        var longResult = await _validator.TestValidateAsync(tooLong);

        // Assert
        emptyResult.ShouldHaveValidationErrorFor(c => c.Item);
        emptyResult.ShouldHaveValidationErrorFor(c => c.Source);
        emptyResult.ShouldHaveValidationErrorFor(c => c.Recipient);
        longResult.ShouldHaveValidationErrorFor(c => c.Item);
        longResult.ShouldHaveValidationErrorFor(c => c.Source);
        longResult.ShouldHaveValidationErrorFor(c => c.Recipient);
        longResult.ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Theory]
    [InlineData(0, "USD")]
    [InlineData(-1, "USD")]
    [InlineData(10, "None")]
    public async Task Validate_NonPositiveAmountOrNoCurrency_FailsValidation(
        decimal amount,
        string currency)
    {
        // Arrange
        var command = ValidCommand with { Amount = amount, Currency = currency };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(amount > 0 ? nameof(UpdateDebtCommand.Currency) : nameof(UpdateDebtCommand.Amount));
    }
}
