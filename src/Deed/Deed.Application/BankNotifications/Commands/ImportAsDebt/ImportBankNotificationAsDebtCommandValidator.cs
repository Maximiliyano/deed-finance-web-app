using FluentValidation;

namespace Deed.Application.BankNotifications.Commands.ImportAsDebt;

internal sealed class ImportBankNotificationAsDebtCommandValidator : AbstractValidator<ImportBankNotificationAsDebtCommand>
{
    public ImportBankNotificationAsDebtCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);
    }
}
