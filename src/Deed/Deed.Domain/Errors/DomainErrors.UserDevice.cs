using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class UserDevice
    {
        public static Error NotFound
            => Error.NotFound("UserDevice.NotFound", "This device was not found.");

        public static Error CurrentDevice
            => Error.BadRequest("UserDevice.CurrentDevice", "The device you are using now cannot be removed.");
    }
}
