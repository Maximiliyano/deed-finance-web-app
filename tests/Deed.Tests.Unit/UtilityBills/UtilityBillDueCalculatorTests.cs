using Deed.Application.UtilityBills;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.UtilityBills;

public sealed class UtilityBillDueCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 10);

    [Theory]
    [InlineData(10, 0)]
    [InlineData(12, 2)]
    [InlineData(15, 5)]
    [InlineData(8, -2)]
    [InlineData(1, -9)]
    public void Classify_UnpaidBillInsideReminderWindow_ReturnsDaysLeft(
        int dueDay,
        int expectedDaysLeft)
    {
        // Arrange
        var bill = Bill(dueDay);

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, Today);

        // Assert
        due.Should().NotBeNull();
        due!.DaysLeft.Should().Be(expectedDaysLeft);
        due.IsOverdue.Should().Be(expectedDaysLeft < 0);
    }

    [Fact]
    public void Classify_BillDueLaterThanTheWindow_ReturnsNull()
    {
        // Arrange
        var bill = Bill(16);

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, Today);

        // Assert
        due.Should().BeNull();
    }

    [Fact]
    public void Classify_InactiveBill_ReturnsNull()
    {
        // Arrange
        var bill = Bill(9);
        bill.IsActive = false;

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, Today);

        // Assert
        due.Should().BeNull();
    }

    [Fact]
    public void Classify_BillPaidThisMonth_IsNotOverdueAndIsRemindedForNextMonthOnly()
    {
        // Arrange
        var bill = Bill(5);
        bill.Payments.Add(Payment(new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero)));

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, Today);

        // Assert
        due.Should().BeNull();
    }

    [Fact]
    public void Classify_BillPaidThisMonthAndNextDueSoon_UsesNextMonth()
    {
        // Arrange
        var bill = Bill(2);
        bill.Payments.Add(Payment(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero)));

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, new DateOnly(2026, 11, 28));

        // Assert
        due.Should().NotBeNull();
        due!.DueDate.Should().Be(new DateOnly(2026, 12, 2));
        due.DaysLeft.Should().Be(4);
    }

    [Fact]
    public void Classify_DeletedPayment_DoesNotCountAsPaid()
    {
        // Arrange
        var bill = Bill(5);
        var payment = Payment(new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero));
        payment.IsDeleted = true;
        bill.Payments.Add(payment);

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, Today);

        // Assert
        due.Should().NotBeNull();
        due!.IsOverdue.Should().BeTrue();
    }

    [Fact]
    public void Classify_DueDayBeyondMonthLength_FallsBackToLastDayOfMonth()
    {
        // Arrange
        var bill = Bill(31);

        // Act
        var due = UtilityBillDueCalculator.Classify(bill, new DateOnly(2026, 2, 26));

        // Assert
        due.Should().NotBeNull();
        due!.DueDate.Should().Be(new DateOnly(2026, 2, 28));
        due.DaysLeft.Should().Be(2);
    }

    private static UtilityBill Bill(int dueDay)
        => new(1)
        {
            Name = "Electricity",
            EstimatedAmount = 100m,
            Currency = CurrencyType.UAH,
            DueDayOfMonth = dueDay,
            CapitalId = 1,
            CategoryId = 1
        };

    private static Expense Payment(DateTimeOffset date)
        => new()
        {
            Amount = 100m,
            CapitalId = 1,
            CategoryId = 1,
            PaymentDate = date
        };
}
