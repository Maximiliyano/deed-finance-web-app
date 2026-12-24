using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.Transfers;

internal static class RowTransferConversion
{
    internal static Result<Transfer> Apply(
        Capital rowCapital,
        Capital other,
        decimal rowAmount,
        decimal? otherAmount,
        bool rowIsSource,
        bool keepBalances,
        string? bankExternalId)
    {
        if (rowCapital.Id == other.Id)
        {
            return Result.Failure<Transfer>(DomainErrors.HttpClient.InvalidOperation);
        }

        var source = rowIsSource ? rowCapital : other;

        if (source.OnlyForSavings)
        {
            return Result.Failure<Transfer>(DomainErrors.Capital.ForSavingsOnly);
        }

        if (!keepBalances && other.IsManaged)
        {
            return Result.Failure<Transfer>(DomainErrors.Capital.Managed);
        }

        if (otherAmount is null && other.Currency != rowCapital.Currency)
        {
            return Result.Failure<Transfer>(DomainErrors.Bank.OtherAmountRequired);
        }

        var otherSide = otherAmount ?? rowAmount;

        if (!keepBalances)
        {
            other.Balance += rowIsSource ? otherSide : -otherSide;
        }

        return Result.Success(new Transfer
        {
            Amount = rowIsSource ? rowAmount : otherSide,
            DestinationAmount = rowIsSource ? otherSide : rowAmount,
            SourceCapitalId = source.Id,
            DestinationCapitalId = rowIsSource ? other.Id : rowCapital.Id,
            BankExternalId = bankExternalId
        });
    }
}
