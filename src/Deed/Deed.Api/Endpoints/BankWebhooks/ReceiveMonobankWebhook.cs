using System.Text.Json;
using Deed.Api.Extensions;
using Deed.Application.BankConnections.Commands.ReceiveMonobankWebhook;
using MediatR;
using Microsoft.AspNetCore.Http.Metadata;

namespace Deed.Api.Endpoints.BankWebhooks;

internal sealed class ReceiveMonobankWebhook : IEndpoint
{
    internal const string Route = "api/bank-webhooks/monobank";

    private const long MaxBodyBytes = 16 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(Route, () => Results.Ok())
            .AllowAnonymous()
            .WithTags(nameof(BankWebhooks));

        app.MapPost(Route, async (string? key, JsonElement payload, ISender sender, CancellationToken ct) =>
            string.IsNullOrWhiteSpace(key)
                ? Results.NotFound()
                : (await sender.Send(new ReceiveMonobankWebhookCommand(key, payload), ct)).Process())
            .AllowAnonymous()
            .WithMetadata(new RequestSizeLimitMetadata(MaxBodyBytes))
            .WithTags(nameof(BankWebhooks));
    }

    private sealed class RequestSizeLimitMetadata(long maxBytes) : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize { get; } = maxBytes;
    }
}
