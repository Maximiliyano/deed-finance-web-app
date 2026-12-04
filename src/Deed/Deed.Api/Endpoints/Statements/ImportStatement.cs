using System.Text.Json;
using Deed.Api.Extensions;
using Deed.Application.Statements;
using Deed.Application.Statements.Commands.Import;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using MediatR;
using Microsoft.AspNetCore.Http.Metadata;

namespace Deed.Api.Endpoints.Statements;

internal sealed class ImportStatement : IEndpoint
{
    private const int FormOverheadBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/statements/import", async (bool? dryRun, HttpRequest request, ISender sender, CancellationToken ct) =>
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

            if (!TryReadTargets(form["targets"], out var targets))
            {
                return Result.Failure<StatementImportResponse>(DomainErrors.Statement.InvalidTargets).Process();
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);

            return (await sender.Send(
                new ImportStatementCommand(
                    buffer.ToArray(),
                    dryRun ?? true,
                    targets,
                    ParseId(form["incomeCategoryId"]),
                    ParseId(form["expenseCategoryId"]),
                    form.ContainsKey("include") ? [.. form["include"].Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!)] : null),
                ct)).Process();
        })
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithMetadata(new RequestSizeLimitMetadata(StatementLimits.MaxFileBytes + FormOverheadBytes))
            .WithTags(nameof(Statements));
    }

    private static bool TryReadTargets(
        string? json,
        out List<StatementCardTarget> targets)
    {
        targets = [];

        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<StatementTargetRequest>>(json, JsonOptions) ?? [];

            targets = [.. items.Select(i => new StatementCardTarget(
                i.Card ?? string.Empty,
                i.CapitalId,
                i.NewCapitalName,
                Enum.TryParse<StatementBalanceMode>(i.BalanceMode, true, out var mode) ? mode : StatementBalanceMode.Leave))];

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int? ParseId(string? value) => int.TryParse(value, out var id) ? id : null;
}
