using System.Globalization;
using System.Net;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.UserDevices.Specifications;
using Deed.Application.UserSettings;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.UserDevices.Commands.Record;

internal sealed class RecordUserDeviceCommandHandler(
    IUser user,
    IUserDeviceRepository repository,
    IUserSettingsRepository settingsRepository,
    IEmailService emailService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<RecordUserDeviceCommand>
{
    internal static readonly TimeSpan TouchInterval = TimeSpan.FromMinutes(10);

    private const int MaxUserAgentLength = 512;
    private const int MaxLabelLength = 128;
    private const string NotificationSubject = "Deed — New sign-in from a new device";

    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(5);

    public async Task<Result> Handle(
        RecordUserDeviceCommand command,
        CancellationToken cancellationToken)
    {
        var deviceKey = UserDeviceKey.HashOrNull(command.DeviceId);

        if (!user.IsAuthenticated || deviceKey is null)
        {
            return Result.Success();
        }

        var now = dateTimeProvider.UtcNow;
        var userAgent = Truncate(command.UserAgent, MaxUserAgentLength);
        var label = Truncate(UserAgentParser.Describe(userAgent), MaxLabelLength);
        var ipAddress = IpAddressMasker.Mask(command.IpAddress);

        var existing = await repository
            .GetAsync(new UserDeviceByKeySpecification(user.Id, deviceKey), cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (now - existing.LastSeenAt < TouchInterval)
            {
                return Result.Success();
            }

            existing.LastSeenAt = now;
            existing.UserAgent = userAgent;
            existing.Label = label;
            existing.IpAddress = ipAddress;

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return Result.Success();
        }

        var hasOtherDevices = await repository
            .AnyAsync(new UserDevicesByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false);

        repository.Create(new UserDevice
        {
            DeviceKey = deviceKey,
            Label = label,
            UserAgent = userAgent,
            IpAddress = ipAddress,
            FirstSeenAt = now,
            LastSeenAt = now,
            IsAcknowledged = !hasOtherDevices,
            CreatedBy = user.Id
        });

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("New device {Label} recorded for {User}", label, user.Id);

        if (hasOtherDevices)
        {
            await NotifyAsync(label, ipAddress, now, cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }

    private async Task NotifyAsync(
        string label,
        string? ipAddress,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        try
        {
            var settings = await settingsRepository.GetAsync(user.Id, cancellationToken).ConfigureAwait(false);

            if (settings is not { EmailNotificationsEnabled: true } || string.IsNullOrWhiteSpace(settings.Email))
            {
                return;
            }

            var zone = UserTimeZone.Resolve(settings.TimeZoneId);
            var local = TimeZoneInfo.ConvertTime(now, zone);

            var html = $"""
                <h2>New sign-in to Deed</h2>
                <p><strong>{WebUtility.HtmlEncode(label)}</strong>{(string.IsNullOrEmpty(ipAddress) ? string.Empty : ", " + WebUtility.HtmlEncode(ipAddress))}, {local.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture)} ({WebUtility.HtmlEncode(zone.Id)})</p>
                <p>If this was you, no action is needed. If it was not, remove the device in your profile under Session activity and change your password.</p>
                <br/>
                <p style="color:#888;font-size:12px">This is an automated alert from Deed Finance.</p>
                """;

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(NotificationTimeout);

            await emailService.SendAsync(settings.Email, NotificationSubject, html, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            Log.Warning(ex, "Failed to send the new device e-mail for user {User}", user.Id);
        }
    }

    private static string Truncate(
        string? value,
        int maxLength)
    {
        var text = value?.Trim() ?? string.Empty;

        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
