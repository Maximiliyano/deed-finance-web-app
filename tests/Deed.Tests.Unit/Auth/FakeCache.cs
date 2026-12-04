using System.Net;
using Deed.Application.Abstractions.Caching;
using FluentAssertions;

namespace Deed.Tests.Unit.Auth;

internal sealed class FakeCache : ICacheService
{
    private readonly Dictionary<string, object?> _values = [];

    public Dictionary<string, TimeSpan> Lifetimes { get; } = [];

    public Task<T?> GetAsync<T>(
        string key,
        CancellationToken ct = default) =>
        Task.FromResult(_values.TryGetValue(key, out var value) ? (T?)value : default);

    public Task SetAsync<T>(
        string key,
        T value,
        TimeSpan expiration,
        CancellationToken ct = default)
    {
        _values[key] = value;
        Lifetimes[key] = expiration;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(
        string key,
        CancellationToken ct = default)
    {
        _values.Remove(key);
        return Task.CompletedTask;
    }
}
