using FluentValidation;

namespace Deed.Application.BankNotifications.Commands.ImportAsTransfer;

internal sealed class ImportBankNotificationAsTransferCommandValidator : AbstractValidator<ImportBankNotificationAsTransferCommand>
{
    public ImportBankNotificationAsTransferCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);

        RuleFor(c => c.CapitalId)
            .GreaterThan(0);

        RuleFor(c => c.Amount)
            .GreaterThan(0)
            .When(c => c.Amount is not null);
    }
}
