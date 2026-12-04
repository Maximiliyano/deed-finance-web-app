using System.Text.Json;
using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankConnections.Commands.ReceiveMonobankWebhook;

public sealed record ReceiveMonobankWebhookCommand(
    string Key,
    JsonElement Payload) : ICommand;
