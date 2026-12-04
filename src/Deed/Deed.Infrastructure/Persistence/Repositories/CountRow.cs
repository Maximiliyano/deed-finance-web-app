using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class CountRow
{
    public string UserId { get; init; } = string.Empty;

    public int Kind { get; init; }
}
