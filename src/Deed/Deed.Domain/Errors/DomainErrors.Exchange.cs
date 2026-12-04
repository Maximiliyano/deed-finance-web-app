using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Exchange
    {
        public static Error RateNotFound
            => Error.BadRequest("Exchange.RateNotFound", "No exchange rate is available to convert between these currencies.");
    }
}
