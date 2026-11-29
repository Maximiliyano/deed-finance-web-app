using Deed.Domain.Enums;

namespace Deed.Domain.Entities;

public sealed class Category : Entity, IAuditableEntity, ISoftDeletableEntity
{
    public Category(int id)
         : base(id)
    {
    }

    public Category()
    {
    }

    public required string Name { get; set; }

    public required CategoryType Type { get; set; }

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public decimal MonthlyLimit { get; set; }

    public ICollection<Expense> Expenses { get; init; } = [];

    public ICollection<Income> Incomes { get; init; } = [];

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}
