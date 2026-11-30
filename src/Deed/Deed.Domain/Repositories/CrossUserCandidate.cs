using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public sealed record CrossUserCandidate(BankNotification Notification, string? Email);
