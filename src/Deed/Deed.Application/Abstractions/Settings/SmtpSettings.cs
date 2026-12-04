namespace Deed.Application.Abstractions.Settings;

public sealed class SmtpSettings
{
    public required string Host { get; init; }

    public required int Port { get; init; }

    public required string Username { get; init; }

    public required string Password { get; init; }

    public required string FromAddress { get; init; }
}
