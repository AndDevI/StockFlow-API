using Microsoft.AspNetCore.Mvc;
using StockFlow.Api.Configuration;

namespace StockFlow.Api.Controllers;

[ApiController]
[ProducesProblem(StatusCodes.Status400BadRequest)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
public abstract class ApiControllerBase : ControllerBase;
