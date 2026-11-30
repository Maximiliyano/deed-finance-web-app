using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Responses;
using Deed.Application.TransferRequests.Responses;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.TransferRequests;

public sealed class TransferRequestsEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/transfer-requests")
{
    private const string Uah = "UAH";
    private const string Usd = "USD";

    [Fact]
    public async Task SendAndAccept_MovesTheMoneyStepByStep()
    {
        // Arrange
        string senderId = NewUserId("sender");
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(senderId, "alice@example.com");
        HttpClient recipient = ClientFor(recipientId, "bob@example.com");
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        int recipientCapital = await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);
        await ApiHelpers.SaveSettingsAsync(recipient);

        // Act
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 300m, "Dinner");

        // Assert
        requestId.Should().BeGreaterThan(0);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(700m);
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(50m);

        // Act
        TransferRequestsResponse incoming = await ApiHelpers.GetTransferRequestsAsync(recipient);
        TransferRequestsResponse outgoing = await ApiHelpers.GetTransferRequestsAsync(sender);

        // Assert
        incoming.Outgoing.Should().BeEmpty();
        TransferRequestResponse received = incoming.Incoming.Should().ContainSingle().Subject;
        received.Id.Should().Be(requestId);
        received.Amount.Should().Be(300m);
        received.Currency.Should().Be(Uah);
        received.Note.Should().Be("Dinner");
        received.Counterparty.Should().Be("al***@example.com");
        received.SourceCapitalId.Should().BeNull();
        outgoing.Incoming.Should().BeEmpty();
        TransferRequestResponse sent = outgoing.Outgoing.Should().ContainSingle().Subject;
        sent.Counterparty.Should().Be("bo***@example.com");
        sent.SourceCapitalId.Should().Be(senderCapital);

        // Act
        HttpResponseMessage accept = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = recipientCapital });

        // Assert
        accept.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(350m);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(700m);
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().BeEmpty();
        (await ApiHelpers.GetTransferRequestsAsync(sender)).Outgoing.Should().BeEmpty();

        // Act
        HttpResponseMessage acceptAgain = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = recipientCapital });

        // Assert
        acceptAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await acceptAgain.Content.ReadAsStringAsync()).Should().Contain("TransferRequest.NotFound");
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(350m);
    }

    [Fact]
    public async Task Decline_RefundsTheSenderAndLeavesTheRecipientUntouched()
    {
        // Arrange
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(NewUserId("sender"));
        HttpClient recipient = ClientFor(recipientId);
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        int recipientCapital = await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 250m);

        // Assert
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(750m);

        // Act
        HttpResponseMessage decline = await recipient.PostAsync($"/api/transfer-requests/{requestId}/decline", null);

        // Assert
        decline.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(1000m);
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(50m);
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().BeEmpty();
        (await ApiHelpers.GetTransferRequestsAsync(sender)).Outgoing.Should().BeEmpty();

        // Act
        HttpResponseMessage declineAgain = await recipient.PostAsync($"/api/transfer-requests/{requestId}/decline", null);

        // Assert
        declineAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task Cancel_RefundsTheSenderAndTheRecipientCanNoLongerAccept()
    {
        // Arrange
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(NewUserId("sender"));
        HttpClient recipient = ClientFor(recipientId);
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        int recipientCapital = await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 400m);

        // Act
        HttpResponseMessage recipientCancel = await recipient.PostAsync($"/api/transfer-requests/{requestId}/cancel", null);

        // Assert
        recipientCancel.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(600m);

        // Act
        HttpResponseMessage cancel = await sender.PostAsync($"/api/transfer-requests/{requestId}/cancel", null);

        // Assert
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(1000m);
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().BeEmpty();

        // Act
        HttpResponseMessage accept = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = recipientCapital });

        // Assert
        accept.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(50m);
    }

    [Fact]
    public async Task Accept_ByAnotherUser_IsRejectedAndTheRequestStaysPending()
    {
        // Arrange
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(NewUserId("sender"));
        HttpClient recipient = ClientFor(recipientId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);
        int strangerCapital = await ApiHelpers.CreateCapitalAsync(stranger, Uah, 10m);
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 100m);

        // Act
        HttpResponseMessage accept = await stranger.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = strangerCapital });
        HttpResponseMessage decline = await stranger.PostAsync($"/api/transfer-requests/{requestId}/decline", null);

        // Assert
        accept.StatusCode.Should().Be(HttpStatusCode.NotFound);
        decline.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(stranger, strangerCapital)).Balance.Should().Be(10m);
        (await ApiHelpers.GetTransferRequestsAsync(stranger)).Incoming.Should().BeEmpty();
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().ContainSingle();
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(900m);
    }

    [Fact]
    public async Task Accept_IntoCapitalOfAnotherCurrency_IsRejectedAndNothingMoves()
    {
        // Arrange
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(NewUserId("sender"));
        HttpClient recipient = ClientFor(recipientId);
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        int dollarCapital = await ApiHelpers.CreateCapitalAsync(recipient, Usd, 20m);
        int hryvniaCapital = await ApiHelpers.CreateCapitalAsync(recipient, Uah, 5m);
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 100m);

        // Act
        HttpResponseMessage wrongCurrency = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = dollarCapital });

        // Assert
        wrongCurrency.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await wrongCurrency.Content.ReadAsStringAsync()).Should().Contain("TransferRequest.CurrencyMismatch");
        (await ApiHelpers.GetCapitalAsync(recipient, dollarCapital)).Balance.Should().Be(20m);
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().ContainSingle();

        // Act
        HttpResponseMessage unknownCapital = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = senderCapital });

        // Assert
        unknownCapital.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Act
        HttpResponseMessage accept = await recipient.PostAsJsonAsync($"/api/transfer-requests/{requestId}/accept", new { capitalId = hryvniaCapital });

        // Assert
        accept.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(recipient, hryvniaCapital)).Balance.Should().Be(105m);
        (await ApiHelpers.GetCapitalAsync(recipient, dollarCapital)).Balance.Should().Be(20m);
    }

    [Fact]
    public async Task Send_WithInvalidInput_IsRejectedAndNoMoneyLeavesTheCapital()
    {
        // Arrange
        string senderId = NewUserId("sender");
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(senderId);
        HttpClient recipient = ClientFor(recipientId);
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        int recipientCapital = await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);

        // Act
        HttpResponseMessage toSelf = await sender.PostAsJsonAsync("/api/transfer-requests", new { recipientUserId = senderId, sourceCapitalId = senderCapital, amount = 10m });

        // Assert
        toSelf.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await toSelf.Content.ReadAsStringAsync()).Should().Contain("TransferRequest.SelfRecipient");

        // Act
        HttpResponseMessage unknownRecipient = await sender.PostAsJsonAsync("/api/transfer-requests", new { recipientUserId = NewUserId("nobody"), sourceCapitalId = senderCapital, amount = 10m });

        // Assert
        unknownRecipient.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await unknownRecipient.Content.ReadAsStringAsync()).Should().Contain("TransferRequest.RecipientNotFound");

        // Act
        HttpResponseMessage foreignCapital = await sender.PostAsJsonAsync("/api/transfer-requests", new { recipientUserId = recipientId, sourceCapitalId = recipientCapital, amount = 10m });

        // Assert
        foreignCapital.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(recipient, recipientCapital)).Balance.Should().Be(50m);

        // Act
        HttpResponseMessage zeroAmount = await sender.PostAsJsonAsync("/api/transfer-requests", new { recipientUserId = recipientId, sourceCapitalId = senderCapital, amount = 0m });

        // Assert
        zeroAmount.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(sender, senderCapital)).Balance.Should().Be(1000m);
        (await ApiHelpers.GetTransferRequestsAsync(recipient)).Incoming.Should().BeEmpty();
    }

    [Fact]
    public async Task Close_WhenTheSourceCapitalWasDeleted_StillRefundsTheDeletedCapital()
    {
        // Arrange
        string recipientId = NewUserId("recipient");
        HttpClient sender = ClientFor(NewUserId("sender"));
        HttpClient recipient = ClientFor(recipientId);
        int senderCapital = await ApiHelpers.CreateCapitalAsync(sender, Uah, 1000m);
        await ApiHelpers.CreateCapitalAsync(recipient, Uah, 50m);
        int requestId = await ApiHelpers.SendTransferAsync(sender, recipientId, senderCapital, 200m);

        // Act
        HttpResponseMessage delete = await sender.DeleteAsync($"/api/capitals/{senderCapital}");
        HttpResponseMessage decline = await recipient.PostAsync($"/api/transfer-requests/{requestId}/decline", null);

        // Assert
        delete.IsSuccessStatusCode.Should().BeTrue();
        decline.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Capital capital = await db.Capitals.IgnoreQueryFilters().SingleAsync(c => c.Id == senderCapital);
        capital.Balance.Should().Be(1000m);
        capital.IsDeleted.Should().BeTrue();
    }
}
