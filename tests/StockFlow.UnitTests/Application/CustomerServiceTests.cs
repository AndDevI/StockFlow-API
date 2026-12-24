using StockFlow.Application.DTOs;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Services;
using StockFlow.Domain.Exceptions;
using StockFlow.UnitTests.Support;

namespace StockFlow.UnitTests.Application;

public sealed class CustomerServiceTests
{
    private static readonly CustomerInput ValidInput = new(
        Name: "Nome-Marcador",
        Email: " Email.Marcador@Example.COM ",
        ZipCode: "01001-000",
        Street: "Rua-Marcador",
        Number: "987",
        City: "Cidade-Marcador",
        State: "sp");

    private readonly FakeDatabase _database = new();
    private readonly FakeCustomerStore _customers;
    private readonly RecordingLogger<CustomerService> _logger = new();
    private readonly CustomerService _service;

    public CustomerServiceTests()
    {
        _customers = new FakeCustomerStore(_database);
        _service = new CustomerService(_customers, _database, new FixedTimeProvider(TestData.Later), _logger);
    }

    [Fact]
    public async Task CreateAsync_ValidInput_SavesOnceAndLogsEvent()
    {
        var result = await _service.CreateAsync(ValidInput, _database.Token);

        var customer = Assert.Single(_database.Customers);
        Assert.Equal(
            new CustomerDto(
                Id: customer.Id,
                Name: "Nome-Marcador",
                Email: "email.marcador@example.com",
                IsActive: true,
                ZipCode: "01001000",
                Street: "Rua-Marcador",
                Number: "987",
                City: "Cidade-Marcador",
                State: "SP",
                CreatedAt: TestData.Later,
                UpdatedAt: null),
            result);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(1101, "CustomerCreated", ("CustomerId", customer.Id));
    }

    [Fact]
    public async Task CreateAsync_InvalidInput_WritesNothing()
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => _service.CreateAsync(ValidInput with { State = "XX" }, _database.Token));

        Assert.Equal("state", exception.Field);
        AssertRejected();
    }

    [Fact]
    public async Task CreateAsync_SaveFailure_PropagatesWithoutLoggingEvent()
    {
        _database.SaveFailure = new ConflictException(ApplicationErrorCodes.DuplicateEmail, "E-mail já cadastrado.");

        var exception = await Assert.ThrowsAsync<ConflictException>(
            () => _service.CreateAsync(ValidInput, _database.Token));

        Assert.Equal("duplicate_email", exception.Code);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task UpdateAsync_OnlyNameAndEmail_ClearsAddressAndSavesOnce()
    {
        _database.Customers.Add(TestData.NewCustomer(id: 7));
        await _service.UpdateAsync(7, ValidInput, _database.Token);
        _logger.Entries.Clear();

        var result = await _service.UpdateAsync(
            7,
            new CustomerInput("Outro Nome", "outro@example.com", null, null, null, null, null),
            _database.Token);

        Assert.Equal(
            new CustomerDto(
                7, "Outro Nome", "outro@example.com", true, null, null, null, null, null,
                TestData.CreatedAt, TestData.Later),
            result);
        Assert.Equal(2, _database.SaveCount);
        _logger.AssertSingle(1102, "CustomerUpdated", ("CustomerId", 7L));
    }

    [Fact]
    public async Task UpdateAsync_InvalidInputAndMissingCustomer_ReportsValidationBeforeQuerying()
    {
        var exception = await Assert.ThrowsAsync<DomainValidationException>(
            () => _service.UpdateAsync(999, ValidInput with { Email = "abc" }, _database.Token));

        Assert.Equal("email", exception.Field);
        Assert.Equal(0, _database.QueryCount);
        AssertRejected();
    }

    [Fact]
    public async Task UpdateAsync_MissingCustomer_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.UpdateAsync(999, ValidInput, _database.Token));
    }

    [Fact]
    public async Task ChangeStatusAsync_OppositeValue_SavesOnceAndLogsEvent()
    {
        _database.Customers.Add(TestData.NewCustomer(id: 7));

        var result = await _service.ChangeStatusAsync(7, false, _database.Token);

        Assert.False(result.IsActive);
        Assert.Equal(TestData.Later, result.UpdatedAt);
        Assert.Equal(1, _database.SaveCount);
        _logger.AssertSingle(1103, "CustomerStatusChanged", ("CustomerId", 7L), ("IsActive", false));
    }

    [Fact]
    public async Task ChangeStatusAsync_CurrentValue_ReturnsCustomerWithoutSaving()
    {
        _database.Customers.Add(TestData.NewCustomer(id: 7));

        var result = await _service.ChangeStatusAsync(7, true, _database.Token);

        Assert.True(result.IsActive);
        Assert.Null(result.UpdatedAt);
        AssertRejected();
    }

    [Fact]
    public async Task ChangeStatusAsync_MissingCustomer_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.ChangeStatusAsync(999, true, _database.Token));
    }

    [Fact]
    public async Task GetByIdAsync_ExistingCustomer_PassesTheIdAndTheToken()
    {
        var customer = TestData.NewCustomer(id: 7, isActive: false);
        _database.Customers.Add(customer);

        Assert.Equal(CustomerDto.FromEntity(customer), await _service.GetByIdAsync(7, _database.Token));
    }

    [Fact]
    public async Task GetByIdAsync_MissingCustomer_IsNotFound()
    {
        await AssertNotFoundAsync(() => _service.GetByIdAsync(999, _database.Token));
    }

    [Fact]
    public async Task ListAsync_AnyFilter_IsForwarded()
    {
        var filter = new CustomerFilter("ana", true);

        var result = await _service.ListAsync(filter, new PageRequest(2, 30), _database.Token);

        Assert.Same(_customers.Page, result);
        Assert.Equal(filter, _customers.ReceivedFilter);
    }

    [Fact]
    public async Task EveryCommand_PersonalData_NeverReachesTheLog()
    {
        var created = await _service.CreateAsync(ValidInput, _database.Token);
        await _service.UpdateAsync(created.Id, ValidInput, _database.Token);
        await _service.ChangeStatusAsync(created.Id, false, _database.Token);

        Assert.Equal(3, _logger.Entries.Count);
        var text = string.Join('\n', _logger.Entries.Select(entry =>
            $"{entry.Message} {string.Join(' ', entry.Fields.Values)}"));
        Assert.DoesNotContain("marcador", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("01001", text, StringComparison.Ordinal);
        Assert.DoesNotContain("987", text, StringComparison.Ordinal);
    }

    private async Task AssertNotFoundAsync(Func<Task> action)
    {
        var exception = await Assert.ThrowsAsync<NotFoundException>(action);

        Assert.Equal("customer_not_found", exception.Code);
        Assert.Equal("Cliente 999 não encontrado.", exception.Message);
        AssertRejected();
    }

    private void AssertRejected()
    {
        _database.AssertNothingWritten();
        Assert.Empty(_logger.Entries);
    }
}
