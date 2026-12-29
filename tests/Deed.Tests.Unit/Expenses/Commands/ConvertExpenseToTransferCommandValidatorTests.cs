using Deed.Application.Expenses.Commands.ConvertToTransfer;
using FluentAssertions;
using FluentValidation.Results;

namespace Deed.Tests.Unit.Expenses.Commands;

public sealed class ConvertExpenseToTransferCommandValidatorTests
{
    private readonly ConvertExpenseToTransferCommandValidator _validator = new();

    [Theory]
    [InlineData(null)]
    [InlineData(10.5)]
    public void Validate_ValidCommand_Passes(double? otherAmount)
    {
        // Arrange
        var command = new ConvertExpenseToTransferCommand(1, 2, otherAmount is null ? null : (decimal)otherAmount, false);

        // Act
        ValidationResult result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 2, null)]
    [InlineData(1, 0, null)]
    [InlineData(1, 2, 0.0)]
    [InlineData(1, 2, -5.0)]
    public void Validate_InvalidCommand_Fails(
        int id,
        int capitalId,
        double? otherAmount)
    {
        // Arrange
        var command = new ConvertExpenseToTransferCommand(id, capitalId, otherAmount is null ? null : (decimal)otherAmount, false);

        // Act
        ValidationResult result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }
}
