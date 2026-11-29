namespace Deed.Domain.Entities;

public sealed class Expense
    : Entity, IAuditableEntity, ISoftDeletableEntity
{
    public Expense(int id)
        : base(id)
    {
    }

    public Expense()
    {
    }

    public required decimal Amount { get; set; }

    public required DateTimeOffset PaymentDate { get; set; }

    public Category Category { get; init; } = null!;

    public required int CategoryId { get; set; }

    public Capital? Capital { get; init; }

    public required int CapitalId { get; set; }

    public string? Purpose { get; set; }

    public string? BankExternalId { get; set; }

    public decimal? MeterReading { get; set; }

    public int? UtilityBillId { get; set; }

    public UtilityBill? UtilityBill { get; init; }

    public List<ExpenseTag> Tags { get; init; } = [];

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}
