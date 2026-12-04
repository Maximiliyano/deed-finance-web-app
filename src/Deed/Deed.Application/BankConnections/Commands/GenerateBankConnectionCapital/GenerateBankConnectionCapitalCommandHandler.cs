using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Responses;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;

internal sealed class GenerateBankConnectionCapitalCommandHandler(
    IUser user,
    IBankConnectionRepository repository,
    IBankConnectionCapitalGenerator generator)
    : ICommandHandler<GenerateBankConnectionCapitalCommand, BankCapitalGenerationResponse>
{
    public async Task<Result<BankCapitalGenerationResponse>> Handle(
        GenerateBankConnectionCapitalCommand command,
        CancellationToken cancellationToken)
    {
        var connection = await repository
            .GetAsync(new BankConnectionByIdSpecification(command.Id, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (connection is null)
        {
            return Result.Failure<BankCapitalGenerationResponse>(DomainErrors.General.NotFound(nameof(connection)));
        }

        return await generator.GenerateAsync(connection, null, cancellationToken).ConfigureAwait(false);
    }
}
