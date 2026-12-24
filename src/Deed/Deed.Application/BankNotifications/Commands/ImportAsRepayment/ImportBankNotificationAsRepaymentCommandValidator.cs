using FluentValidation;

namespace Deed.Application.BankNotifications.Commands.ImportAsRepayment;

internal sealed class ImportBankNotificationAsRepaymentCommandValidator : AbstractValidator<ImportBankNotificationAsRepaymentCommand>
{
    public ImportBankNotificationAsRepaymentCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);

        RuleFor(c => c.DebtId)
            .GreaterThan(0);
    }
}
