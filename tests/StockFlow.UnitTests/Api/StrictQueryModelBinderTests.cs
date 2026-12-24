using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Primitives;
using StockFlow.Api.Configuration;
using StockFlow.Domain.Enums;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Api;

public sealed class StrictQueryModelBinderTests
{
    private const string Key = "filtro";

    private static readonly DateTime Noon = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("pending", OrderStatus.Pending)]
    [InlineData("confirmed", OrderStatus.Confirmed)]
    [InlineData("CANCELED", OrderStatus.Canceled)]
    public async Task Enum_KnownName_IsAccepted(string text, OrderStatus expected) =>
        Assert.Equal(expected, await BindAsync(new StrictEnumModelBinder(typeof(OrderStatus)), text));

    [Theory]
    [InlineData("1")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("xpto")]
    [InlineData("pending,confirmed")]
    [InlineData("pending ")]
    public async Task Enum_AnythingElse_IsRejectedListingTheOptions(string text) =>
        Assert.Equal(
            "Use um destes valores: pending, confirmed, canceled.",
            await RejectAsync(new StrictEnumModelBinder(typeof(OrderStatus)), text));

    [Fact]
    public async Task Enum_EveryMovementType_IsAcceptedInCamelCase()
    {
        var binder = new StrictEnumModelBinder(typeof(StockMovementType));

        Assert.Equal(StockMovementType.ManualIn, await BindAsync(binder, "manualIn"));
        Assert.Equal(StockMovementType.ManualOut, await BindAsync(binder, "manualOut"));
        Assert.Equal(StockMovementType.OrderOut, await BindAsync(binder, "orderOut"));
        Assert.Equal(StockMovementType.OrderReversal, await BindAsync(binder, "orderReversal"));
    }

    [Theory]
    [InlineData("2026-01-10T12:00:00")]
    [InlineData("2026-01-10T12:00:00Z")]
    [InlineData("2026-01-10T09:00:00-03:00")]
    [InlineData("2026-01-10T13:30:00+01:30")]
    [InlineData("2026-01-10T12:00:00.0000000Z")]
    public async Task Date_EquivalentInstants_AreTheSameUtcValue(string text)
    {
        foreach (var culture in (string[])["pt-BR", "en-US"])
        {
            using var scope = new CultureScope(culture);

            var value = Assert.IsType<DateTime>(await BindAsync(new UtcDateTimeModelBinder(), text));

            Assert.Equal(Noon, value);
            Assert.Equal(DateTimeKind.Utc, value.Kind);
        }
    }

    [Fact]
    public async Task Date_WithoutTime_IsMidnightUtc() =>
        Assert.Equal(Noon.Date, await BindAsync(new UtcDateTimeModelBinder(), "2026-01-10"));

    [Fact]
    public async Task Date_SerializedPrecision_IsPreserved()
    {
        var value = Noon.AddTicks(1_234_567);
        var text = value.ToString("O", CultureInfo.InvariantCulture);

        Assert.Equal(value, await BindAsync(new UtcDateTimeModelBinder(), text));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("32/01/2026")]
    [InlineData("01/02/2026")]
    [InlineData("2026-13-01")]
    [InlineData("2026-1-2")]
    [InlineData("20260110")]
    [InlineData("2026-01-10 12:00:00")]
    [InlineData("2026-01-10T09:00:00 03:00")]
    [InlineData("9999-12-31T23:59:59-14:00")]
    [InlineData("1768046400")]
    public async Task Date_OtherFormats_AreRejected(string text) =>
        Assert.Contains("ISO 8601", await RejectAsync(new UtcDateTimeModelBinder(), text), StringComparison.Ordinal);

    [Theory]
    [InlineData("1", 1L)]
    [InlineData("-1", -1L)]
    [InlineData("0", 0L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    public async Task Integer_DecimalDigits_AreAccepted(string text, long expected)
    {
        Assert.Equal(expected, await BindAsync(new StrictIntegerModelBinder(typeof(long)), text));

        if (expected <= int.MaxValue)
        {
            Assert.Equal((int)expected, await BindAsync(new StrictIntegerModelBinder(typeof(int)), text));
        }
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0x1")]
    [InlineData("#1")]
    [InlineData("&h1")]
    [InlineData("1.5")]
    [InlineData("1,000")]
    [InlineData("1e3")]
    [InlineData(" 1")]
    [InlineData("9223372036854775808")]
    public async Task Integer_AnythingElse_IsRejected(string text)
    {
        await RejectAsync(new StrictIntegerModelBinder(typeof(long)), text);
        await RejectAsync(new StrictIntegerModelBinder(typeof(int)), text);
    }

    [Fact]
    public async Task Integer_AboveTheIntegerLimit_IsRejectedOnlyForInt()
    {
        await RejectAsync(new StrictIntegerModelBinder(typeof(int)), "2147483648");

        Assert.Equal(2_147_483_648L, await BindAsync(new StrictIntegerModelBinder(typeof(long)), "2147483648"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Integer_BlankForRequiredValue_IsRejected(string text)
    {
        var context = CreateContext(text, typeof(long));

        await new StrictIntegerModelBinder(typeof(long)).BindModelAsync(context);

        Assert.False(context.Result.IsModelSet);
        Assert.Equal(1, context.ModelState.ErrorCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task AnyBinder_AbsentOrBlank_LeavesTheFilterUnset(string? text)
    {
        StrictQueryModelBinder[] binders =
        [
            new UtcDateTimeModelBinder(),
            new StrictEnumModelBinder(typeof(OrderStatus)),
            new StrictIntegerModelBinder(typeof(long))
        ];

        foreach (var binder in binders)
        {
            var context = CreateContext(text);

            await binder.BindModelAsync(context);

            Assert.False(context.Result.IsModelSet);
            Assert.Equal(0, context.ModelState.ErrorCount);
        }
    }

    [Fact]
    public async Task AnyBinder_RepeatedParameter_IsRejected()
    {
        await RejectAsync(new StrictEnumModelBinder(typeof(OrderStatus)), new StringValues(["pending", "canceled"]));
        await RejectAsync(new UtcDateTimeModelBinder(), new StringValues(["2026-01-10", "2026-01-11"]));
    }

    [Theory]
    [InlineData(typeof(OrderStatus), typeof(StrictEnumModelBinder))]
    [InlineData(typeof(StockMovementType?), typeof(StrictEnumModelBinder))]
    [InlineData(typeof(DateTime), typeof(UtcDateTimeModelBinder))]
    [InlineData(typeof(DateTime?), typeof(UtcDateTimeModelBinder))]
    [InlineData(typeof(long), typeof(StrictIntegerModelBinder))]
    [InlineData(typeof(long?), typeof(StrictIntegerModelBinder))]
    [InlineData(typeof(int), typeof(StrictIntegerModelBinder))]
    [InlineData(typeof(bool?), null)]
    [InlineData(typeof(string), null)]
    public void Provider_OnlyHandlesEnumsDatesAndIntegers(Type modelType, Type? binderType)
    {
        var context = new FakeModelBinderProviderContext(modelType);

        Assert.Equal(binderType, new StrictQueryModelBinderProvider().GetBinder(context)?.GetType());
    }

    private static async Task<object?> BindAsync(StrictQueryModelBinder binder, StringValues text)
    {
        var context = CreateContext(text);

        await binder.BindModelAsync(context);

        Assert.Equal(0, context.ModelState.ErrorCount);
        Assert.True(context.Result.IsModelSet);

        return context.Result.Model;
    }

    private static async Task<string> RejectAsync(StrictQueryModelBinder binder, StringValues text)
    {
        var context = CreateContext(text);

        await binder.BindModelAsync(context);

        Assert.False(context.Result.IsModelSet);

        var message = Assert.Single(context.ModelState[Key]!.Errors).ErrorMessage;

        Assert.DoesNotContain(text.ToString(), message, StringComparison.Ordinal);

        return message;
    }

    private static DefaultModelBindingContext CreateContext(StringValues text, Type? modelType = null)
    {
        var values = text.Count == 0 ? [] : new Dictionary<string, StringValues> { [Key] = text };

        return new DefaultModelBindingContext
        {
            ModelName = Key,
            ModelMetadata = new EmptyModelMetadataProvider().GetMetadataForType(modelType ?? typeof(DateTime?)),
            ModelState = new ModelStateDictionary(),
            ValueProvider = new QueryStringValueProvider(
                BindingSource.Query,
                new QueryCollection(values),
                CultureInfo.InvariantCulture)
        };
    }

    private sealed class FakeModelBinderProviderContext(Type modelType) : ModelBinderProviderContext
    {
        public override BindingInfo BindingInfo { get; } = new();

        public override ModelMetadata Metadata { get; } = new EmptyModelMetadataProvider().GetMetadataForType(modelType);

        public override IModelMetadataProvider MetadataProvider { get; } = new EmptyModelMetadataProvider();

        public override IModelBinder CreateBinder(ModelMetadata metadata) => throw new NotSupportedException();
    }
}
