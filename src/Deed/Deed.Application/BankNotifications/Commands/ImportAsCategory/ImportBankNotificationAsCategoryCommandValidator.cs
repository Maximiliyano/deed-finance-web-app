using FluentValidation;

namespace Deed.Application.BankNotifications.Commands.ImportAsCategory;

internal sealed class ImportBankNotificationAsCategoryCommandValidator : AbstractValidator<ImportBankNotificationAsCategoryCommand>
{
    public ImportBankNotificationAsCategoryCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);

        RuleFor(c => c.CategoryId)
            .GreaterThan(0);
    }
}
