using Deed.Application.Abstractions.Messaging;
using Deed.Domain.Enums;

namespace Deed.Application.Categories.Commands.Create;

public sealed record CreateCategoryCommand(
    string Name,
    CategoryType Type,
    decimal MonthlyLimit = 0m,
    string? Icon = null,
    string? Color = null)
    : ICommand<int>;
