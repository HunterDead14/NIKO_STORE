using Api.Dtos;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Users.Commands;
using Application.Users.Exceptions;
using Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("users")]
public sealed class UsersController(ISender sender, IUserQueries userQueries) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(
        [FromBody] CreateUserDto request,
        CancellationToken cancellationToken)
    {
        var command = new RegisterUserCommand(request.Email, request.Password, request.DisplayName);

        var result = await sender.Send(command, cancellationToken);

        return result.Match<ActionResult<UserDto>>(
            user => CreatedAtAction(
                nameof(GetById),
                new { id = user.Id.Value },
                UserDto.FromDomainModel(user)),
            error => error.ToObjectResult());
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var user = await userQueries.GetByIdAsync(new UserId(id), cancellationToken);

        return user.Match<ActionResult<UserDto>>(
            value => Ok(UserDto.FromDomainModel(value)),
            () => new UserNotFoundException(new UserId(id)).ToObjectResult());
    }
}
