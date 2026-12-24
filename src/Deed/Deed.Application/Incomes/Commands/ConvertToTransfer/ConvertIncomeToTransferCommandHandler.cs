using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Incomes.Specifications;
using Deed.Application.Transfers;
using Deed.Application.Transfers.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Incomes.Commands.ConvertToTransfer;

internal sealed class ConvertIncomeToTransferCommandHandler(
    IUser user,
    IIncomeRepository incomeRepository,
    ICapitalRepository capitalRepository,
    ITransferRepository transferRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ConvertIncomeToTransferCommand, int>
{
    public async Task<Result<int>> Handle(
        ConvertIncomeToTransferCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => transferRepository.CountAsync(new TransfersByUserSpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var income = await incomeRepository
            .GetAsync(new IncomeByIdSpecification(command.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (income is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(income)));
        }

        var rowCapital = await capitalRepository.GetTrackedAsync(income.CapitalId, user.Id, cancellationToken).ConfigureAwait(false);

        if (rowCapital is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("capital"));
        }

        var other = await capitalRepository.GetTrackedAsync(command.CapitalId, user.Id, cancellationToken).ConfigureAwait(false);

        if (other is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("capital"));
        }

        var built = RowTransferConversion.Apply(
            rowCapital,
            other,
            income.Amount,
            command.OtherAmount,
            false,
            command.KeepBalances,
            income.BankExternalId);

        if (!built.IsSuccess)
        {
            return Result.Failure<int>(built.Errors);
        }

        incomeRepository.Delete(income);
        transferRepository.Create(built.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Income {IncomeId} converted to transfer {TransferId} from capital {Capital} (keep balances: {Keep})",
            income.Id,
            built.Value.Id,
            other.Id,
            command.KeepBalances);

        return Result.Success(built.Value.Id);
    }
}
