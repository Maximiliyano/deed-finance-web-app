using FluentValidation;

namespace Deed.Application.Users.Queries.Search;

internal sealed class SearchUsersQueryValidator : AbstractValidator<SearchUsersQuery>
{
    internal const int MinTermLength = 3;
    internal const int MaxTermLength = 100;

    public SearchUsersQueryValidator()
    {
        RuleFor(q => q.Term)
            .NotEmpty()
            .MinimumLength(MinTermLength)
            .WithMessage($"Type at least {MinTermLength} characters.")
            .MaximumLength(MaxTermLength)
            .WithMessage($"The search must be at most {MaxTermLength} characters.");
    }
}
