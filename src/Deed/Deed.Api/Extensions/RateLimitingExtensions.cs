using System.Globalization;
using System.Threading.RateLimiting;
using Deed.Api.Middlewares;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Domain.Errors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Deed.Api.Extensions;

internal static class RateLimitingExtensions
{
    internal static IServiceCollection AddRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });

        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<RateLimitSettings>>((options, settings) =>
            {
                RateLimitSettings limits = settings.Value;

                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    ProxyKeyMiddleware.IsBankWebhook(context)
                        ? PerMinute("webhook", context, limits.WebhookPermitsPerMinute)
                        : PerMinute("api", context, limits.ApiPermitsPerMinute));

                options.AddPolicy(RateLimitPolicies.Bank, context => PerMinute(RateLimitPolicies.Bank, context, limits.BankPermitsPerMinute));

                options.AddPolicy(RateLimitPolicies.Auth, context => PerMinute(RateLimitPolicies.Auth, context, limits.AuthPermitsPerMinute));

                options.AddPolicy(RateLimitPolicies.Search, context => PerMinute(RateLimitPolicies.Search, context, limits.SearchPermitsPerMinute));

                options.OnRejected = async (context, _) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                    {
                        context.HttpContext.Response.Headers.RetryAfter =
                            ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                    }

                    await ResultExtensions
                        .ToProblemDetails([DomainErrors.General.TooManyRequests])
                        .ExecuteAsync(context.HttpContext);
                };
            });

        return services;
    }

    private static RateLimitPartition<string> PerMinute(
        string name,
        HttpContext context,
        int permits)
        => RateLimitPartition.GetFixedWindowLimiter(
            $"{name}:{ResolveKey(context)}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });

    private static string ResolveKey(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            string? id = context.User.FindFirst(AuthClaimTypes.Sub)?.Value;

            if (!string.IsNullOrEmpty(id))
            {
                return $"user:{id}";
            }
        }

        return $"ip:{ClientAddress.Resolve(context)}";
    }
}
