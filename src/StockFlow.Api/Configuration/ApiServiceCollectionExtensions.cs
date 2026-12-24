using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StockFlow.Api.Configuration;

public static class ApiServiceCollectionExtensions
{
    public const string ReadinessTag = "ready";

    private const int MaxRequestBodyBytes = 65_536;

    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(6);

    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services
            .AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelBinderProviders.Insert(0, new StrictQueryModelBinderProvider());
                MediaTypeConfiguration.Apply(options);
                ModelBindingMessages.Apply(options.ModelBindingMessageProvider);
            })
            .ConfigureApiBehaviorOptions(options =>
                options.InvalidModelStateResponseFactory = InvalidRequestResponseFactory.Create)
            .AddJsonOptions(options =>
            {
                options.AllowInputFormatterExceptionMessages = false;
                JsonConfiguration.Apply(options.JsonSerializerOptions);
            });

        services.ConfigureHttpJsonOptions(options => JsonConfiguration.Apply(options.SerializerOptions));
        services.Configure<KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = MaxRequestBodyBytes);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDefaults.Customize);
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddOpenApi(OpenApiConfiguration.Apply);
        services
            .AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", HealthStatus.Unhealthy, [ReadinessTag], ReadinessTimeout);

        return services;
    }
}
