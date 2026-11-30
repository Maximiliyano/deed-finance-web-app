using Deed.Api.Extensions;
using Deed.Application.AdminUsers.Queries.GetAll;
using Deed.Application.Auth;
using MediatR;

namespace Deed.Api.Endpoints.Admin;

internal sealed class GetUsers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/admin/users", async (int? page, int? pageSize, string? search, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetAdminUsersQuery(page ?? 1, pageSize ?? 20, search), ct)).Process())
            .RequireAuthorization(AuthConstants.AdminOnlyPolicy)
            .WithTags("Admin");
    }
}
