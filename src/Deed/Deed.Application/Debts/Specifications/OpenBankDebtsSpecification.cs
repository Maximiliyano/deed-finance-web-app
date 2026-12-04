using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Debts.Specifications;

internal sealed class OpenBankDebtsSpecification : BaseSpecification<Debt>
{
    public OpenBankDebtsSpecification(string createdBy)
        : base(d => d.CreatedBy == createdBy && !d.IsPaid && d.BankExternalId != null)
    {
        Tracking = true;
        ApplyOrderBy(d => d.BorrowedAt);
    }
}
