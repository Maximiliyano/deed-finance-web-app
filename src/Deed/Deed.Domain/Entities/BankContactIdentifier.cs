using Deed.Domain.Enums;

namespace Deed.Domain.Entities;

public sealed class BankContactIdentifier : Entity
{
    public BankContactIdentifier() { }

    public BankContactIdentifier(int id) : base(id) { }

    public int ContactId { get; set; }

    public BankContactIdentifierType Type { get; set; }

    public required string Value { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
}
