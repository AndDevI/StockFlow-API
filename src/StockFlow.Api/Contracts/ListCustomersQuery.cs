using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.DTOs;
using StockFlow.Domain.Entities;

namespace StockFlow.Api.Contracts;

public sealed class ListCustomersQuery : PaginationQuery
{
    [FromQuery(Name = "name")]
    [StringLength(CustomerDetails.NameMaxLength, ErrorMessage = "O nome deve ter no máximo {1} caracteres.")]
    public string? Name { get; init => field = QueryText.Normalize(value); }

    [FromQuery(Name = "isActive")]
    public bool? IsActive { get; init; }

    public CustomerFilter ToFilter() => new(Name, IsActive);
}
