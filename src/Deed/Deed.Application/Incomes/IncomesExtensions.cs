using Deed.Application.BankNotifications.Responses;
using Deed.Application.Incomes.Commands.Create;
using Deed.Application.Incomes.Responses;
using Deed.Domain.Entities;

namespace Deed.Application.Incomes;

internal static class IncomesExtensions
{
    internal static IncomeResponse ToResponse(
        this Income i,
        IReadOnlyDictionary<string, BankRowInfo>? bank = null)
        => new(
            i.Id,
            i.CapitalId,
            i.CategoryId,
            i.Amount,
            i.PaymentDate,
            i.Purpose,
            [.. i.Tags.Select(t => t.Tag.Name)],
            i.BankExternalId is { } externalId && bank is not null && bank.TryGetValue(externalId, out var info) ? info : null);

    internal static IEnumerable<IncomeResponse> ToResponses(
        this IEnumerable<Income> entities,
        IReadOnlyDictionary<string, BankRowInfo>? bank = null)
        => entities.Select(e => e.ToResponse(bank));

    internal static Income ToEntity(this CreateIncomeCommand command)
        => new()
        {
            Amount = command.Amount,
            Purpose = command.Purpose,
            CategoryId = command.CategoryId,
            CapitalId = command.CapitalId,
            PaymentDate = command.PaymentDate
        };
}
