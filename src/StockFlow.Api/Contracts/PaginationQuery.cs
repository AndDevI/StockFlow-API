using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.DTOs;

namespace StockFlow.Api.Contracts;

public class PaginationQuery
{
    [FromQuery(Name = "page")]
    [Range(1, PageRequest.MaxPage, ErrorMessage = "A página deve estar entre {1} e {2}.")]
    public int Page { get; init; } = PageRequest.DefaultPage;

    [FromQuery(Name = "pageSize")]
    [Range(1, PageRequest.MaxPageSize, ErrorMessage = "O tamanho da página deve estar entre {1} e {2}.")]
    public int PageSize { get; init; } = PageRequest.DefaultPageSize;

    public PageRequest ToPageRequest() => new(Page, PageSize);
}
