using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using StockFlow.Api.Configuration;
using StockFlow.Application;
using StockFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddApi();

var app = builder.Build();

app.EnsureDatabaseConfigured();
app.UseExceptionHandler();
app.UseStatusCodePages(context => ProblemResponse.WriteStatusCodeAsync(context.HttpContext));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint(OpenApiConfiguration.DocumentPath, OpenApiConfiguration.Title));
}

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = check => check.Tags.Contains(ApiServiceCollectionExtensions.ReadinessTag) });

app.Run();
