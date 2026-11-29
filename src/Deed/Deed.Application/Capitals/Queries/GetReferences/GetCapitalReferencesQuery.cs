using Deed.Application.Abstractions.Messaging;
using Deed.Application.Capitals.Responses;

namespace Deed.Application.Capitals.Queries.GetReferences;

public sealed record GetCapitalReferencesQuery(
    int Id)
    : IQuery<CapitalReferencesResponse>;
