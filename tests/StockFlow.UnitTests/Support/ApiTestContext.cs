using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Api.Configuration;

namespace StockFlow.UnitTests.Support;

internal sealed class ApiTestContext : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().AddApi().BuildServiceProvider();
    private readonly MemoryStream _body = new();
    private readonly Activity _activity = new Activity("teste").SetIdFormat(ActivityIdFormat.W3C).Start();

    public ApiTestContext()
    {
        HttpContext = new DefaultHttpContext { RequestServices = _services };
        HttpContext.Request.Method = HttpMethods.Post;
        HttpContext.Response.Body = _body;
    }

    public DefaultHttpContext HttpContext { get; }

    public string TraceId => _activity.TraceId.ToString();

    public string ResponseText => System.Text.Encoding.UTF8.GetString(_body.ToArray());

    public T Resolve<T>()
        where T : notnull => _services.GetRequiredService<T>();

    public JsonElement ReadProblem(int statusCode, string code)
    {
        var problem = JsonDocument.Parse(_body.ToArray()).RootElement;

        Assert.Equal(statusCode, HttpContext.Response.StatusCode);
        Assert.StartsWith("application/problem+json", HttpContext.Response.ContentType, StringComparison.Ordinal);
        Assert.Equal(statusCode, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(TraceId, problem.GetProperty("traceId").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("detail").GetString()));

        return problem;
    }

    public void Dispose()
    {
        _activity.Dispose();
        _body.Dispose();
        _services.Dispose();
    }
}
