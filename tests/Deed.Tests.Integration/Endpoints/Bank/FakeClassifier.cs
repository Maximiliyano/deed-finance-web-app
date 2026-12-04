using System.Net;
using System.Net.Http.Json;
using Deed.Application.BankNotifications.Ai;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Endpoints.Bank;

internal sealed class FakeClassifier(Func<CategoryClassificationRequest, string?> answer) : ICategoryClassifier
{
    private readonly List<CategoryClassificationRequest> _requests = [];

    public int Calls => _requests.Count;

    public IReadOnlyList<CategoryClassificationRequest> Requests => _requests;

    public Task<string?> ClassifyAsync(
        CategoryClassificationRequest request,
        CancellationToken cancellationToken)
    {
        _requests.Add(request);

        return Task.FromResult(answer(request));
    }
}
