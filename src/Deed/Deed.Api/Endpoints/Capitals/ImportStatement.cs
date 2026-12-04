using Deed.Api.Extensions;
using Deed.Application.Capitals.Commands.ImportStatement;
using Deed.Application.Capitals.Responses;
using Deed.Application.Statements;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using MediatR;
using Microsoft.AspNetCore.Http.Metadata;

namespace Deed.Api.Endpoints.Capitals;

internal sealed class ImportStatement : IEndpoint
{
    private const int FormOverheadBytes = 64 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/capitals/{id:int}/statement", async (int id, bool? dryRun, HttpRequest request, ISender sender, CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
            {
                return Result.Failure<StatementImportResponse>(DomainErrors.Statement.Unreadable).Process();
            }

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");

            if (file is null || file.Length == 0)
            {
                return Result.Failure<StatementImportResponse>(DomainErrors.Statement.Unreadable).Process();
            }

            if (file.Length > StatementLimits.MaxFileBytes)
            {
                return Result.Failure<StatementImportResponse>(DomainErrors.Statement.TooLarge).Process();
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);

            var mode = Enum.TryParse<StatementBalanceMode>(form["balanceMode"], true, out var parsedMode) ? parsedMode : StatementBalanceMode.Leave;
            var include = form["include"].Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).ToList();

            return (await sender.Send(
                new ImportCapitalStatementCommand(
                    id,
                    buffer.ToArray(),
                    dryRun ?? true,
                    ParseId(form["incomeCategoryId"]),
                    ParseId(form["expenseCategoryId"]),
                    mode,
                    form.ContainsKey("include") ? include : null),
                ct)).Process();
        })
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithMetadata(new RequestSizeLimitMetadata(StatementLimits.MaxFileBytes + FormOverheadBytes))
            .WithTags(nameof(Capitals));
    }

    private static int? ParseId(string? value) => int.TryParse(value, out var id) ? id : null;

    private sealed class RequestSizeLimitMetadata(long maxRequestBodySize) : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize { get; } = maxRequestBodySize;
    }
}
