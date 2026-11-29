using Deed.Application.Abstractions.Messaging;
using Deed.Application.DeletedItems.Responses;

namespace Deed.Application.DeletedItems.Queries.GetAll;

public sealed record GetDeletedItemsQuery : IQuery<DeletedItemsResponse>;
