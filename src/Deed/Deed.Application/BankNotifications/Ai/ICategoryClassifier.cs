namespace Deed.Application.BankNotifications.Ai;

public interface ICategoryClassifier
{
    Task<string?> ClassifyAsync(
        CategoryClassificationRequest request,
        CancellationToken cancellationToken);
}
