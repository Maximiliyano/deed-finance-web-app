namespace Deed.Application.Statements;

public sealed record StatementImportResponse(
    bool DryRun,
    int Imported,
    IReadOnlyList<StatementCardResponse> Cards,
    IReadOnlyList<string> Warnings);
