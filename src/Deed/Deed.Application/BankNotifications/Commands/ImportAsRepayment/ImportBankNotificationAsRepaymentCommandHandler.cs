using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Debts.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Commands.ImportAsRepayment;

internal sealed class ImportBankNotificationAsRepaymentCommandHandler(
    IUser user,
    BankNotificationConverter converter,
    IDebtRepository debtRepository,
    ICapitalRepository capitalRepository,
    BankDebtCloser closer,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportBankNotificationAsRepaymentCommand>
{
    public async Task<Result> Handle(
        ImportBankNotificationAsRepaymentCommand command,
        CancellationToken cancellationToken)
    {
        var loaded = await converter.LoadAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Errors);
        }

        var (notification, connection) = loaded.Value;

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        var debt = await debtRepository
            .GetAsync(new DebtByIdSpecification(command.DebtId, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (debt is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(debt)));
        }

        var capital = await capitalRepository.GetTrackedAsync(capitalId, user.Id, cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(capital)));
        }

        var repaid = await closer.RepayAsync(notification, capital, debt, cancellationToken).ConfigureAwait(false);

        if (!repaid.IsSuccess)
        {
            return repaid;
        }

        notification.IsRead = true;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Bank transaction {ExternalId} of {User} repaid debt {DebtId}, {Repaid} of {Amount} repaid",
            notification.ExternalId,
            user.Id,
            debt.Id,
            debt.RepaidAmount,
            debt.Amount);

        return Result.Success();
    }
}
