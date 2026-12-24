namespace StockFlow.Infrastructure.Integrations;

public sealed class ViaCepOptions
{
    public const string SectionName = "ViaCep";
    public const string HttpClientName = "ViaCep";

    public static readonly Uri BaseAddress = new("https://viacep.com.br/");
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromSeconds(30);

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(5);
}
