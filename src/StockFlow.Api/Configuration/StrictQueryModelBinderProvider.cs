using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace StockFlow.Api.Configuration;

public sealed class StrictQueryModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var modelType = context.Metadata.UnderlyingOrModelType;

        if (modelType.IsEnum)
        {
            return new StrictEnumModelBinder(modelType);
        }

        if (modelType == typeof(long) || modelType == typeof(int))
        {
            return new StrictIntegerModelBinder(modelType);
        }

        return modelType == typeof(DateTime) ? new UtcDateTimeModelBinder() : null;
    }
}
