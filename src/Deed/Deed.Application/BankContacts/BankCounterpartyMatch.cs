using Deed.Domain.Entities;

namespace Deed.Application.BankContacts;

internal sealed record BankCounterpartyMatch(
    BankContact Contact,
    BankContactIdentifier? Identifier)
{
    internal bool ByIdentifier => Identifier is not null;
}
