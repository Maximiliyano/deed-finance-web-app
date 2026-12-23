using Deed.Application.Auth;
using Deed.Domain.Errors;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Auth;

public sealed class AnonymousLimitExtensionsTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();

    [Fact]
    public async Task CheckAnonymousLimitAsync_WhenAuthenticated_ReturnsNullWithoutCounting()
    {
        // Arrange
        _userMock.IsAuthenticated.Returns(true);
        var counted = false;

        // Act
        var error = await _userMock.CheckAnonymousLimitAsync(() =>
        {
            counted = true;

            return Task.FromResult(AuthConstants.EntityLimit);
        });

        // Assert
        error.Should().BeNull();
        counted.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task CheckAnonymousLimitAsync_WhenAnonymousBelowTheLimit_ReturnsNull(int count)
    {
        // Arrange
        _userMock.IsAuthenticated.Returns(false);

        // Act
        var error = await _userMock.CheckAnonymousLimitAsync(() => Task.FromResult(count));

        // Assert
        error.Should().BeNull();
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10)]
    public async Task CheckAnonymousLimitAsync_WhenAnonymousReachedTheLimit_ReturnsLimitReached(int count)
    {
        // Arrange
        _userMock.IsAuthenticated.Returns(false);

        // Act
        var error = await _userMock.CheckAnonymousLimitAsync(() => Task.FromResult(count));

        // Assert
        error.Should().Be(DomainErrors.Anonymous.LimitReached);
    }
}
