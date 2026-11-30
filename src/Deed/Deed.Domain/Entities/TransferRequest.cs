using System.ComponentModel.DataAnnotations;
using Deed.Domain.Enums;

namespace Deed.Domain.Entities;

public sealed class TransferRequest : Entity, IAuditableEntity
{
    public TransferRequest() { }

    public TransferRequest(int id) : base(id) { }

    public required string RecipientUserId { get; set; }

    public string? SenderLabel { get; set; }

    public string? RecipientLabel { get; set; }

    public required int SourceCapitalId { get; set; }

    public required decimal Amount { get; set; }

    public required CurrencyType Currency { get; set; }

    public string? Note { get; set; }

    public TransferRequestStatus Status { get; set; }

    public int? DestinationCapitalId { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
