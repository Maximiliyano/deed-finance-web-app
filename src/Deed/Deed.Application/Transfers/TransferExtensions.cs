using Deed.Domain.Entities;

namespace Deed.Application.Transfers;

internal static class TransferExtensions
{
    internal static Capital? OtherSide(
        this Transfer transfer,
        Capital capital)
        => transfer.SourceCapitalId == capital.Id ? transfer.DestinationCapital : transfer.SourceCapital;
}
