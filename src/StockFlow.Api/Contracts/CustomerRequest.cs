using System.ComponentModel.DataAnnotations;
using StockFlow.Application.DTOs;

namespace StockFlow.Api.Contracts;

public sealed class CustomerRequest
{
    [Required(ErrorMessage = "Informe o nome.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe o e-mail.")]
    public string Email { get; init; } = string.Empty;

    public string? ZipCode { get; init; }

    public string? Street { get; init; }

    public string? Number { get; init; }

    public string? City { get; init; }

    public string? State { get; init; }

    public CustomerInput ToInput() =>
        new(
            Name: Name,
            Email: Email,
            ZipCode: ZipCode,
            Street: Street,
            Number: Number,
            City: City,
            State: State);
}
