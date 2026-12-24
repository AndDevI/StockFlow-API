using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Interfaces;
using StockFlow.Domain.Validation;
using StockFlow.Infrastructure.Logging;

namespace StockFlow.Infrastructure.Integrations;

public sealed class ViaCepAddressLookup(HttpClient httpClient, ILogger<ViaCepAddressLookup> logger) : IAddressLookup
{
    private const string StatusCodeFailure = "status_code";
    private const string InvalidJsonFailure = "invalid_json";
    private const string NetworkFailure = "network_error";

    public async Task<AddressDto?> FindByZipCodeAsync(string zipCode, CancellationToken cancellationToken)
    {
        var normalizedZipCode = ZipCodeRules.Normalize(zipCode);
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            using var response = await httpClient.GetAsync($"ws/{normalizedZipCode}/json/", cancellationToken);
            var statusCode = (int)response.StatusCode;

            if (!response.IsSuccessStatusCode)
            {
                throw Failure(StatusCodeFailure, statusCode, startedAt);
            }

            var body = Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken));

            if (body is { IsNotFound: true })
            {
                return null;
            }

            return ToAddress(normalizedZipCode, body) ?? throw Failure(InvalidJsonFailure, statusCode, startedAt);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            logger.AddressProviderTimeout(ElapsedMs(startedAt), (long)httpClient.Timeout.TotalMilliseconds);

            throw new ExternalServiceTimeoutException("O provedor de endereço não respondeu a tempo.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw Failure(NetworkFailure, null, startedAt, exception);
        }
    }

    private static ViaCepResponse? Parse(byte[] content)
    {
        try
        {
            return JsonSerializer.Deserialize<ViaCepResponse>(content);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AddressDto? ToAddress(string zipCode, ViaCepResponse? body)
    {
        var city = NullIfBlank(body?.City);
        var state = NullIfBlank(body?.State);

        return city is null || state is null
            ? null
            : new AddressDto(zipCode, NullIfBlank(body?.Street), NullIfBlank(body?.Neighborhood), city, state);
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static long ElapsedMs(long startedAt) => (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;

    private ExternalServiceException Failure(
        string reason,
        int? statusCode,
        long startedAt,
        Exception? innerException = null)
    {
        logger.AddressProviderFailed(reason, statusCode, ElapsedMs(startedAt));

        return new ExternalServiceException("O provedor de endereço está indisponível no momento.", innerException);
    }
}
