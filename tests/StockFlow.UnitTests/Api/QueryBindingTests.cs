using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StockFlow.Api.Controllers;

namespace StockFlow.UnitTests.Api;

public sealed class QueryBindingTests
{
    [Fact]
    public void Actions_ComplexQueryParameters_HaveAnEmptyName()
    {
        var metadata = new EmptyModelMetadataProvider();
        var parameters = typeof(ProductsController).Assembly
            .GetTypes()
            .Where(type => type.IsAssignableTo(typeof(ControllerBase)))
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(action => action.GetParameters())
            .Where(parameter => metadata.GetMetadataForType(parameter.ParameterType).IsComplexType)
            .Select(parameter => (
                Name: $"{parameter.Member.DeclaringType?.Name}.{parameter.Member.Name}.{parameter.Name}",
                Query: parameter.GetCustomAttribute<FromQueryAttribute>()))
            .Where(parameter => parameter.Query is not null)
            .ToList();

        Assert.NotEmpty(parameters);
        Assert.Empty(parameters.Where(parameter => parameter.Query?.Name != string.Empty).Select(parameter => parameter.Name));
    }
}
