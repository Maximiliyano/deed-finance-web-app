using Deed.Application.Capitals.Commands.ImportStatement;
using Deed.Application.Statements;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Capitals.Commands;

public sealed class ImportCapitalStatementCommandValidatorTests
{
    private readonly ImportCapitalStatementCommandValidator _validator = new();

    private static ImportCapitalStatementCommand Valid => new(1, [1, 2, 3], true, null, null, StatementBalanceMode.Leave, null);

    [Fact]
    public async Task Validate_ValidCommand_Passes()
    {
        var result = await _validator.TestValidateAsync(Valid);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public async Task Validate_NonPositiveCapital_Fails(int capitalId)
    {
        var result = await _validator.TestValidateAsync(Valid with { CapitalId = capitalId });
        result.ShouldHaveValidationErrorFor(c => c.CapitalId);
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

    [Fact]
    public async Task Validate_UnknownBalanceMode_Fails()
    {
        var result = await _validator.TestValidateAsync(Valid with { BalanceMode = (StatementBalanceMode)9 });
        result.ShouldHaveValidationErrorFor(c => c.BalanceMode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_NonPositiveCategoryIds_Fail(int id)
    {
        var result = await _validator.TestValidateAsync(Valid with { IncomeCategoryId = id, ExpenseCategoryId = id });
        result.ShouldHaveValidationErrorFor(c => c.IncomeCategoryId);
        result.ShouldHaveValidationErrorFor(c => c.ExpenseCategoryId);
    }
}
