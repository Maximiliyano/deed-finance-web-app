using Deed.Application.Abstractions.Messaging;
using Deed.Application.TransferRequests.Responses;

namespace Deed.Application.TransferRequests.Queries.GetAll;

public sealed record GetTransferRequestsQuery : IQuery<TransferRequestsResponse>;
