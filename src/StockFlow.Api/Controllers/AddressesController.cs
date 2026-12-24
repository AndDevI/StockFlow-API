using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;
using StockFlow.Application.DTOs;
using StockFlow.Application.Services;

namespace StockFlow.Api.Controllers;

[Route("api/v1/addresses")]
public sealed class AddressesController(AddressService service) : ApiControllerBase
{
    [HttpGet("zip/{cep}")]
    [EndpointSummary("Consulta um endereço pelo CEP no ViaCEP. O cadastro de clientes não depende desta consulta.")]
    [ProducesResponseType<AddressDto>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status502BadGateway)]
    [ProducesProblem(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<AddressDto>> GetByZipCode(string cep, CancellationToken cancellationToken) =>
        await service.GetByZipCodeAsync(cep, cancellationToken);
}
