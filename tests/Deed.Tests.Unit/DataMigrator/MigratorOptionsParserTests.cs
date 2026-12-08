using Deed.DataMigrator;
using FluentAssertions;

namespace Deed.Tests.Unit.DataMigrator;

public sealed class MigratorOptionsParserTests
{
    [Fact]
    public void Parse_AllOptions_ReturnsThem()
    {
        // Arrange
        string[] args =
        [
            "--source", "Server=a",
            "--target=Host=b; Database=c",
            "--dry-run",
            "--truncate-target",
            "--skip-migrate",
            "--batch-size", "250"
        ];

        // Act
        var options = MigratorOptionsParser.Parse(args);

        // Assert
        options.Should().NotBeNull();
        options!.Source.Should().Be("Server=a");
        options.Target.Should().Be("Host=b; Database=c");
        options.DryRun.Should().BeTrue();
        options.TruncateTarget.Should().BeTrue();
        options.SkipMigrate.Should().BeTrue();
        options.BatchSize.Should().Be(250);
    }

    [Fact]
    public void Parse_NoOptionalOptions_UsesDefaults()
    {
        // Arrange
        string[] args = ["--source", "a", "--target", "b"];

        // Act
        var options = MigratorOptionsParser.Parse(args);

        // Assert
        options.Should().NotBeNull();
        options!.DryRun.Should().BeFalse();
        options.TruncateTarget.Should().BeFalse();
        options.SkipMigrate.Should().BeFalse();
        options.BatchSize.Should().Be(1000);
    }

    [Theory]
    [InlineData("--dryrun")]
    [InlineData("--truncate")]
    [InlineData("--unknown=1")]
    [InlineData("dry-run")]
    public void Parse_UnknownOrMalformedOption_ReturnsNull(string argument)
    {
        // Arrange
        string[] args = ["--source", "a", "--target", "b", argument];

        // Act
        var options = MigratorOptionsParser.Parse(args);

        // Assert
        options.Should().BeNull();
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    public void Parse_InvalidBatchSize_ReturnsNull(string batchSize)
    {
        // Arrange
        string[] args = ["--source", "a", "--target", "b", "--batch-size", batchSize];

        // Act
        var options = MigratorOptionsParser.Parse(args);

        // Assert
        options.Should().BeNull();
    }

    [Fact]
    public void Parse_ValueOptionWithoutValue_ReturnsNull()
    {
        // Arrange
        string[] args = ["--source", "a", "--target", "b", "--batch-size"];

        // Act
        var options = MigratorOptionsParser.Parse(args);

        // Assert
        options.Should().BeNull();
    }
}
