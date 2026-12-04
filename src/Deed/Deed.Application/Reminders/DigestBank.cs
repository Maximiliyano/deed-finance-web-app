
namespace Deed.Application.Reminders;

internal sealed record DigestBank(
    int Count,
    IReadOnlyList<DigestBankTotal> Totals,
    IReadOnlyList<DigestBankItem> Latest);
