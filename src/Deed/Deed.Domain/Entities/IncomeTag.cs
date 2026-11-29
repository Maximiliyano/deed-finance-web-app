namespace Deed.Domain.Entities;

public sealed class IncomeTag : Entity, ITagLink
{
    public Income Income { get; init; } = null!;

    public int TagId { get; set; }

    public Tag Tag { get; init; } = null!;

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}
