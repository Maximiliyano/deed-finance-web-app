using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankContacts.Responses;

namespace Deed.Application.BankContacts.Queries.GetAll;

public sealed record GetBankContactsQuery : IQuery<IReadOnlyList<BankContactResponse>>;
