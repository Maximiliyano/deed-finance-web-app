using Deed.Application.Auth;
using Deed.Application.BankRules.Commands.Delete;
using Deed.Application.BankRules.Queries.GetAll;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankRuleHandlersTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankRuleRepository _rules = Substitute.For<IBankRuleRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public BankRuleHandlersTests()
    {
        _user.Id.Returns("owner");
    }

    [Fact]
    public async Task GetAll_ReturnsTheCallersRules()
    {
        // Arrange
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule>
        {
            new(1) { Counterparty = "Vasylyshyn Maksym", Direction = BankTransactionDirection.Incoming, CapitalId = 2 }
        });
        var handler = new GetBankRulesQueryHandler(_user, _rules);

        // Act
        var result = await handler.Handle(new GetBankRulesQuery(), CancellationToken.None);

        // Assert
        result.Value.Should().ContainSingle().Which.Should().Be(new Deed.Application.BankRules.Responses.BankRuleResponse(1, "Vasylyshyn Maksym", "Incoming", "OwnAccount", 2, null));
    }

    [Fact]
    public async Task Delete_OwnRule_RemovesItAndSaves()
    {
        // Arrange
        var rule = new BankRule(1) { Counterparty = "x", Direction = BankTransactionDirection.Incoming, CapitalId = 2 };
        _rules.GetAsync(1, "owner", Arg.Any<CancellationToken>()).Returns(rule);
        var handler = new DeleteBankRuleCommandHandler(_user, _rules, _unitOfWork);

        // Act
        var result = await handler.Handle(new DeleteBankRuleCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _rules.Received(1).Delete(rule);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Delete_RuleOfAnotherUser_IsNotFoundAndDeletesNothing()
    {
        // Arrange
        _rules.GetAsync(1, "owner", Arg.Any<CancellationToken>()).Returns((BankRule?)null);
        var handler = new DeleteBankRuleCommandHandler(_user, _rules, _unitOfWork);

        // Act
        var result = await handler.Handle(new DeleteBankRuleCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _rules.DidNotReceive().Delete(Arg.Any<BankRule>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
