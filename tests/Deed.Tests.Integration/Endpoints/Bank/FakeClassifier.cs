using Deed.Application.BankNotifications.Ai;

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
