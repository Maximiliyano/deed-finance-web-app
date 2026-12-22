using Deed.Application.AdminUsers.Queries.GetAll;
using Deed.Application.Auth;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.AdminUsers;

public sealed class GetAdminUsersQueryHandlerTests
{
    private const string AdminId = "auth0|admin";
    
    private readonly IUserDirectoryRepository _repositoryMock = Substitute.For<IUserDirectoryRepository>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly GetAdminUsersQueryHandler _handler;

    public GetAdminUsersQueryHandlerTests()
    {
        _userMock.ActorId.Returns(AdminId);
        _handler = new GetAdminUsersQueryHandler(_repositoryMock, _userMock);
    }

    [Fact]
    public async Task Handle_SecondPage_SkipsEarlierPagesAndMapsCounts()
    {
        // Arrange
        _repositoryMock
            .GetPageAsync("ann", AdminId, 20, 20, Arg.Any<CancellationToken>())
            .Returns(new UserDirectoryPage(45, [new("auth0|1", "ann@deed.finance"), new("auth0|2", null)]));

        IReadOnlyDictionary<string, UserDataCounts> counts = new Dictionary<string, UserDataCounts>
        {
            ["auth0|1"] = new(2, 5, 3, 0, 1, 4, 0, 0)
        };
        _repositoryMock
            .GetDataCountsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(counts);

        // Act
        var result = await _handler.Handle(new GetAdminUsersQuery(2, 20, "ann"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Total.Should().Be(45);
        result.Value.Page.Should().Be(2);
        result.Value.PageSize.Should().Be(20);
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items[0].Email.Should().Be("ann@deed.finance");
        result.Value.Items[0].Counts.Expenses.Should().Be(5);
        result.Value.Items[0].Counts.Debts.Should().Be(4);
        await _repositoryMock.Received(1).GetPageAsync("ann", AdminId, 20, 20, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UserWithoutCounts_ReturnsZeroCounts()
    {
        // Arrange
        _repositoryMock
            .GetPageAsync(null, AdminId, 0, 20, Arg.Any<CancellationToken>())
            .Returns(new UserDirectoryPage(1, [new("auth0|2", null)]));

        IReadOnlyDictionary<string, UserDataCounts> counts = new Dictionary<string, UserDataCounts>();
        _repositoryMock
            .GetDataCountsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(counts);

        // Act
        var result = await _handler.Handle(new GetAdminUsersQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Single().Counts.Capitals.Should().Be(0);
        result.Value.Items.Single().Counts.Expenses.Should().Be(0);
    }
    
    [Fact]
    public async Task Handle_NoOtherUsers_ReturnsEmptyPage()
    {
        // Arrange
        _repositoryMock
            .GetPageAsync(null, AdminId, 0, 20, Arg.Any<CancellationToken>())
            .Returns(new UserDirectoryPage(0, []));
        _repositoryMock
            .GetDataCountsAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, UserDataCounts>());
        
        // Act
        var result = await _handler.Handle(new GetAdminUsersQuery(), CancellationToken.None);
        
        // Arrange
        result.IsSuccess.Should().BeTrue();
        result.Value.Total.Should().Be(0);
        result.Value.Items.Should().BeEmpty();
        await _repositoryMock.Received(1).GetPageAsync(null, AdminId, 0, 20, Arg.Any<CancellationToken>());
    }
}
