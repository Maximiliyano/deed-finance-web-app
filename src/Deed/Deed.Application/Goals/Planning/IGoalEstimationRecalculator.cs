using Deed.Domain.Entities;

namespace Deed.Application.Goals.Planning;

public interface IGoalEstimationRecalculator
{
    Task<int> RecalculateAsync(
        Goal goal,
        string userId,
        CancellationToken cancellationToken);
}
