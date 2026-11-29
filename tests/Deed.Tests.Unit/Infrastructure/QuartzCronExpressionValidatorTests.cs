using Deed.Infrastructure.Services;
using FluentAssertions;

namespace Deed.Tests.Unit.Infrastructure;

public sealed class QuartzCronExpressionValidatorTests
{
    private readonly QuartzCronExpressionValidator _validator = new();

    [Theory]
    [InlineData("0 0 9 * * ?")]
    [InlineData("0 0 9 1 * ?")]
    [InlineData("0 0 9 ? * MON")]
    [InlineData("0 30 18 ? * FRI")]
    [InlineData("0 0 8,20 * * ?")]
    [InlineData("0 0 0/6 * * ?")]
    public void IsValid_ReasonableSchedule_ReturnsTrue(string cron)
        => _validator.IsValid(cron).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a cron")]
    [InlineData("0 0 9 * *")]
    [InlineData("0 0 25 * * ?")]
    public void IsValid_MalformedExpression_ReturnsFalse(string? cron)
        => _validator.IsValid(cron).Should().BeFalse();

    [Theory]
    [InlineData("0 * * * * ?")]
    [InlineData("0 0/15 * * * ?")]
    [InlineData("0 0,30 * * * ?")]
    public void IsValid_FiresMoreOftenThanOnceAnHour_ReturnsFalse(string cron)
        => _validator.IsValid(cron).Should().BeFalse();
}
