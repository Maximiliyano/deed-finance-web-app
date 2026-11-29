using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;

public sealed record GenerateBankConnectionCapitalCommand(int Id) : ICommand<int>;
