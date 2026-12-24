using System.Text.Json;

namespace StockFlow.Api.Configuration;

public sealed class StrictEnumModelBinder : StrictQueryModelBinder
{
    private readonly Dictionary<string, object> _values;

    public StrictEnumModelBinder(Type enumType)
    {
        _values = Enum.GetValues(enumType)
            .Cast<object>()
            .ToDictionary(
                value => JsonNamingPolicy.CamelCase.ConvertName(value.ToString()!),
                StringComparer.OrdinalIgnoreCase);
        ErrorMessage = $"Use um destes valores: {string.Join(", ", _values.Keys)}.";
    }

    protected override string ErrorMessage { get; }

    protected override object? Parse(string text) => _values.GetValueOrDefault(text);
}
