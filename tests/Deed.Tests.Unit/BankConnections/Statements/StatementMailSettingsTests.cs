using Deed.Application.Abstractions.Settings;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Unit.BankConnections.Statements;

public sealed class StatementMailSettingsTests
{
    private static SmtpSettings Smtp => new()
    {
        Host = "smtp.gmail.com",
        Username = "deed@gmail.com",
        Password = "smtp-password",
        FromAddress = "deed.statements@gmail.com"
    };

    [Fact]
    public void FillMissingFrom_WhenCredentialsAreEmpty_UsesSmtpValues()
    {
        // Arrange
        var settings = new StatementMailSettings { Host = "imap.gmail.com" };

        // Act
        settings.FillMissingFrom(Smtp);

        // Assert
        settings.UserName.Should().Be("deed@gmail.com");
        settings.Password.Should().Be("smtp-password");
        settings.Address.Should().Be("deed.statements@gmail.com");
        settings.IsEnabled.Should().BeTrue();
    }

    [Fact]
    public void FillMissingFrom_WhenValuesAreSet_KeepsThem()
    {
        // Arrange
        var settings = new StatementMailSettings
        {
            Host = "imap.example.org",
            UserName = "own-user",
            Password = "own-password",
            Address = "own@example.org"
        };

        // Act
        settings.FillMissingFrom(Smtp);

        // Assert
        settings.UserName.Should().Be("own-user");
        settings.Password.Should().Be("own-password");
        settings.Address.Should().Be("own@example.org");
    }

    [Fact]
    public void FillMissingFrom_WhenOnlyOneValueIsSet_FillsTheOthers()
    {
        // Arrange
        var settings = new StatementMailSettings { Host = "imap.gmail.com", Password = "own-password" };

        // Act
        settings.FillMissingFrom(Smtp);

        // Assert
        settings.UserName.Should().Be("deed@gmail.com");
        settings.Password.Should().Be("own-password");
        settings.Address.Should().Be("deed.statements@gmail.com");
    }

    [Fact]
    public void FillMissingFrom_WhenHostIsMissing_StaysDisabled()
    {
        // Arrange
        var settings = new StatementMailSettings();

        // Act
        settings.FillMissingFrom(Smtp);

        // Assert
        settings.IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void FillMissingFrom_WhenSmtpAddressIsNotAnEmail_StaysDisabled()
    {
        // Arrange
        var settings = new StatementMailSettings { Host = "imap.gmail.com" };
        var smtp = new SmtpSettings { Host = "smtp.gmail.com", Username = "u", Password = "p", FromAddress = string.Empty };

        // Act
        settings.FillMissingFrom(smtp);

        // Assert
        settings.IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void Options_WhenOnlyHostIsConfigured_ResolveWithSmtpCredentials()
    {
        // Arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["StatementMailSettings:Host"] = "imap.gmail.com",
                ["SmtpSettings:Host"] = "smtp.gmail.com",
                ["SmtpSettings:Username"] = "deed@gmail.com",
                ["SmtpSettings:Password"] = "smtp-password",
                ["SmtpSettings:FromAddress"] = "deed.statements@gmail.com"
            })
            .Build();

        var services = new ServiceCollection();
        services.Configure<SmtpSettings>(configuration.GetSection(nameof(SmtpSettings)));
        services.AddOptions<StatementMailSettings>()
            .Bind(configuration.GetSection(nameof(StatementMailSettings)))
            .PostConfigure<IOptions<SmtpSettings>>((statementMail, smtp) => statementMail.FillMissingFrom(smtp.Value));

        // Act
        var resolved = services.BuildServiceProvider().GetRequiredService<IOptions<StatementMailSettings>>().Value;

        // Assert
        resolved.IsEnabled.Should().BeTrue();
        resolved.UserName.Should().Be("deed@gmail.com");
        resolved.Address.Should().Be("deed.statements@gmail.com");
    }
}
