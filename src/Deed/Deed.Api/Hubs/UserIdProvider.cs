using Deed.Application.Auth;
using Microsoft.AspNetCore.SignalR;

namespace Deed.Api.Hubs;

internal sealed class UserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
        => connection.User.FindFirst(AuthClaimTypes.Sub)?.Value;
}
