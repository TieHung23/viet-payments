using System.Text;
using Microsoft.AspNetCore.Http;

namespace VietPayments.AspNetCore.Tests;

internal static class TestHttp
{
    public static DefaultHttpContext Post(string body, IServiceProvider? services = null)
    {
        var context = new DefaultHttpContext { RequestServices = services! };
        context.Request.Method = "POST";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context;
    }
}
