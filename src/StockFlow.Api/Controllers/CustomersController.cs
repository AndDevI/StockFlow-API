using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;
using StockFlow.Api.Contracts;
using StockFlow.Application.DTOs;
using StockFlow.Application.Services;

namespace StockFlow.Api.Controllers;

[Route("api/v1/customers")]
public sealed class CustomersController(CustomerService service, OrderService orderService) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Cadastra um cliente ativo, com endereço opcional.")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status201Created)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<CustomerDto>> Create(
        [FromBody] CustomerRequest request,
        CancellationToken cancellationToken)
    {
        var customer = await service.CreateAsync(request.ToInput(), cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
    }

    [HttpGet]
    [EndpointSummary("Lista clientes ativos e inativos, com filtros e paginação.")]
    [ProducesResponseType<PagedResult<CustomerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<CustomerDto>>> List(
        [FromQuery(Name = "")] ListCustomersQuery query,
        CancellationToken cancellationToken) =>
        await service.ListAsync(query.ToFilter(), query.ToPageRequest(), cancellationToken);

    [HttpGet("{id}")]
    [EndpointSummary("Consulta um cliente.")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDto>> GetById(long id, CancellationToken cancellationToken) =>
        await service.GetByIdAsync(id, cancellationToken);

    [HttpPut("{id}")]
    [EndpointSummary("Substitui os dados cadastrais de um cliente. Endereço omitido é apagado.")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<CustomerDto>> Update(
        long id,
        [FromBody] CustomerRequest request,
        CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request.ToInput(), cancellationToken);

    [HttpPatch("{id}/status")]
    [EndpointSummary("Ativa ou inativa um cliente.")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<CustomerDto>> ChangeStatus(
        long id,
        [FromBody] ChangeStatusRequest request,
        CancellationToken cancellationToken) =>
        await service.ChangeStatusAsync(id, request.IsActive.GetValueOrDefault(), cancellationToken);

    [HttpGet("{id}/orders")]
    [EndpointSummary("Lista os pedidos de um cliente, do mais recente ao mais antigo.")]
    [ProducesResponseType<PagedResult<OrderSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<OrderSummaryDto>>> ListOrders(
        long id,
        [FromQuery(Name = "")] PaginationQuery query,
        CancellationToken cancellationToken) =>
        await orderService.ListByCustomerAsync(id, query.ToPageRequest(), cancellationToken);
}
