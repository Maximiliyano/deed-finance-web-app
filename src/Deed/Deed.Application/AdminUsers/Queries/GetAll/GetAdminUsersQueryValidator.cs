using FluentValidation;

namespace Deed.Application.AdminUsers.Queries.GetAll;

internal sealed class GetAdminUsersQueryValidator : AbstractValidator<GetAdminUsersQuery>
{
    internal const int MaxPageSize = 100;
    internal const int MaxSearchLength = 100;

    public GetAdminUsersQueryValidator()
    {
        RuleFor(q => q.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(q => q.PageSize)
            .InclusiveBetween(1, MaxPageSize);

        RuleFor(q => q.Search)
            .MaximumLength(MaxSearchLength)
            .WithMessage($"The search must be at most {MaxSearchLength} characters.");
    }
}
