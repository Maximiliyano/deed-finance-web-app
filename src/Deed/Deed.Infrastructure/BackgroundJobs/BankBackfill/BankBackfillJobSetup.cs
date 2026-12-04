using Microsoft.Extensions.Options;
using Quartz;

namespace Deed.Infrastructure.BackgroundJobs.BankBackfill;

public sealed class BankBackfillJobSetup : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
    {
        options.AddJob<BankBackfillJob>(jobBuilder => jobBuilder
            .WithIdentity(JobKey.Create(nameof(BankBackfillJob)))
            .StoreDurably());
    }
}
