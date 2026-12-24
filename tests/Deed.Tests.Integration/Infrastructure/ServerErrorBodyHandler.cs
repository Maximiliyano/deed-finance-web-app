namespace Deed.Tests.Integration.Infrastructure;

internal sealed class ServerErrorBodyHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);

        if ((int)response.StatusCode < 500)
        {
            return response;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken);

        throw new HttpRequestException(
            $"{request.Method} {request.RequestUri?.AbsolutePath} answered {(int)response.StatusCode}: {body}",
            null,
            response.StatusCode);
    }
}
