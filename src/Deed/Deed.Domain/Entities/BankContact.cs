using Deed.Domain.Enums;

namespace Deed.Domain.Entities;

public sealed class BankContact : Entity, IAuditableEntity
{
    public BankContact() { }

    public BankContact(int id) : base(id) { }

    public required string Name { get; set; }

    public BankContactKind Kind { get; set; }

    public bool IsOwn { get; set; }

    public List<BankContactIdentifier> Identifiers { get; set; } = [];

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }
}
