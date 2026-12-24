using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StockFlow.Api.Configuration;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Api;

public sealed class ApiConfigurationTests : IDisposable
{
    private readonly ApiTestContext _context = new();

    public void Dispose() => _context.Dispose();

    [Fact]
    public void AddApi_RequestBody_IsLimitedTo64Kilobytes() =>
        Assert.Equal(65_536, _context.Resolve<IOptions<KestrelServerOptions>>().Value.Limits.MaxRequestBodySize);

    [Fact]
    public void AddApi_JsonFailures_NeverExposeTheOriginalMessage() =>
        Assert.False(_context.Resolve<IOptions<JsonOptions>>().Value.AllowInputFormatterExceptionMessages);

    [Fact]
    public void AddApi_BindingFailures_UseMessagesInPortuguese()
    {
        var messages = _context.Resolve<IOptions<MvcOptions>>().Value.ModelBindingMessageProvider;

        Assert.Equal("Valor inválido ou em formato incorreto.", messages.AttemptedValueIsInvalidAccessor("abc", "isActive"));
        Assert.Equal("Informe o corpo da requisição.", messages.MissingRequestBodyRequiredValueAccessor());
    }

    [Fact]
    public void AddApi_DatabaseCheck_IsReadinessWithTimeout()
    {
        var check = Assert.Single(_context.Resolve<IOptions<HealthCheckServiceOptions>>().Value.Registrations);

        Assert.Equal("database", check.Name);
        Assert.Equal(["ready"], check.Tags);
        Assert.Equal(HealthStatus.Unhealthy, check.FailureStatus);
        Assert.Equal(TimeSpan.FromSeconds(6), check.Timeout);
    }

    [Theory]
    [InlineData(404, "route_not_found")]
    [InlineData(405, "method_not_allowed")]
    [InlineData(415, "unsupported_media_type")]
    public async Task WriteStatusCodeAsync_EmptyResponse_BecomesProblem(int statusCode, string code)
    {
        _context.HttpContext.Response.StatusCode = statusCode;
        _context.HttpContext.Request.Headers.Accept = "text/html";

        await ProblemResponse.WriteStatusCodeAsync(_context.HttpContext);

        Assert.False(_context.ReadProblem(statusCode, code).TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData(400, "Requisição inválida")]
    [InlineData(404, "Não encontrado")]
    [InlineData(405, "Método não permitido")]
    [InlineData(409, "Conflito com o estado atual")]
    [InlineData(413, "Corpo da requisição grande demais")]
    [InlineData(415, "Formato não suportado")]
    [InlineData(418, "Requisição inválida")]
    [InlineData(500, "Erro interno")]
    [InlineData(502, "Falha no provedor externo")]
    [InlineData(503, "Erro interno")]
    [InlineData(504, "Tempo esgotado no provedor externo")]
    public void TitleFor_EachStatus_DescribesTheFailure(int statusCode, string title) =>
        Assert.Equal(title, ProblemDefaults.TitleFor(statusCode));

    [Theory]
    [InlineData(418, "validation_error")]
    [InlineData(503, "internal_error")]
    public void CodeFor_UnlistedStatus_UsesTheFamilyDefault(int statusCode, string code) =>
        Assert.Equal(code, ProblemDefaults.CodeFor(statusCode));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EnsureDatabaseConfigured_Missing_NamesOnlyTheKey(string? connectionString)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => CreateApplication(connectionString).EnsureDatabaseConfigured());

        Assert.Contains("ConnectionStrings__DefaultConnection", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureDatabaseConfigured_Present_DoesNotConnect() =>
        CreateApplication("Server=127.0.0.1,1;Database=Inexistente").EnsureDatabaseConfigured();

    private static WebApplication CreateApplication(string? connectionString)
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = connectionString });

        return builder.Build();
    }
}
