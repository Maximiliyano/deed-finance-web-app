using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Serilog;

namespace Deed.Application.Statements.Commands.Import;

internal sealed class CardPlan(
    StatementCard card,
    StatementCardTarget? target,
    Capital? capital,
    List<ClassifiedRow> rows)
{
    public StatementCard Card { get; } = card;

    public StatementCardTarget? Target { get; } = target;

    public Capital? Capital { get; set; } = capital;

    public List<ClassifiedRow> Rows { get; } = rows;

    public bool Created { get; set; }

    public int Imported { get; set; }

    public decimal BalanceChange { get; set; }
}
