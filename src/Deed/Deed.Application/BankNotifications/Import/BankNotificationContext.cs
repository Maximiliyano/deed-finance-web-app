using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

internal sealed record BankNotificationContext(
    BankNotification Notification,
    BankConnection Connection);
