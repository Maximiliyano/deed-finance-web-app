using Deed.Application.Abstractions.Messaging;
using Deed.Application.Users.Responses;

namespace Deed.Application.Users.Queries.Search;

public sealed record SearchUsersQuery(string Term) : IQuery<IReadOnlyList<UserSearchResponse>>;
