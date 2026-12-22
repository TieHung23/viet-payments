using System.Net;
using System.Text;

namespace VietPayments.VnPay.Tests;

// Records the last request and answers with a fixed response, so no test touches the network.
internal sealed class FakeHttpHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
{
    public HttpRequestMessage? Request { get; private set; }

    public string? RequestBody { get; private set; }

    public static FakeHttpHandler Json(HttpStatusCode status, string body) =>
        new(() => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Request = request;
        RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return respond();
    }
}
