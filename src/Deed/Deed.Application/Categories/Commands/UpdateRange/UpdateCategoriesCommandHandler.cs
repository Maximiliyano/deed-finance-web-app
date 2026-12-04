using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Categories.Commands.UpdateRange;

public sealed class UpdateCategoriesCommandHandler(
    ICategoryRepository repository,
    IUnitOfWork unitOfWork,
    ICacheService cache) : ICommandHandler<UpdateCategoriesCommand>
{
    public async Task<Result> Handle(
        UpdateCategoriesCommand request,
        CancellationToken cancellationToken)
    {
        var ids = request.Requests.Select(r => r.Id).ToList();
        var categories = await repository.GetAllAsync(new CategoriesByQuerySpecification(ids, tracking: true), cancellationToken).ConfigureAwait(false);
        if (!categories.Any())
        {
            return Result.Failure(DomainErrors.General.NotFound("category"));
        }
        foreach (var updatedCategory in request.Requests)
        {
            var selectedCategory = categories.FirstOrDefault(c => c.Id.Equals(updatedCategory.Id));
            if (selectedCategory == null)
            {
                continue;
            }

            selectedCategory.Name = updatedCategory.Name ?? selectedCategory.Name;
            selectedCategory.Type = updatedCategory.Type ?? selectedCategory.Type;
            selectedCategory.Name = updatedCategory.Name ?? selectedCategory.Name;
            selectedCategory.MonthlyLimit = updatedCategory.MonthlyLimit ?? selectedCategory.MonthlyLimit;
            selectedCategory.Icon = CategoryExtensions.NormalizeIcon(updatedCategory.Icon);
            selectedCategory.Color = CategoryExtensions.NormalizeColor(updatedCategory.Color);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await cache.RemoveCategoriesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
