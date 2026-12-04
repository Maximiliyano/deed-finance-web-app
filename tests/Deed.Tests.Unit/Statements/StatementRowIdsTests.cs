using Deed.Application.Statements;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class StatementRowIdsTests
{
    private static readonly DateTimeOffset Date = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SameRows_GiveTheSameIdsEveryTime()
    {
        // Arrange
        StatementRow[] rows = [new(Date, "*1234", "Salary", 30000m, "UAH", 31000m)];

        // Act
        var first = StatementRowIds.Create(rows);
        var second = StatementRowIds.Create(rows);

        // Assert
        first.Should().Equal(second);
        first[0].Should().StartWith("pdf:").And.HaveLength("pdf:".Length + 24);
    }

    [Fact]
    public void Create_WhitespaceAndCaseOfTheDescription_DoNotChangeTheId()
    {
        // Act
        var a = StatementRowIds.Create([new(Date, "*1", "Silpo  Kyiv", -10m, null, null)]);
        var b = StatementRowIds.Create([new(Date, "*1", "silpo kyiv ", -10m, null, null)]);

        // Assert
        a.Should().Equal(b);
    }

    [Fact]
    public void Create_AnyDifferingField_ChangesTheId()
    {
        // Arrange
        var baseline = StatementRowIds.Create([new(Date, "*1", "Shop", -10m, "UAH", 100m)])[0];

        // Act
        var ids = new[]
        {
            StatementRowIds.Create([new(Date.AddMinutes(1), "*1", "Shop", -10m, "UAH", 100m)])[0],
            StatementRowIds.Create([new(Date, "*2", "Shop", -10m, "UAH", 100m)])[0],
            StatementRowIds.Create([new(Date, "*1", "Shop 2", -10m, "UAH", 100m)])[0],
            StatementRowIds.Create([new(Date, "*1", "Shop", -11m, "UAH", 100m)])[0],
            StatementRowIds.Create([new(Date, "*1", "Shop", -10m, "USD", 100m)])[0],
            StatementRowIds.Create([new(Date, "*1", "Shop", -10m, "UAH", 90m)])[0]
        };

        // Assert
        ids.Should().OnlyContain(id => id != baseline);
        ids.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Create_IdenticalRowsInOneStatement_GetNumberedIds()
    {
        // Arrange
        var row = new StatementRow(Date, "*1", "Coffee", -50m, "UAH", null);

        // Act
        var ids = StatementRowIds.Create([row, row, row]);

        // Assert
        ids.Should().OnlyHaveUniqueItems();
        ids[1].Should().Be($"{ids[0]}-2");
        ids[2].Should().Be($"{ids[0]}-3");
    }
}
