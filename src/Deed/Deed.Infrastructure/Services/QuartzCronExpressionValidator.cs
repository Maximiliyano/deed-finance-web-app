using Deed.Application.Abstractions.Services;
using Quartz;

namespace Deed.Infrastructure.Services;

internal sealed class QuartzCronExpressionValidator : ICronExpressionValidator
{
    private const int FiresChecked = 6;
    private static readonly TimeSpan MinimumGap = TimeSpan.FromHours(1);

    public bool IsValid(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression) || !CronExpression.IsValidExpression(expression))
        {
            return false;
        }

        var cron = new CronExpression(expression) { TimeZone = TimeZoneInfo.Utc };
        var previous = cron.GetTimeAfter(DateTimeOffset.UtcNow);

        for (var i = 1; i < FiresChecked && previous is not null; i++)
        {
            var next = cron.GetTimeAfter(previous.Value);

            if (next is null)
            {
                break;
            }

            if (next.Value - previous.Value < MinimumGap)
            {
                return false;
            }

            previous = next;
        }

        return previous is not null;
    }
}
