using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Http.Metadata;

namespace Deed.Api.Endpoints.Statements;

internal sealed record StatementTargetRequest(
    string? Card,
    int? CapitalId,
    string? NewCapitalName,
    string? BalanceMode);
