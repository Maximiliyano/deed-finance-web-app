using Deed.Application.TransferRequests.Commands.Create;
using FluentAssertions;

namespace Deed.Tests.Unit.TransferRequests;

public sealed class CreateTransferRequestCommandValidatorTests
{
    private readonly CreateTransferRequestCommandValidator _validator = new();

    [Fact]
    public void Validate_ValidCommand_Passes()
    {
        // Arrange
        var command = new CreateTransferRequestCommand("auth0|1", 5, 10.5m, "Dinner");

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("", 5, 10, false)]
    [InlineData("auth0|1", 0, 10, false)]
    [InlineData("auth0|1", 5, 0, false)]
    [InlineData("auth0|1", 5, -1, false)]
    public void Validate_InvalidCommand_Fails(
        string recipient,
        int capitalId,
        decimal amount,
        bool expected)
    {
        // Arrange
        var command = new CreateTransferRequestCommand(recipient, capitalId, amount, null);

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().Be(expected);
    }

    [Fact]
    public void Validate_TooLongNote_Fails()
    {
        // Arrange
        var command = new CreateTransferRequestCommand("auth0|1", 5, 10m, new string('n', CreateTransferRequestCommandValidator.MaxNoteLength + 1));

        // Act
        var result = _validator.Validate(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }
}
