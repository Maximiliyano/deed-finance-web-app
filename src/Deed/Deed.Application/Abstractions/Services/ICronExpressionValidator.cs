namespace Deed.Application.Abstractions.Services;

public interface ICronExpressionValidator
{
    bool IsValid(string? expression);
}
