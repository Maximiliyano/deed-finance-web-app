using System.Text.RegularExpressions;
using Deed.Application.Abstractions;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Constants;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using Deed.Domain.Repositories;
using FluentValidation;
using FluentValidation.Results;

namespace Deed.Application.Categories;

internal static partial class CategoryRuleBuilderExtensions
{
    private const char HexColorPrefix = '#';

    public static IRuleBuilderOptions<T, string?> MustBeCategoryIcon<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder
            .Must(icon => string.IsNullOrWhiteSpace(icon)
                || icon.Trim().Length <= ValidationConstants.MaxLengthIcon && IconPattern().IsMatch(icon.Trim()))
            .WithError(ValidationErrors.Category.InvalidIcon);

    public static IRuleBuilderOptions<T, string?> MustBeCategoryColor<T>(this IRuleBuilder<T, string?> ruleBuilder) =>
        ruleBuilder
            .Must(color => string.IsNullOrWhiteSpace(color) || IsHexColor(color.Trim()))
            .WithError(ValidationErrors.Category.InvalidColor);

    private static bool IsHexColor(string color) =>
        color.Length == ValidationConstants.MaxLengthColor
        && color[0] == HexColorPrefix
        && color[1..].All(Uri.IsHexDigit);

    [GeneratedRegex("^fa-[a-z0-9-]+$")]
    private static partial Regex IconPattern();

    public static IRuleBuilderOptionsConditions<T, int> MustBeCategoryOfType<T>(
        this IRuleBuilder<T, int> ruleBuilder,
        ICategoryRepository repository,
        CategoryType type) =>
        ruleBuilder.CustomAsync((categoryId, context, ct) => ValidateAsync(categoryId, context, repository, type, ct));

    public static IRuleBuilderOptionsConditions<T, int?> MustBeCategoryOfType<T>(
        this IRuleBuilder<T, int?> ruleBuilder,
        ICategoryRepository repository,
        CategoryType type) =>
        ruleBuilder.CustomAsync((categoryId, context, ct) => ValidateAsync(categoryId!.Value, context, repository, type, ct));

    private static async Task ValidateAsync<T>(
        int categoryId,
        ValidationContext<T> context,
        ICategoryRepository repository,
        CategoryType type,
        CancellationToken cancellationToken)
    {
        var category = await repository.GetAsync(new CategoryByIdSpecification(categoryId), cancellationToken).ConfigureAwait(false);

        if (category is null)
        {
            AddFailure(context, ValidationErrors.General.NotFound("category"));
        }
        else if (category.Type != type)
        {
            AddFailure(context, ValidationErrors.Category.InvalidType);
        }
    }

    private static void AddFailure<T>(
        ValidationContext<T> context,
        Error error) =>
        context.AddFailure(new ValidationFailure(context.PropertyPath, error.Message) { ErrorCode = error.Code });
}
