using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;
using StockFlow.Api.Contracts;
using StockFlow.Application.DTOs;
using StockFlow.Application.Services;

namespace StockFlow.Api.Controllers;

[Route("api/v1/orders")]
public sealed class OrdersController(OrderService service) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Cria um pedido pendente, com os preços atuais dos produtos e sem reservar estoque.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<OrderDto>> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var order = await service.CreateAsync(request.ToInput(), cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    [HttpGet]
    [EndpointSummary("Lista pedidos sem os itens, do mais recente ao mais antigo, no intervalo [from, to).")]
    [ProducesResponseType<PagedResult<OrderSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<OrderSummaryDto>>> List(
        [FromQuery(Name = "")] ListOrdersQuery query,
        CancellationToken cancellationToken) =>
        await service.ListAsync(query.ToFilter(), query.ToPageRequest(), cancellationToken);

    [HttpGet("{id}")]
    [EndpointSummary("Consulta um pedido com os itens.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById(long id, CancellationToken cancellationToken) =>
        await service.GetByIdAsync(id, cancellationToken);

    [HttpPost("{id}/confirm")]
    [EndpointSummary("Confirma um pedido pendente e baixa o estoque de todos os itens.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Confirm(long id, CancellationToken cancellationToken) =>
        await service.ConfirmAsync(id, cancellationToken);

    [HttpPost("{id}/cancel")]
    [EndpointSummary("Cancela um pedido e estorna o estoque se ele estava confirmado.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Cancel(long id, CancellationToken cancellationToken) =>
        await service.CancelAsync(id, cancellationToken);
}
