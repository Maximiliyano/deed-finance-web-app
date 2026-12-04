using Deed.Application.Debts.Commands.Create;
using Deed.Domain.Enums;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Debts.Commands;

public sealed class CreateDebtCommandValidatorTests
{
    private readonly CreateDebtCommandValidator _validator = new();

    private static CreateDebtCommand ValidCommand => new(
        "Laptop", 1500m, nameof(CurrencyType.USD),
        "John", "Me", DateTimeOffset.UtcNow,
        null, null, null);

    [Theory]
    [InlineData(null)]
    [InlineData("Borrowed")]
    [InlineData("Lent")]
    public async Task Validate_ValidCommandWithKnownDirection_PassesValidation(string? direction)
    {
        // Arrange
        var command = ValidCommand with { Direction = direction };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_UnknownDirection_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { Direction = "Gifted" };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Direction);
    }

    [Fact]
    public async Task Validate_EmptyRequiredTexts_FailsEachProperty()
    {
        // Arrange
        var command = ValidCommand with { Item = "", Source = "", Recipient = "" };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Item);
        result.ShouldHaveValidationErrorFor(c => c.Source);
        result.ShouldHaveValidationErrorFor(c => c.Recipient);
    }

    [Fact]
    public async Task Validate_TextsAboveMaxLength_FailsEachProperty()
    {
        // Arrange
        var command = ValidCommand with
        {
            Item = new string('a', 65),
            Source = new string('a', 129),
            Recipient = new string('a', 129),
            Note = new string('a', 513)
        };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Item);
        result.ShouldHaveValidationErrorFor(c => c.Source);
        result.ShouldHaveValidationErrorFor(c => c.Recipient);
        result.ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Fact]
    public async Task Validate_TextsAtMaxLength_PassesValidation()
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
        result.ShouldHaveValidationErrorFor(amount > 0 ? nameof(CreateDebtCommand.Currency) : nameof(CreateDebtCommand.Amount));
    }
}
