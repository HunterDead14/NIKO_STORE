using System.Security.Claims;
using Api.Dtos;
using Api.Modules.Auth;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.Users.Commands;
using Application.Users.Exceptions;
using Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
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

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetMe(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var user = await userQueries.GetByIdAsync(new UserId(userId), cancellationToken);

        return user.Match<ActionResult<UserDto>>(
            value => Ok(UserDto.FromDomainModel(value)),
            () => new UserNotFoundException(new UserId(userId)).ToObjectResult());
    }

    [Authorize]
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } currentUserId)
        {
            return Unauthorized();
        }

        if (!User.IsAdmin() && currentUserId != id)
        {
            return Forbid();
        }

        var user = await userQueries.GetByIdAsync(new UserId(id), cancellationToken);

        return user.Match<ActionResult<UserDto>>(
            value => Ok(UserDto.FromDomainModel(value)),
            () => new UserNotFoundException(new UserId(id)).ToObjectResult());
    }
}
