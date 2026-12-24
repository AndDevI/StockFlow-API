using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockFlow.Api.Configuration;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Api;

public sealed class GlobalExceptionHandlerTests : IDisposable
{
    private const string Marker = "marcador-interno";
    private const string Route = "api/v1/orders/{id}/confirm";

    private readonly ApiTestContext _context = new();
    private readonly RecordingLogger<GlobalExceptionHandler> _logger = new();

    public static TheoryData<Exception, int, string> SilentFailures => new()
    {
        { NotFoundException.Product(7), 404, "product_not_found" },
        { NotFoundException.ZipCode(), 404, "zip_code_not_found" },
        { new ExternalServiceException("Provedor indisponível."), 502, "address_provider_error" },
        { new ExternalServiceTimeoutException("Provedor lento."), 504, "address_provider_timeout" }
    };

    public static TheoryData<Exception, string> RejectedRules => new()
    {
        { new BusinessRuleException("insufficient_stock", "Estoque insuficiente."), "insufficient_stock" },
        { new ConflictException("duplicate_email", "E-mail já cadastrado."), "duplicate_email" }
    };

    public static TheoryData<Exception> ConcurrencyFailures => new()
    {
        new ConcurrencyConflictException(),
        new DbUpdateConcurrencyException(Marker),
        new InvalidOperationException(Marker, new DbUpdateConcurrencyException(Marker))
    };

    public static TheoryData<Exception> FailuresDuringCancellation => new()
    {
        new OperationCanceledException(),
        new DbUpdateException(Marker, new InvalidOperationException(Marker)),
        new ConcurrencyConflictException(),
        new InvalidOperationException(Marker)
    };

    public void Dispose() => _context.Dispose();

    [Theory]
    [MemberData(nameof(SilentFailures))]
    public async Task TryHandleAsync_KnownFailure_RespondsWithoutLogging(
        Exception exception,
        int statusCode,
        string code)
    {
        await HandleAsync(exception);

        var problem = _context.ReadProblem(statusCode, code);

        Assert.Equal(exception.Message, problem.GetProperty("detail").GetString());
        Assert.False(problem.TryGetProperty("errors", out _));
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [InlineData("validation_error", "quantity")]
    [InlineData("order_total_overflow", "items")]
    public async Task TryHandleAsync_DomainValidation_ListsTheField(string code, string field)
    {
        await HandleAsync(new DomainValidationException(code, field, "Valor recusado."));

        var errors = _context.ReadProblem(400, code).GetProperty("errors");

        Assert.Equal("Valor recusado.", Assert.Single(errors.GetProperty(field).EnumerateArray()).GetString());
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [MemberData(nameof(RejectedRules))]
    public async Task TryHandleAsync_RejectedRule_IsConflictLoggedAsInformation(Exception exception, string code)
    {
        await HandleAsync(exception);

        _context.ReadProblem(409, code);
        AssertLogged(LogLevel.Information, 3001, "BusinessRuleRejected", code);
    }

    [Theory]
    [MemberData(nameof(ConcurrencyFailures))]
    public async Task TryHandleAsync_ConcurrencyFailure_IsConflictLoggedAsWarning(Exception exception)
    {
        await HandleAsync(exception);

        _context.ReadProblem(409, "concurrency_conflict");
        Assert.DoesNotContain(Marker, _context.ResponseText, StringComparison.Ordinal);
        AssertLogged(LogLevel.Warning, 3002, "ConcurrencyConflict", "concurrency_conflict");
    }

    [Fact]
    public async Task TryHandleAsync_UnexpectedFailure_HidesDetailsAndLogsOnce()
    {
        var exception = new DbUpdateException(Marker, new InvalidOperationException(Marker));

        await HandleAsync(exception);

        _context.ReadProblem(500, "internal_error");
        Assert.DoesNotContain(Marker, _context.ResponseText, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", _context.ResponseText, StringComparison.Ordinal);
        AssertLogged(LogLevel.Error, 3003, "UnhandledException", code: null);
    }

    [Theory]
    [InlineData(413, "payload_too_large", false)]
    [InlineData(400, "validation_error", true)]
    [InlineData(408, "validation_error", true)]
    public async Task TryHandleAsync_BadHttpRequest_KeepsTheStatusWithoutLeaking(
        int statusCode,
        string code,
        bool hasErrors)
    {
        await HandleAsync(new BadHttpRequestException(Marker, statusCode));

        var problem = _context.ReadProblem(statusCode, code);

        Assert.Equal(hasErrors, problem.TryGetProperty("errors", out var errors));
        Assert.True(!hasErrors || errors.GetProperty("body").GetArrayLength() == 1);
        Assert.DoesNotContain(Marker, _context.ResponseText, StringComparison.Ordinal);
        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [MemberData(nameof(FailuresDuringCancellation))]
    public async Task TryHandleAsync_RequestAborted_RespondsWithoutBodyNorError(Exception exception)
    {
        _context.HttpContext.RequestAborted = new CancellationToken(canceled: true);

        await HandleAsync(exception);

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, _context.HttpContext.Response.StatusCode);
        Assert.Empty(_context.ResponseText);

        var entry = Assert.Single(_logger.Entries);

        Assert.Equal(LogLevel.Debug, entry.Level);
        Assert.Equal("RequestAborted", entry.EventId.Name);
        Assert.Equal(Route, entry.Fields["Route"]);
    }

    private async Task HandleAsync(Exception exception)
    {
        _context.HttpContext.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
        {
            Error = exception,
            Path = "/api/v1/orders/15/confirm",
            Endpoint = new RouteEndpoint(
                _ => Task.CompletedTask,
                RoutePatternFactory.Parse(Route),
                order: 0,
                metadata: null,
                displayName: null)
        });

        var handler = new GlobalExceptionHandler(_context.Resolve<ProblemDetailsFactory>(), _logger);

        Assert.True(await handler.TryHandleAsync(_context.HttpContext, exception, CancellationToken.None));
    }

    private void AssertLogged(LogLevel level, int eventId, string eventName, string? code)
    {
        var entry = Assert.Single(_logger.Entries);

        Assert.Equal(level, entry.Level);
        Assert.Equal(eventId, entry.EventId.Id);
        Assert.Equal(eventName, entry.EventId.Name);
        Assert.Equal(code, entry.Fields.GetValueOrDefault("Code"));
        Assert.Equal("POST", entry.Fields["HttpMethod"]);
        Assert.Equal(Route, entry.Fields["Route"]);
        Assert.Equal(_context.TraceId, entry.Fields["TraceId"]);
        Assert.DoesNotContain(Marker, entry.Message, StringComparison.Ordinal);
    }
}
