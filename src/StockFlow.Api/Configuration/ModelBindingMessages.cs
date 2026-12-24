using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace StockFlow.Api.Configuration;

public static class ModelBindingMessages
{
    public static void Apply(DefaultModelBindingMessageProvider provider)
    {
        provider.SetAttemptedValueIsInvalidAccessor((_, _) => "Valor inválido ou em formato incorreto.");
        provider.SetMissingRequestBodyRequiredValueAccessor(() => "Informe o corpo da requisição.");
    }
}
