using Api.Dtos;
using Api.Modules.Auth;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Orders.Commands;
using Application.Orders.Exceptions;
using Application.Orders.Filters;
using Domain.Orders;
using Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Authorize]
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
        if (User.GetUserId() is not { } currentUserId)
        {
            return Unauthorized();
        }

        var requestedUserId = request.UserId is null || request.UserId == Guid.Empty
            ? currentUserId
            : request.UserId.Value;

        if (!User.IsAdmin() && requestedUserId != currentUserId)
        {
            return Forbid();
        }

        var result = await sender.Send(request.ToCommand(requestedUserId), cancellationToken);

        return result.Match<ActionResult<OrderDto>>(
            order => CreatedAtAction(
                nameof(GetById),
                new { id = order.Id.Value },
                OrderDto.FromDomainModel(order)),
            error => error.ToObjectResult());
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [ProducesResponseType(typeof(IReadOnlyList<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> GetAll(
        [FromQuery] OrderStatus? status,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var filter = new OrderFilter(status, userId is { } id ? new UserId(id) : null);
        var orders = await orderQueries.GetAllAsync(filter, cancellationToken);

        return Ok(orders.Select(OrderDto.FromDomainModel).ToList());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } currentUserId)
        {
            return Unauthorized();
        }

        var order = await orderQueries.GetByIdAsync(new OrderId(id), cancellationToken);

        return order.Match<ActionResult<OrderDto>>(
            value => User.IsAdmin() || value.UserId.Value == currentUserId
                ? Ok(OrderDto.FromDomainModel(value))
                : Forbid(),
            () => new OrderNotFoundException(new OrderId(id)).ToObjectResult());
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } currentUserId)
        {
            return Unauthorized();
        }

        var existing = await orderQueries.GetByIdAsync(new OrderId(id), cancellationToken);
        if (existing.IsNone)
        {
            return new OrderNotFoundException(new OrderId(id)).ToObjectResult();
        }

        if (!User.IsAdmin() &&
            existing.Match(value => value.UserId.Value, () => Guid.Empty) != currentUserId)
        {
            return Forbid();
        }

        var result = await sender.Send(new CancelOrderCommand(id), cancellationToken);

        return result.Match<ActionResult<OrderDto>>(
            order => Ok(OrderDto.FromDomainModel(order)),
            error => error.ToObjectResult());
    }
}
