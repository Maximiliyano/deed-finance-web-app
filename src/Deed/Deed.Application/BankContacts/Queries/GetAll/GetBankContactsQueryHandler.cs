using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankContacts.Responses;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankContacts.Queries.GetAll;

internal sealed class GetBankContactsQueryHandler(
    IUser user,
    IBankContactRepository repository)
    : IQueryHandler<GetBankContactsQuery, IReadOnlyList<BankContactResponse>>
{
    public async Task<Result<IReadOnlyList<BankContactResponse>>> Handle(
        GetBankContactsQuery query,
        CancellationToken cancellationToken)
    {
        var contacts = await repository.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<BankContactResponse> response = [.. contacts.Select(c => c.ToResponse())];

        return Result.Success(response);
    }
}
