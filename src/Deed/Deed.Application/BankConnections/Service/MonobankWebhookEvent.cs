namespace Deed.Application.BankConnections.Service;

public sealed record MonobankWebhookEvent(
    string Account,
    BankTransaction Transaction);
