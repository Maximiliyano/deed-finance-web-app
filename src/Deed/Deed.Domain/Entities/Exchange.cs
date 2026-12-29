namespace Deed.Domain.Entities;

public sealed class Exchange
    : Entity, IAuditableEntity, ISoftDeletableEntity
{
    public Exchange(int id)
        : base(id)
    {
    }

    public Exchange()
    {
    }

    public required string NationalCurrencyCode { get; init; }

    public required string TargetCurrencyCode { get; init; }

    public required decimal Buy { get; set; }

    public required decimal Sale { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}
