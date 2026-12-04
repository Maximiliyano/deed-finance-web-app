using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.Categories.Specifications;

internal sealed class CategoryByNameSpecification(
    string name,
    CategoryType type,
    int? excludeId = null)
    : BaseSpecification<Category>(c => c.Name == name && c.Type == type && (excludeId == null || c.Id != excludeId));
