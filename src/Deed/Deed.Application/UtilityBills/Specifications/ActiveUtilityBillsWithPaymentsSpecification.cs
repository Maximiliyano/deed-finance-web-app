using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Deed.Application.UtilityBills.Specifications;

internal sealed class ActiveUtilityBillsWithPaymentsSpecification : BaseSpecification<UtilityBill>
{
    public ActiveUtilityBillsWithPaymentsSpecification(
        string createdBy,
        DateTimeOffset now)
        : base(b => b.CreatedBy == createdBy && b.IsActive)
    {
        var utc = now.UtcDateTime;
        var monthStart = new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var monthEnd = monthStart.AddMonths(1);

        Includes.Add(q => q.Include(b =>
            b.Payments.Where(p => !p.IsDeleted && p.PaymentDate >= monthStart && p.PaymentDate < monthEnd)));

        ApplyOrderBy(b => b.DueDayOfMonth);
    }
}
