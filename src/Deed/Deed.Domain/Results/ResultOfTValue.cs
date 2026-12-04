namespace Deed.Domain.Results;

public class Result<TValue> : Result
{
    protected internal Result(
        TValue value,
        bool isSuccess,
        IList<Error> errors)
        : base(isSuccess, errors)
    {
        Value = value;
    }

    public static implicit operator Result<TValue>(TValue value) => Success(value);

    public static new Result<TValue> Failure(IList<Error> errors) => new(default!, false, errors);

    public TValue Value { get; }
}
