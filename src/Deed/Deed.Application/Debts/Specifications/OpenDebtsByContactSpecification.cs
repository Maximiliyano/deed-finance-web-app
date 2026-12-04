using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Debts.Specifications;

internal sealed class OpenDebtsByContactSpecification : BaseSpecification<Debt>
{
    public OpenDebtsByContactSpecification(
        string createdBy,
        int contactId)
        : base(d => d.CreatedBy == createdBy && d.ContactId == contactId && !d.IsPaid)
    {
        Tracking = true;
        ApplyOrderBy(d => d.BorrowedAt);
    }
}
