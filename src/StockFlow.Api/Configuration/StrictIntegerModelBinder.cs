using System.Globalization;

namespace StockFlow.Api.Configuration;

public sealed class StrictIntegerModelBinder(Type integerType) : StrictQueryModelBinder
{
    protected override string ErrorMessage => "Use um número inteiro dentro do limite permitido.";

    protected override object? Parse(string text)
    {
        if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        if (integerType == typeof(long))
        {
            return value;
        }

        return value is >= int.MinValue and <= int.MaxValue ? (int)value : null;
    }
}
