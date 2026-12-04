using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Statements.Commands.Import;

public sealed record ImportStatementCommand(
    byte[] Content,
    bool DryRun,
    IReadOnlyList<StatementCardTarget> Targets,
    int? IncomeCategoryId,
    int? ExpenseCategoryId,
    IReadOnlyCollection<string>? IncludeIds)
    : ICommand<StatementImportResponse>;
