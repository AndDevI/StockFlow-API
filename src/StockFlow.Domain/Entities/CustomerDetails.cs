using StockFlow.Domain.Exceptions;
using StockFlow.Domain.Validation;

namespace StockFlow.Domain.Entities;

public sealed class CustomerDetails
{
    public const int NameMaxLength = 200;
    public const int EmailMaxLength = 254;
    public const int StreetMaxLength = 200;
    public const int NumberMaxLength = 20;
    public const int CityMaxLength = 100;
    public const int StateLength = 2;

    private CustomerDetails(
        string name,
        string email,
        string? zipCode,
        string? street,
        string? number,
        string? city,
        string? state)
    {
        Name = name;
        Email = email;
        ZipCode = zipCode;
        Street = street;
        Number = number;
        City = city;
        State = state;
    }

    public string Name { get; }

    public string Email { get; }

    public string? ZipCode { get; }

    public string? Street { get; }

    public string? Number { get; }

    public string? City { get; }

    public string? State { get; }

    public static CustomerDetails Create(
        string? name,
        string? email,
        string? zipCode,
        string? street,
        string? number,
        string? city,
        string? state) =>
        new(
            name: TextRules.Required(name, NameMaxLength, "name"),
            email: ValidateEmail(email),
            zipCode: string.IsNullOrWhiteSpace(zipCode) ? null : ZipCodeRules.Normalize(zipCode),
            street: TextRules.Optional(street, StreetMaxLength, "street"),
            number: TextRules.Optional(number, NumberMaxLength, "number"),
            city: TextRules.Optional(city, CityMaxLength, "city"),
            state: ValidateState(state));

    private static string ValidateEmail(string? email)
    {
        var normalized = TextRules.Required(email, EmailMaxLength, "email").ToLowerInvariant();
        var parts = normalized.Split('@');

        if (parts.Length != 2 || parts.Any(string.IsNullOrEmpty) || normalized.Any(char.IsWhiteSpace))
        {
            throw new DomainValidationException("email", "Informe um e-mail válido, no formato nome@dominio.");
        }

        return normalized;
    }

    private static string? ValidateState(string? state)
    {
        var normalized = TextRules.Optional(state, StateLength, "state")?.ToUpperInvariant();

        if (normalized is not null && !BrazilianStates.Contains(normalized))
        {
            throw new DomainValidationException("state", "Informe a sigla de uma das 27 unidades federativas.");
        }

        return normalized;
    }
}
