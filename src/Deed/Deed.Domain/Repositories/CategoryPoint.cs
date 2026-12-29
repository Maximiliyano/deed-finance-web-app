using Deed.Domain.Enums;

namespace Deed.Domain.Repositories;

public sealed record CategoryPoint(
    int CategoryId,
    string CategoryName,
    CurrencyType Currency,
    DateTimeOffset PaymentDate,
    decimal Amount);
