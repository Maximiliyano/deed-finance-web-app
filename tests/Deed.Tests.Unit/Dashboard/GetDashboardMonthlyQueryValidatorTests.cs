using Deed.Application.Dashboard.Queries.GetMonthly;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Dashboard;

public sealed class GetDashboardMonthlyQueryValidatorTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly GetDashboardMonthlyQueryValidator _validator = new();

    [Fact]
    public void Validate_PassesValidation_ForAYear()
    {
        // Arrange
        // Act
        var result = _validator.TestValidate(new GetDashboardMonthlyQuery(Start, Start.AddYears(1), "UAH"));

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_FailsValidation_WhenPeriodEndIsNotAfterPeriodStart()
    {
        // Arrange
        // Act
        var result = _validator.TestValidate(new GetDashboardMonthlyQuery(Start, Start));

        // Assert
        result.ShouldHaveValidationErrorFor(q => q.PeriodEnd);
    }

    [Fact]
    public void Validate_FailsValidation_WhenThePeriodIsLongerThanAboutAYear()
    {
        // Arrange
        // Act
        var result = _validator.TestValidate(new GetDashboardMonthlyQuery(Start, Start.AddDays(401)));

        // Assert
        result.ShouldHaveValidationErrorFor(q => q.PeriodEnd);
    }

    [Fact]
    public void Validate_FailsValidation_ForInvalidCurrency()
    {
        // Arrange
        // Act
        var result = _validator.TestValidate(new GetDashboardMonthlyQuery(Start, Start.AddYears(1), "None"));

        // Assert
        result.ShouldHaveValidationErrorFor(q => q.Currency);
    }
}
