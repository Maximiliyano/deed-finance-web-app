namespace Deed.Application.Dashboard.Responses;

public sealed record CategoryAmountResponse(
    int CategoryId,
    string Name,
    decimal Amount,
    decimal Percentage);
