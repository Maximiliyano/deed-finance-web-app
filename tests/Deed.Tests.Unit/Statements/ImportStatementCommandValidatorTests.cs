using Deed.Application.Statements;
using Deed.Application.Statements.Commands.Import;
using FluentAssertions;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Statements;

public sealed class ImportStatementCommandValidatorTests
{
    private readonly ImportStatementCommandValidator _validator = new();

    private static ImportStatementCommand Valid => new([1, 2, 3], true, [], null, null, null);

    [Fact]
    public async Task Validate_ValidCommandWithBothKindsOfTargets_Passes()
    {
        var command = Valid with
        {
            Targets =
            [
                new StatementCardTarget("*1", 5, null, StatementBalanceMode.Apply),
                new StatementCardTarget("*2", null, "New card", StatementBalanceMode.SetClosing)
            ]
        };

        var result = await _validator.TestValidateAsync(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_EmptyFile_Fails()
    {
        var result = await _validator.TestValidateAsync(Valid with { Content = [] });
        result.ShouldHaveValidationErrorFor(c => c.Content);
    }

    [Fact]
    public async Task Validate_FileOverTheLimit_Fails()
    {
        var result = await _validator.TestValidateAsync(Valid with { Content = new byte[StatementLimits.MaxFileBytes + 1] });
        result.ShouldHaveValidationErrorFor(c => c.Content.Length);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(5, "Both")]
    [InlineData(0, null)]
    [InlineData(null, "   ")]
    public async Task Validate_TargetThatIsNotExactlyOneOfExistingOrNew_Fails(
        int? capitalId,
        string? name)
    {
        var command = Valid with { Targets = [new StatementCardTarget("*1", capitalId, name, StatementBalanceMode.Leave)] };

        var result = await _validator.TestValidateAsync(command);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_SameCardTwice_Fails()
    {
        var command = Valid with
        {
            Targets =
            [
                new StatementCardTarget("*1", 5, null, StatementBalanceMode.Leave),
                new StatementCardTarget(" *1 ", null, "Other", StatementBalanceMode.Leave)
            ]
        };

        var result = await _validator.TestValidateAsync(command);

        result.ShouldHaveValidationErrorFor(c => c.Targets);
    }

    [Fact]
    public async Task Validate_TooLongNewName_Fails()
    {
        var command = Valid with { Targets = [new StatementCardTarget("*1", null, new string('a', 300), StatementBalanceMode.Leave)] };

        var result = await _validator.TestValidateAsync(command);

        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_UnknownBalanceMode_Fails()
    {
        var command = Valid with { Targets = [new StatementCardTarget("*1", 5, null, (StatementBalanceMode)9)] };

        var result = await _validator.TestValidateAsync(command);

        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_NonPositiveDefaultCategories_Fail(int id)
    {
        var result = await _validator.TestValidateAsync(Valid with { IncomeCategoryId = id, ExpenseCategoryId = id });
        result.ShouldHaveValidationErrorFor(c => c.IncomeCategoryId);
        result.ShouldHaveValidationErrorFor(c => c.ExpenseCategoryId);
    }
}
