using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Debts.Specifications;

internal sealed class OpenDebtsByUserSpecification : BaseSpecification<Debt>
{
    public OpenDebtsByUserSpecification(string createdBy)
        : base(d => d.CreatedBy == createdBy && !d.IsPaid)
    {
        ApplyOrderBy(d => d.BorrowedAt);
    }
}
