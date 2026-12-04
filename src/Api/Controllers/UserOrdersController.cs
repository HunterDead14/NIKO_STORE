using Api.Dtos;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Orders.Exceptions;
using Domain.Users;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("users/{userId:guid}/orders")]
public sealed class UserOrdersController(IUserQueries userQueries, IOrderQueries orderQueries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<OrderDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> GetAll(Guid userId, CancellationToken cancellationToken)
    {
        var id = new UserId(userId);
        var user = await userQueries.GetByIdAsync(id, cancellationToken);

        return user.IsSome
            ? Ok((await orderQueries.GetByUserIdAsync(id, cancellationToken))
                .Select(OrderDto.FromDomainModel)
                .ToList())
            : new OrderUserNotFoundException(id).ToObjectResult();
    }
}
