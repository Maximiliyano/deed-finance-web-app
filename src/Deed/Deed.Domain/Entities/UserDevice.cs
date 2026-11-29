namespace Deed.Domain.Entities;

public sealed class UserDevice : Entity, IAuditableEntity, ISoftDeletableEntity
{
    public UserDevice() { }

    public UserDevice(int id) : base(id) { }

    public required string DeviceKey { get; set; }

    public string Label { get; set; } = string.Empty;

    public string UserAgent { get; set; } = string.Empty;

    public string? IpAddress { get; set; }

    public DateTimeOffset FirstSeenAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public bool IsAcknowledged { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? UpdatedAt { get; init; }

    public string? UpdatedBy { get; init; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}
