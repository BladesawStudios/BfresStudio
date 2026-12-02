using System.Net;

namespace BfresStudio.Core.Tests;

/// <summary>Answers the updater's requests in GitHub's place.</summary>
internal sealed class ReleaseServer(HttpStatusCode status, byte[] body, string? changelog = null) : HttpMessageHandler
{
    public Uri? Asked { get; private set; }

    // Every address is the release but the changelog's, which is the text given, or not there without one.
    public List<Uri> Requests { get; } = [];

    public static HttpClient Answering(string json, HttpStatusCode status = HttpStatusCode.OK, string? changelog = null) => new(new ReleaseServer(status, System.Text.Encoding.UTF8.GetBytes(json), changelog));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked = request.RequestUri;
        Requests.Add(request.RequestUri!);
        if (request.RequestUri!.Host == "raw.githubusercontent.com")
            return Task.FromResult(changelog is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(changelog) });
        return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
    }
}
