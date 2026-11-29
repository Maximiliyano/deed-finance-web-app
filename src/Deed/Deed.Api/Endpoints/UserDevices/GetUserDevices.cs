using Deed.Api.Extensions;
using Deed.Application.UserDevices.Queries.GetAll;
using MediatR;

namespace Deed.Api.Endpoints.UserDevices;

internal sealed class GetUserDevices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/user-devices", async (HttpContext context, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetUserDevicesQuery(DeviceCookie.Read(context)), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(UserDevices));
    }
}
