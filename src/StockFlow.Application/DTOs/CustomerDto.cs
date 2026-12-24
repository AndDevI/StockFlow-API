using StockFlow.Domain.Entities;

namespace StockFlow.Application.DTOs;

public sealed record CustomerDto(
    long Id,
    string Name,
    string Email,
    bool IsActive,
    string? ZipCode,
    string? Street,
    string? Number,
    string? City,
    string? State,
    DateTime CreatedAt,
    DateTime? UpdatedAt)
{
    public static CustomerDto FromEntity(Customer customer) =>
        new(
            Id: customer.Id,
            Name: customer.Name,
            Email: customer.Email,
            IsActive: customer.IsActive,
            ZipCode: customer.ZipCode,
            Street: customer.Street,
            Number: customer.Number,
            City: customer.City,
            State: customer.State,
            CreatedAt: customer.CreatedAt,
            UpdatedAt: customer.UpdatedAt);
}
