using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;

namespace StockFlow.Api.Configuration;

public static class MediaTypeConfiguration
{
    private const string LegacyJson = "text/json";

    public static void Apply(MvcOptions options)
    {
        options.OutputFormatters.RemoveType<StringOutputFormatter>();

        foreach (var formatter in options.OutputFormatters.OfType<SystemTextJsonOutputFormatter>())
        {
            formatter.SupportedMediaTypes.Remove(LegacyJson);
        }

        foreach (var formatter in options.InputFormatters.OfType<SystemTextJsonInputFormatter>())
        {
            formatter.SupportedMediaTypes.Clear();
            formatter.SupportedMediaTypes.Add(MediaTypeNames.Application.Json);
        }
    }
}
