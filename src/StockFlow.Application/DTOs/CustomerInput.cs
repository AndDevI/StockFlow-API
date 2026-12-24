namespace StockFlow.Application.DTOs;

public sealed record CustomerInput(
    string Name,
    string Email,
    string? ZipCode,
    string? Street,
    string? Number,
    string? City,
    string? State);
