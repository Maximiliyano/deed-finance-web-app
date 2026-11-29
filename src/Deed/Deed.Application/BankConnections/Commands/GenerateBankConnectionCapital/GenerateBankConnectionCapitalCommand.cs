using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankConnections.Responses;

namespace Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;

public sealed record GenerateBankConnectionCapitalCommand(int Id) : ICommand<BankCapitalGenerationResponse>;
