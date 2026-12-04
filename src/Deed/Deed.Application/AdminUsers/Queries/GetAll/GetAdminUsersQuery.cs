using Deed.Application.Abstractions.Messaging;
using Deed.Application.AdminUsers.Responses;

namespace Deed.Application.AdminUsers.Queries.GetAll;

public sealed record GetAdminUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null)
    : IQuery<AdminUsersPageResponse>;
