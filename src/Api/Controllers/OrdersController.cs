using Api.Dtos;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Orders.Commands;
using Application.Orders.Exceptions;
using Domain.Orders;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("orders")]
public sealed class OrdersController(ISender sender, IOrderQueries orderQueries) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> Create(
        [FromBody] CreateOrderDto request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.Match<ActionResult<OrderDto>>(
            order => CreatedAtAction(
                nameof(GetById),
                new { id = order.Id.Value },
                OrderDto.FromDomainModel(order)),
            error => error.ToObjectResult());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var order = await orderQueries.GetByIdAsync(new OrderId(id), cancellationToken);

        return order.Match<ActionResult<OrderDto>>(
            value => Ok(OrderDto.FromDomainModel(value)),
            () => new OrderNotFoundException(new OrderId(id)).ToObjectResult());
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelOrderCommand(id), cancellationToken);

        return result.Match<ActionResult<OrderDto>>(
            order => Ok(OrderDto.FromDomainModel(order)),
            error => error.ToObjectResult());
    }
}
