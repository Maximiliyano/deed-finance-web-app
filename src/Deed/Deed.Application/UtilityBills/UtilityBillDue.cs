using Deed.Domain.Entities;

namespace Deed.Application.UtilityBills;

internal sealed record UtilityBillDue(UtilityBill Bill, DateOnly DueDate, int DaysLeft)
{
    internal bool IsOverdue => DaysLeft < 0;
}

internal static class UtilityBillDueCalculator
{
    internal const int ReminderDays = 5;

    internal static UtilityBillDue? Classify(UtilityBill bill, DateOnly today)
    {
        if (!bill.IsActive)
        {
            return null;
        }

        var paidThisMonth = bill.Payments.Any(p =>
            !p.IsDeleted && p.PaymentDate.UtcDateTime.Year == today.Year && p.PaymentDate.UtcDateTime.Month == today.Month);

        var due = DueDateIn(today.Year, today.Month, bill.DueDayOfMonth);

        if (paidThisMonth)
        {
            var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
            due = DueDateIn(nextMonth.Year, nextMonth.Month, bill.DueDayOfMonth);
        }

        var daysLeft = due.DayNumber - today.DayNumber;

        return daysLeft <= ReminderDays ? new UtilityBillDue(bill, due, daysLeft) : null;
    }

    private static DateOnly DueDateIn(int year, int month, int dueDay)
        => new(year, month, Math.Min(dueDay, DateTime.DaysInMonth(year, month)));
}
