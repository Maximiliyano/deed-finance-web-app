using Deed.Domain.Enums;

namespace Deed.Application.Categories.Requests;

public sealed record CreateCategoryRequest(
    string Name,
    CategoryType Type,
    decimal MonthlyLimit = 0m,
    string? Icon = null,
    string? Color = null);
