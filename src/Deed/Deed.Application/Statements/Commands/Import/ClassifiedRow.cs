using Serilog;

namespace Deed.Application.Statements.Commands.Import;

internal sealed class ClassifiedRow(
    StatementRow row,
    string id,
    StatementRowStatus status)
{
    public StatementRow Row { get; } = row;

    public string Id { get; } = id;

    public StatementRowStatus Status { get; } = status;

    public bool Selected { get; set; }

    public int? CategoryId { get; set; }
}
