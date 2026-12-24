using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;
using StockFlow.Api.Contracts;
using StockFlow.Application.DTOs;
using StockFlow.Application.Services;

namespace StockFlow.Api.Controllers;

[Route("api/v1/products")]
public sealed class ProductsController(ProductService service) : ApiControllerBase
{
    [HttpPost]
    [EndpointSummary("Cadastra um produto ativo, com saldo zero.")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProductDto>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = await service.CreateAsync(request.ToInput(), cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    [HttpGet]
    [EndpointSummary("Lista produtos ativos e inativos, com filtros e paginação.")]
    [ProducesResponseType<PagedResult<ProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<ProductDto>>> List(
        [FromQuery(Name = "")] ListProductsQuery query,
        CancellationToken cancellationToken) =>
        await service.ListAsync(query.ToFilter(), query.ToPageRequest(), cancellationToken);

    [HttpGet("{id}")]
    [EndpointSummary("Consulta um produto.")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetById(long id, CancellationToken cancellationToken) =>
        await service.GetByIdAsync(id, cancellationToken);

    [HttpPut("{id}")]
    [EndpointSummary("Substitui os dados cadastrais de um produto, sem alterar o saldo.")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProductDto>> Update(
        long id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request.ToInput(), cancellationToken);

    [HttpPatch("{id}/status")]
    [EndpointSummary("Ativa ou inativa um produto.")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProductDto>> ChangeStatus(
        long id,
        [FromBody] ChangeStatusRequest request,
        CancellationToken cancellationToken) =>
        await service.ChangeStatusAsync(id, request.IsActive.GetValueOrDefault(), cancellationToken);
}
