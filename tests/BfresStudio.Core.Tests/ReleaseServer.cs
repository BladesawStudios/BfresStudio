using System.Net;

namespace BfresStudio.Core.Tests;

/// <summary>Answers the updater's requests in GitHub's place.</summary>
internal sealed class ReleaseServer(HttpStatusCode status, byte[] body) : HttpMessageHandler
{
    public Uri? Asked { get; private set; }

    public static HttpClient Answering(string json, HttpStatusCode status = HttpStatusCode.OK) => new(new ReleaseServer(status, System.Text.Encoding.UTF8.GetBytes(json)));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked = request.RequestUri;
        return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
    }
}
