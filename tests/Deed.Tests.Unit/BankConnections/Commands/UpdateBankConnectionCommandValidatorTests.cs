using Deed.Application.BankConnections.Commands.UpdateBankConnection;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class UpdateBankConnectionCommandValidatorTests
{
    private readonly UpdateBankConnectionCommandValidator _validator = new();

    [Fact]
    public void Validate_AutoImportWithCapitalAndNoCategories_PassesValidation()
    {
        // Arrange
        var command = new UpdateBankConnectionCommand(1, "Card", 5, true, null, null);

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_AutoImportWithoutCapital_FailsValidation()
    {
        // Arrange
        var command = new UpdateBankConnectionCommand(1, "Card", null, true, null, null);

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.CapitalId);
    }
}
