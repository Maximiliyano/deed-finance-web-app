using Deed.Api.Extensions;
using Deed.Application.UserDevices.Commands.Acknowledge;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.UserDevices;

internal sealed class AcknowledgeUserDevices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/user-devices/acknowledge", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new AcknowledgeUserDevicesCommand(), ct)).Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(UserDevices));
    }
}
