using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;
using StockFlow.Api.Contracts;
using StockFlow.Application.DTOs;
using StockFlow.Application.Services;

namespace StockFlow.Api.Controllers;

[Route("api/v1/stock/movements")]
public sealed class StockMovementsController(StockMovementService service) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Registra uma entrada (manualIn) ou uma saída (manualOut) manual de estoque.")]
    [ProducesResponseType<StockMovementDto>(StatusCodes.Status201Created)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<StockMovementDto>> Create(
        [FromBody] CreateStockMovementRequest request,
        CancellationToken cancellationToken)
    {
        var movement = await service.CreateAsync(request.ToInput(), cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = movement.Id }, movement);
    }

    [HttpGet]
    [EndpointSummary("Lista os movimentos de estoque, do mais recente ao mais antigo, no intervalo [from, to).")]
    [ProducesResponseType<PagedResult<StockMovementDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StockMovementDto>>> List(
        [FromQuery(Name = "")] ListStockMovementsQuery query,
        CancellationToken cancellationToken) =>
        await service.ListAsync(query.ToFilter(), query.ToPageRequest(), cancellationToken);

    [HttpGet("{id}")]
    [EndpointSummary("Consulta um movimento de estoque.")]
    [ProducesResponseType<StockMovementDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StockMovementDto>> GetById(long id, CancellationToken cancellationToken) =>
        await service.GetByIdAsync(id, cancellationToken);
}
