using StockFlow.Domain.Exceptions;

namespace StockFlow.Domain.Entities;

public sealed class Customer
{
    private Customer()
    {
    }

    public long Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public string? ZipCode { get; private set; }

    public string? Street { get; private set; }

    public string? Number { get; private set; }

    public string? City { get; private set; }

    public string? State { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    public static Customer Create(CustomerDetails details, DateTime createdAt)
    {
        var customer = new Customer { IsActive = true, CreatedAt = createdAt };

        customer.Apply(details);

        return customer;
    }

    public void ChangeDetails(CustomerDetails details, DateTime updatedAt)
    {
        Apply(details);
        UpdatedAt = updatedAt;
    }

    public bool ChangeStatus(bool isActive, DateTime updatedAt)
    {
        if (IsActive == isActive)
        {
            return false;
        }

        IsActive = isActive;
        UpdatedAt = updatedAt;

        return true;
    }

    internal void EnsureActive()
    {
        if (!IsActive)
        {
            throw new BusinessRuleException(DomainErrorCodes.CustomerInactive, $"O cliente {Id} está inativo.");
        }
    }

    private void Apply(CustomerDetails details)
    {
        Name = details.Name;
        Email = details.Email;
        ZipCode = details.ZipCode;
        Street = details.Street;
        Number = details.Number;
        City = details.City;
        State = details.State;
    }
}
