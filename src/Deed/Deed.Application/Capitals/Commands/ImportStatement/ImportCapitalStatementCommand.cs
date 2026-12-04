using Deed.Application.Abstractions.Messaging;
using Deed.Application.Capitals.Responses;
using Deed.Application.Statements;

namespace Deed.Application.Capitals.Commands.ImportStatement;

public sealed record ImportCapitalStatementCommand(
    int CapitalId,
    byte[] Content,
    bool DryRun,
    int? IncomeCategoryId,
    int? ExpenseCategoryId,
    StatementBalanceMode BalanceMode,
    IReadOnlyCollection<string>? IncludeIds)
    : ICommand<StatementImportResponse>;
