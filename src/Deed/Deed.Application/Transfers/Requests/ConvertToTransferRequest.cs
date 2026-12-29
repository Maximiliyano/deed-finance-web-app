namespace Deed.Application.Transfers.Requests;

public sealed record ConvertToTransferRequest(
    int CapitalId,
    decimal? OtherAmount = null,
    bool KeepBalances = false);
