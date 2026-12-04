using Deed.Application.AdminUsers.Queries.GetAll;
using FluentAssertions;

namespace Deed.Tests.Unit.AdminUsers;

public sealed class GetAdminUsersQueryValidatorTests
{
    private readonly GetAdminUsersQueryValidator _validator = new();

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 20)]
    [InlineData(1, 100)]
    public void Validate_ValidPaging_Passes(
        int page,
        int pageSize)
    {
        // Arrange
        var query = new GetAdminUsersQuery(page, pageSize, "ann");

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Validate_InvalidPaging_Fails(
        int page,
        int pageSize)
    {
        // Arrange
        var query = new GetAdminUsersQuery(page, pageSize);

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Validate_TooLongSearch_Fails()
    {
        // Arrange
        var query = new GetAdminUsersQuery(Search: new string('a', GetAdminUsersQueryValidator.MaxSearchLength + 1));

        // Act
        var result = _validator.Validate(query);

        // Assert
        result.IsValid.Should().BeFalse();
    }
}
