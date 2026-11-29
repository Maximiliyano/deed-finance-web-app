using Deed.Api.Extensions;
using Deed.Application.UserDevices.Commands.Remove;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.UserDevices;

internal sealed class RemoveUserDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/user-devices/{id:int}", async (int id, HttpContext context, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RemoveUserDeviceCommand(id, DeviceCookie.Read(context)), ct)).Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(UserDevices));
    }
}
