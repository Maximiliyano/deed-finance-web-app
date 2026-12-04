using Deed.Domain.Enums;

namespace Deed.Domain.Entities;

public sealed class BankRule : Entity, IAuditableEntity
{
    public BankRule() { }

    public BankRule(int id) : base(id) { }

    public required string Counterparty { get; set; }

    public BankTransactionDirection Direction { get; set; }

    public BankRuleAction Action { get; set; }

    public int? CapitalId { get; set; }

    public int? CategoryId { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }
}
