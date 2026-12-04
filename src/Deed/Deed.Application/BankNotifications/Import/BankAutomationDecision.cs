using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

public sealed record BankAutomationDecision(
    Result? Terminal,
    int? CategoryId)
{
    public static BankAutomationDecision Continue { get; } = new(null, null);

    public static BankAutomationDecision Done { get; } = new(Result.Success(), null);

    public static BankAutomationDecision WithCategory(int categoryId)
        => new(null, categoryId);

    public static BankAutomationDecision Stop(Result failure)
        => new(failure, null);
}
