using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using StockFlow.Api.Configuration;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Api;

public sealed class InvalidRequestResponseFactoryTests : IDisposable
{
    private readonly ApiTestContext _context = new();
    private readonly ModelStateDictionary _modelState = new();

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData("$", "body")]
    [InlineData("", "body")]
    [InlineData("$.unitPrice", "unitPrice")]
    [InlineData("$.items[0].quantity", "items[0].quantity")]
    [InlineData("Items[2].ProductId", "items[2].productId")]
    [InlineData("CustomerId", "customerId")]
    [InlineData("page", "page")]
    public async Task Create_AnyKey_UsesTheJsonFieldName(string key, string field)
    {
        _modelState.AddModelError(key, "Mensagem própria.");

        var errors = await ExecuteAsync();

        Assert.Equal("Mensagem própria.", Assert.Single(errors[field]));
    }

    [Theory]
    [InlineData("$", "body", "O corpo da requisição deve ser um objeto JSON válido.")]
    [InlineData("$.sku", "sku", "Campo desconhecido, repetido ou com valor em formato incorreto.")]
    public async Task Create_JsonFailure_HidesTheOriginalMessage(string key, string field, string message)
    {
        _modelState.TryAddModelException(key, new JsonException("The JSON value of System.Decimal is invalid."));

        var errors = await ExecuteAsync();

        Assert.Equal(message, Assert.Single(errors[field]));
        Assert.DoesNotContain("System.", _context.ResponseText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_SeveralFailures_KeepsAllOfThem()
    {
        _modelState.AddModelError("Name", "Informe o nome.");
        _modelState.AddModelError("Sku", "Informe o SKU.");
        _modelState.AddModelError("Sku", "SKU inválido.");

        var errors = await ExecuteAsync();

        Assert.Equal(["Informe o nome."], errors["name"]);
        Assert.Equal(["Informe o SKU.", "SKU inválido."], errors["sku"]);
    }

    private async Task<Dictionary<string, string[]>> ExecuteAsync()
    {
        var actionContext = new ActionContext(
            _context.HttpContext,
            new RouteData(),
            new ActionDescriptor(),
            _modelState);

        await InvalidRequestResponseFactory.Create(actionContext).ExecuteResultAsync(actionContext);

        return _context.ReadProblem(400, "validation_error")
            .GetProperty("errors")
            .Deserialize<Dictionary<string, string[]>>()!;
    }
}
