using System.Net;
using System.Net.Http;

namespace ZaptecMonitor.Tests;

/// <summary>Answers HTTP requests from the test instead of the network, and remembers them.</summary>
internal sealed class FakeHttp(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<(HttpMethod Method, string Url)> Requests { get; } = [];

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add((request.Method, request.RequestUri!.AbsoluteUri));
        var response = answer(request);
        response.RequestMessage = request;
        return Task.FromResult(response);
    }
}
