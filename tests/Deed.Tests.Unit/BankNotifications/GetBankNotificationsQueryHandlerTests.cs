using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Queries.GetAll;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class GetBankNotificationsQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _repositoryMock = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connectionsMock = Substitute.For<IBankConnectionRepository>();
    private readonly IBankCategorySuggester _suggesterMock = Substitute.For<IBankCategorySuggester>();
    private readonly IAiCategorySuggestion _aiMock = Substitute.For<IAiCategorySuggestion>();

    private readonly GetBankNotificationsQueryHandler _handler;

    public GetBankNotificationsQueryHandlerTests()
    {
        _userMock.Id.Returns("owner");
        _connectionsMock
            .GetAllAsync(Arg.Any<BankConnectionByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new BankConnection(1) { EncryptedToken = "x", AccountIban = "UA1" },
                new BankConnection(2) { EncryptedToken = "x", AccountIban = "UA2", IsExcluded = true }
            ]);
        _repositoryMock
            .GetAllAsync(Arg.Any<BankNotificationsByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification>());

        _handler = new GetBankNotificationsQueryHandler(_userMock, _repositoryMock, _connectionsMock, _suggesterMock, _aiMock);
    }

    [Fact]
    public async Task Handle_ExcludedConnection_IsHiddenFromTheListAndTheUnreadCount()
    {
        // Arrange
        var captured = new List<ISpecification<BankNotification>>();
        _repositoryMock
            .GetAllAsync(Arg.Do<ISpecification<BankNotification>>(captured.Add), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification>());
        _repositoryMock
            .CountAsync(Arg.Do<ISpecification<BankNotification>>(captured.Add), Arg.Any<CancellationToken>())
            .Returns(0);

        // Act
        var result = await _handler.Handle(new GetBankNotificationsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured.Should().HaveCount(2);
        foreach (var specification in captured)
        {
            var matches = specification.Criteria!.Compile();
            matches(Notification(1)).Should().BeTrue();
            matches(Notification(2)).Should().BeFalse();
            matches(Notification(null)).Should().BeTrue();
        }
    }

    [Fact]
    public async Task Handle_PendingNotification_CarriesTheSuggestedCategoryAndBalance()
    {
        // Arrange
        var pending = Notification(1);
        pending.ImportStatus = BankImportStatus.Pending;
        pending.Mcc = 5411;
        pending.BalanceAfter = 99.5m;
        var imported = Notification(1);
        imported.ImportStatus = BankImportStatus.Imported;
        _repositoryMock
            .GetAllAsync(Arg.Any<BankNotificationsByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { pending, imported });
        _suggesterMock
            .SuggestAsync(pending, Arg.Any<CancellationToken>())
            .Returns(new BankCategorySuggestion(1, "Groceries"));

        // Act
        var result = await _handler.Handle(new GetBankNotificationsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items[0].SuggestedCategoryId.Should().Be(1);
        result.Value.Items[0].SuggestedCategoryName.Should().Be("Groceries");
        result.Value.Items[0].Mcc.Should().Be(5411);
        result.Value.Items[0].BalanceAfter.Should().Be(99.5m);
        result.Value.Items[1].SuggestedCategoryId.Should().BeNull();
        await _suggesterMock.DidNotReceive().SuggestAsync(imported, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PendingRowWithoutAKeywordSuggestion_GetsTheAiSuggestionMarkedAsSuch()
    {
        // Arrange
        var pending = Notification(1);
        pending.ImportStatus = BankImportStatus.Pending;
        _repositoryMock
            .GetAllAsync(Arg.Any<BankNotificationsByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { pending });
        _suggesterMock.SuggestAsync(pending, Arg.Any<CancellationToken>()).Returns((BankCategorySuggestion?)null);
        _aiMock.SuggestAsync(pending, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(2, "Cafes"));

        // Act
        var result = await _handler.Handle(new GetBankNotificationsQuery(), CancellationToken.None);

        // Assert
        result.Value.Items[0].SuggestedCategoryId.Should().Be(2);
        result.Value.Items[0].SuggestedByAi.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_KeywordSuggestionFound_NeverAsksTheAiAndIsNotMarkedAsAi()
    {
        // Arrange
        var pending = Notification(1);
        pending.ImportStatus = BankImportStatus.Pending;
        _repositoryMock
            .GetAllAsync(Arg.Any<BankNotificationsByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { pending });
        _suggesterMock.SuggestAsync(pending, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(1, "Groceries"));

        // Act
        var result = await _handler.Handle(new GetBankNotificationsQuery(), CancellationToken.None);

        // Assert
        result.Value.Items[0].SuggestedByAi.Should().BeFalse();
        await _aiMock.DidNotReceive().SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportedRow_NeverAsksTheAi()
    {
        // Arrange
        var imported = Notification(1);
        imported.ImportStatus = BankImportStatus.Imported;
        _repositoryMock
            .GetAllAsync(Arg.Any<BankNotificationsByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { imported });

        // Act
        var result = await _handler.Handle(new GetBankNotificationsQuery(), CancellationToken.None);

        // Assert
        result.Value.Items[0].SuggestedByAi.Should().BeFalse();
        await _aiMock.DidNotReceive().SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
    }

    private static BankNotification Notification(int? connectionId)
        => new()
        {
            ExternalId = "x",
            Kind = BankNotificationKind.Transaction,
            OccurredAt = Now.AddDays(-1),
            BankConnectionId = connectionId,
            CreatedBy = "owner"
        };
}
