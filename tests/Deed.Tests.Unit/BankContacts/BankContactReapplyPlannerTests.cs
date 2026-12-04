using Deed.Application.Abstractions.Settings;
using Deed.Application.BankContacts.Reapply;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.BankContacts;

public sealed class BankContactReapplyPlannerTests
{
    private static readonly DateTimeOffset Noon = new(2026, 4, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly BankConnection _privat = new(10) { EncryptedToken = "e", AccountIban = "UA1", CapitalId = 1, Label = "Privat" };
    private readonly BankConnection _mono = new(20) { EncryptedToken = "e", AccountIban = "UA2", CapitalId = 2, Label = "Mono" };
    private readonly BankContact _own = new(1)
    {
        Name = "Mine",
        IsOwn = true,
        Identifiers = [new BankContactIdentifier { Type = BankContactIdentifierType.Card, Value = "1234" }]
    };

    [Fact]
    public void Plan_SalaryOnPrivatAndTheSameAmountOnMono_BecomesOneTransferWithTheOutgoingSideFirst()
    {
        // Arrange
        var salaryOut = Row(1, 10, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *1234", BankImportStatus.Imported);
        var salaryIn = Row(2, 20, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Imported, minutes: 5);

        // Act
        var plan = Plan([salaryOut, salaryIn], [_own], recorded: ["tx-1", "tx-2"]);

        // Assert
        var action = plan.Should().ContainSingle().Subject;
        action.Kind.Should().Be(BankReapplyKind.OwnTransfer);
        action.Notification.Should().BeSameAs(salaryOut);
        action.Other.Should().BeSameAs(salaryIn);
    }

    [Fact]
    public void Plan_RowsThatNameTheAccountHolderWithoutAnyDigits_PairAndAreNotReportedAsSkipped()
    {
        // Arrange
        var owner = new BankContact(2)
        {
            Name = "Vasylyshyn Maksym",
            IsOwn = true,
            Identifiers = [new BankContactIdentifier { Type = BankContactIdentifierType.Card, Value = "6176" }]
        };
        var sent = Row(1, 10, BankTransactionDirection.Outgoing, 7000m, "Vasylyshyn Maksym - Від: Vasylyshyn Maksym", BankImportStatus.Pending);
        var received = Row(2, 20, BankTransactionDirection.Incoming, 7000m, "Vasylyshyn Maksym - Від: Vasylyshyn Maksym", BankImportStatus.Pending, minutes: 3);

        // Act
        var plan = Plan([sent, received], [owner]);

        // Assert
        var action = plan.Should().ContainSingle().Subject;
        action.Kind.Should().Be(BankReapplyKind.OwnTransfer);
        action.Notification.Should().BeSameAs(sent);
        action.Other.Should().BeSameAs(received);
    }

    [Fact]
    public void Plan_TwoTransferTypedRowsWithoutAnyOwnCard_StillPair()
    {
        // Arrange
        var first = Row(1, 10, BankTransactionDirection.Outgoing, 500m, "Payment", BankImportStatus.Pending);
        var second = Row(2, 20, BankTransactionDirection.Incoming, 500m, "Payment", BankImportStatus.Pending);
        first.Type = BankTransactionType.Transfer;
        second.Type = BankTransactionType.Transfer;

        // Act
        var plan = Plan([first, second], []);

        // Assert
        plan.Should().ContainSingle(a => a.Kind == BankReapplyKind.OwnTransfer);
    }

    [Fact]
    public void Plan_SameAmountButNoSignOfBeingYours_DoesNotPair()
    {
        // Arrange
        var first = Row(1, 10, BankTransactionDirection.Outgoing, 500m, "Silpo", BankImportStatus.Pending);
        var second = Row(2, 20, BankTransactionDirection.Incoming, 500m, "Salary", BankImportStatus.Pending);
        first.Type = BankTransactionType.Payment;
        second.Type = BankTransactionType.TopUp;

        // Act
        var plan = Plan([first, second], [_own]);

        // Assert
        plan.Should().BeEmpty();
    }

    [Fact]
    public void Plan_TwoPossibleOtherSides_PairsNothingAndAsksYou()
    {
        // Arrange
        var salaryOut = Row(1, 10, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *1234", BankImportStatus.Pending);
        var firstIn = Row(2, 20, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Pending);
        var secondIn = Row(3, 20, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Pending, minutes: 3);

        // Act
        var plan = Plan([salaryOut, firstIn, secondIn], [_own]);

        // Assert
        plan.Should().NotContain(a => a.Kind == BankReapplyKind.OwnTransfer);
        plan.Should().Contain(a => a.Kind == BankReapplyKind.NeedsYou && a.Reason == BankContactReapplyPlanner.AmbiguousPair);
    }

    [Theory]
    [InlineData(19999.99, 0)]
    [InlineData(20000, 25 * 60)]
    public void Plan_DifferentAmountOrOutsideTheWindow_DoesNotPair(
        double amount,
        int minutesApart)
    {
        // Arrange
        var salaryOut = Row(1, 10, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *1234", BankImportStatus.Pending);
        var salaryIn = Row(2, 20, BankTransactionDirection.Incoming, (decimal)amount, "Переказ з картки *1234", BankImportStatus.Pending, minutes: minutesApart);

        // Act
        var plan = Plan([salaryOut, salaryIn], [_own]);

        // Assert
        plan.Should().NotContain(a => a.Kind == BankReapplyKind.OwnTransfer);
    }

    [Fact]
    public void Plan_BothRowsOnTheSameAccount_DoNotPair()
    {
        // Arrange
        var salaryOut = Row(1, 10, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *1234", BankImportStatus.Pending);
        var salaryIn = Row(2, 10, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Pending);

        // Act
        var plan = Plan([salaryOut, salaryIn], [_own]);

        // Assert
        plan.Should().BeEmpty();
    }

    [Fact]
    public void Plan_RowsYouChoseByHandExcludedAccountsAndRowsWithoutARecord_AreLeftAlone()
    {
        // Arrange
        var chosen = Row(1, 10, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *1234", BankImportStatus.Imported);
        chosen.SkipAutomation = true;
        var noRecord = Row(2, 20, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Imported);
        _mono.IsExcluded = true;
        var hidden = Row(3, 20, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Pending);

        // Act
        var plan = Plan([chosen, noRecord, hidden], [_own], recorded: ["tx-1"]);

        // Assert
        plan.Should().BeEmpty();
    }

    [Fact]
    public void Plan_PersonRowOfADebtContact_IsRecordedAsADebtAndIsNeverPairedAsOwn()
    {
        // Arrange
        var person = Contact(5, "Ivan Petrenko", BankContactKind.Debt, "4321");
        var lent = Row(1, 10, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported);
        var counterpart = Row(2, 20, BankTransactionDirection.Incoming, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, minutes: 1);

        // Act
        var plan = Plan([lent, counterpart], [_own, person], recorded: ["tx-1", "tx-2"]);

        // Assert
        plan.Should().NotContain(a => a.Kind == BankReapplyKind.OwnTransfer);
        plan.Should().Contain(a => a.Kind == BankReapplyKind.Debt && a.Notification == lent);
    }

    [Fact]
    public void Plan_LoanAndLaterExactRepayment_PlansTheDebtAndThenItsClosing()
    {
        // Arrange
        var person = Contact(5, "Ivan Petrenko", BankContactKind.Debt, "4321");
        var lent = Row(1, 10, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported);
        var back = Row(2, 10, BankTransactionDirection.Incoming, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, days: 10);

        // Act
        var plan = Plan([back, lent], [person], recorded: ["tx-1", "tx-2"]);

        // Assert
        plan.Select(a => a.Kind).Should().Equal(BankReapplyKind.Debt, BankReapplyKind.Repayment);
        plan[1].Debt!.Amount.Should().Be(400m);
        plan[1].Debt!.Direction.Should().Be(DebtDirection.Lent);
    }

    [Fact]
    public void Plan_PartialRepayment_NeedsYouAndDoesNotCreateASecondDebt()
    {
        // Arrange
        var person = Contact(5, "Ivan Petrenko", BankContactKind.Debt, "4321");
        var lent = Row(1, 10, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported);
        var partial = Row(2, 10, BankTransactionDirection.Incoming, 100m, "Ivan Petrenko *4321", BankImportStatus.Imported, days: 3);

        // Act
        var plan = Plan([lent, partial], [person], recorded: ["tx-1", "tx-2"]);

        // Assert
        plan.Select(a => a.Kind).Should().Equal(BankReapplyKind.Debt, BankReapplyKind.NeedsYou);
        plan[1].Reason.Should().Be(BankContactReapplyPlanner.RepaymentUnclear);
    }

    [Fact]
    public void Plan_OldDebtWithoutAContact_IsLinkedAndThenClosedByTheRepayment()
    {
        // Arrange
        var person = Contact(5, "Ivan Petrenko", BankContactKind.Debt, "4321");
        var origin = Row(1, 10, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported);
        var back = Row(2, 10, BankTransactionDirection.Incoming, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, days: 4);
        var debt = new Debt(7)
        {
            Item = "Ivan Petrenko",
            Amount = 400m,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "Ivan Petrenko",
            BorrowedAt = origin.OccurredAt,
            Direction = DebtDirection.Lent,
            CapitalId = 1,
            BankExternalId = "tx-1"
        };

        // Act
        var plan = Plan([origin, back], [person], recorded: ["tx-2"], debts: [debt]);

        // Assert
        plan.Select(a => a.Kind).Should().Equal(BankReapplyKind.LinkDebt, BankReapplyKind.Repayment);
        plan[0].Debt.Should().BeSameAs(debt);
        plan[1].Debt.Should().BeSameAs(debt);
    }

    [Fact]
    public void Plan_DebtOfSomeoneElse_IsNotLinkedToTheContact()
    {
        // Arrange
        var person = Contact(5, "Ivan Petrenko", BankContactKind.Debt, "4321");
        var origin = Row(1, 10, BankTransactionDirection.Outgoing, 400m, "Olena Koval *9999", BankImportStatus.Imported);
        var debt = new Debt(7)
        {
            Item = "Olena",
            Amount = 400m,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "Olena",
            BorrowedAt = origin.OccurredAt,
            BankExternalId = "tx-1"
        };

        // Act
        var plan = Plan([origin], [person], debts: [debt]);

        // Assert
        plan.Should().BeEmpty();
    }

    [Fact]
    public void Plan_GiftContact_MovesTheRowToTheGiftCategoryOnlyWhenItIsInAnother()
    {
        // Arrange
        var person = Contact(5, "Anna Shevchenko", BankContactKind.Gift, "7777");
        var other = Row(1, 10, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Imported);
        var already = Row(2, 10, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Imported, minutes: 9);
        var pending = Row(3, 10, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Pending, minutes: 20);

        // Act
        var plan = Plan([other, already, pending], [person], recorded: ["tx-1", "tx-2"], categories: new() { ["tx-1"] = 3, ["tx-2"] = 99 }, giftExpense: 99);

        // Assert
        plan.Select(a => a.Notification.Id).Should().Equal(1, 3);
        plan.Should().OnlyContain(a => a.Kind == BankReapplyKind.Gift && a.CategoryId == 99);
    }

    [Fact]
    public void Plan_AskContactAndMissingGiftCategory_PlanNothing()
    {
        // Arrange
        var ask = Contact(5, "Petro Bondar", BankContactKind.Ask, "9999");
        var gift = Contact(6, "Anna Shevchenko", BankContactKind.Gift, "7777");
        var first = Row(1, 10, BankTransactionDirection.Outgoing, 300m, "Petro Bondar *9999", BankImportStatus.Pending);
        var second = Row(2, 10, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Pending, minutes: 3);

        // Act
        var plan = Plan([first, second], [ask, gift]);

        // Assert
        plan.Should().BeEmpty();
    }

    private IReadOnlyList<BankReapplyAction> Plan(
        List<BankNotification> notifications,
        List<BankContact> contacts,
        string[]? recorded = null,
        List<Debt>? debts = null,
        Dictionary<string, int>? categories = null,
        int? giftExpense = null)
    {
        var records = categories ?? (recorded ?? []).ToDictionary(id => id, _ => 1);

        return BankContactReapplyPlanner.Plan(new BankReapplyInput(
            notifications,
            new Dictionary<int, BankConnection> { [_privat.Id] = _privat, [_mono.Id] = _mono },
            contacts,
            debts ?? [],
            records,
            giftExpense,
            null,
            new BankPairingSettings { HoldHours = 48, PairWindowHours = 24, RepaymentMaxDays = 365 }));
    }

    private static BankContact Contact(
        int id,
        string name,
        BankContactKind kind,
        string card)
        => new(id)
        {
            Name = name,
            Kind = kind,
            Identifiers = [new BankContactIdentifier { Type = BankContactIdentifierType.Card, Value = card }]
        };

    private static BankNotification Row(
        int id,
        int connectionId,
        BankTransactionDirection direction,
        decimal amount,
        string counterparty,
        BankImportStatus status,
        int minutes = 0,
        int days = 0)
        => new(id)
        {
            ExternalId = $"tx-{id}",
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Transfer,
            Amount = amount,
            Currency = "UAH",
            Counterparty = counterparty,
            OccurredAt = Noon.AddMinutes(minutes).AddDays(days),
            BankConnectionId = connectionId,
            ImportStatus = status,
            CreatedBy = "owner"
        };
}
