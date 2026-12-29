using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BudgetEstimations.Specifications;

internal sealed class BudgetEstimationsToConvertSpecification : BaseSpecification<BudgetEstimation>
{
    public BudgetEstimationsToConvertSpecification(
        int capitalId,
        CurrencyType currency,
        string createdBy)
        : base(e =>
            e.CapitalId == capitalId &&
            e.BudgetCurrency != currency &&
            e.CreatedBy == createdBy)
    {
        Tracking = true;
    }
}
