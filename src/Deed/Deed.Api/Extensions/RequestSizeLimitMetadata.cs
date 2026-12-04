using Microsoft.AspNetCore.Http.Metadata;

namespace Deed.Api.Extensions;

internal sealed class RequestSizeLimitMetadata(long maxBytes) : IRequestSizeLimitMetadata
{
    public long? MaxRequestBodySize { get; } = maxBytes;
}
