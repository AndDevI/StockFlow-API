using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockFlow.Api.Configuration;

public abstract class StrictQueryModelBinder : IModelBinder
{
    protected abstract string ErrorMessage { get; }

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var modelName = bindingContext.ModelName;
        var values = bindingContext.ValueProvider.GetValue(modelName);

        if (values == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(modelName, values);

        var text = values.ToString();

        if (string.IsNullOrWhiteSpace(text) && bindingContext.ModelMetadata.IsReferenceOrNullableType)
        {
            return Task.CompletedTask;
        }

        if (Parse(text) is { } model)
        {
            bindingContext.Result = ModelBindingResult.Success(model);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(modelName, ErrorMessage);
        }

        return Task.CompletedTask;
    }

    protected abstract object? Parse(string text);
}
