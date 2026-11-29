using Deed.Infrastructure.BackgroundJobs.StatementMailSync;
using FluentAssertions;
using MimeKit;

namespace Deed.Tests.Unit.BackgroundJobs;

public sealed class StatementMailRoutingTests
{
    private const string Base = "deed.statements@gmail.com";
    private const string KeyA = "A1B2C3D4E5F60718";
    private const string KeyB = "0123456789ABCDEF";

    [Fact]
    public void IsAddressedTo_NoKeyFilter_AcceptsEveryMessage()
    {
        // Arrange
        string?[] recipients = ["someone@else.org"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, null);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAddressedTo_RecipientKeyInTheSet_Accepts()
    {
        // Arrange
        string?[] recipients = [$"deed.statements+{KeyA}@gmail.com"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { KeyA });

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAddressedTo_KeyCaseDiffers_StillAccepts()
    {
        // Arrange
        string?[] recipients = [$"deed.statements+{KeyA}@gmail.com"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { "a1b2c3d4e5f60718" });

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAddressedTo_RecipientKeyOfAnotherUser_Rejects()
    {
        // Arrange
        string?[] recipients = [$"deed.statements+{KeyB}@gmail.com"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { KeyA });

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsAddressedTo_SeveralRecipientsOneMatching_Accepts()
    {
        // Arrange
        string?[] recipients = [$"deed.statements+{KeyB}@gmail.com", null, $"deed.statements+{KeyA}@gmail.com"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { KeyA });

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAddressedTo_MessageWithoutKey_Rejects()
    {
        // Arrange
        string?[] recipients = [Base, "other@example.org"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { KeyA });

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsAddressedTo_EmptyKeySet_RejectsEverything()
    {
        // Arrange
        string?[] recipients = [$"deed.statements+{KeyA}@gmail.com"];

        // Act
        var result = StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string>());

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsAddressedTo_HeadersOnlyMessage_UsesToCcAndDeliveredTo()
    {
        // Arrange
        using var message = new MimeMessage(
            new Header(HeaderId.To, "Someone <someone@else.org>"),
            new Header(HeaderId.Cc, $"deed.statements+{KeyB}@gmail.com"),
            new Header("Delivered-To", $"deed.statements+{KeyA}@gmail.com"));

        // Act
        var recipients = StatementMailMapper.Recipients(message);

        // Assert
        StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { KeyA }).Should().BeTrue();
        StatementMailRouting.IsAddressedTo(recipients, Base, new HashSet<string> { "FFFFFFFFFFFFFFFF" }).Should().BeFalse();
    }
}
