using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Application.Tags;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Incomes.Commands.Create;

internal sealed class CreateIncomeCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    IIncomeRepository incomeRepository,
    ITagRepository tagRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateIncomeCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateIncomeCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => incomeRepository.CountAsync(new IncomesByQuerySpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var capital = await capitalRepository.GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id), cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (capital.IsManaged)
        {
            return Result.Failure<int>(DomainErrors.Capital.Managed);
        }

        var income = command.ToEntity();

        await TagLinkSynchronizer
            .SyncAsync(income.Tags, TagLinkSynchronizer.Normalize(command.TagNames ?? []), tagRepository, tag => new IncomeTag { Income = income, Tag = tag }, cancellationToken)
            .ConfigureAwait(false);

        capital.Balance += command.Amount;

        incomeRepository.Create(income);

        capitalRepository.Update(capital);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Income {Id} successfully created", income.Id);

        return Result.Success(income.Id);
    }
}
