using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.Debts.Specifications;

internal sealed class UnpaidDebtsByUserSpecification : BaseSpecification<Debt>
{
    public UnpaidDebtsByUserSpecification(string createdBy)
        : base(d => d.CreatedBy == createdBy && !d.IsPaid && d.Direction == DebtDirection.Borrowed)
    {
        ApplyOrderBy(d => d.OrderIndex);
    }
}
