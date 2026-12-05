using Api.Dtos;
using Api.Modules.Errors;
using Application.Common.Interfaces.Queries;
using Application.ProductReviews.Commands;
using Application.ProductReviews.Exceptions;
using Domain.Products;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("products/{productId:guid}/reviews")]
public sealed class ProductReviewsController(
    ISender sender,
    IProductQueries productQueries,
    IProductReviewQueries productReviewQueries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductReviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ProductReviewDto>>> GetAll(
        Guid productId,
        CancellationToken cancellationToken)
    {
        var id = new ProductId(productId);

        return await productQueries.ExistsAsync(id, cancellationToken)
            ? Ok((await productReviewQueries.GetByProductIdAsync(id, cancellationToken))
                .Select(ProductReviewDto.FromDomainModel)
                .ToList())
            : new ProductReviewOwnerNotFoundException(id).ToObjectResult();
    }

    [HttpGet("{reviewId:guid}")]
    [ProducesResponseType(typeof(ProductReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductReviewDto>> GetById(
        Guid productId,
        Guid reviewId,
        CancellationToken cancellationToken)
    {
        var id = new ProductId(productId);
        var review = await productReviewQueries.GetByIdAsync(id, new ProductReviewId(reviewId), cancellationToken);

        return await review.MatchAsync(
            Some: value => Task.FromResult<ActionResult<ProductReviewDto>>(Ok(ProductReviewDto.FromDomainModel(value))),
            None: () => NotFoundResultAsync(id, new ProductReviewId(reviewId), cancellationToken));
    }

    [Authorize]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProductReviewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ProductReviewDto>> Create(
        Guid productId,
        [FromBody] CreateProductReviewDto request,
        CancellationToken cancellationToken)
    {
        var command = new CreateProductReviewCommand(
            productId,
            request.AuthorName,
            request.Rating,
            request.Comment);

        var result = await sender.Send(command, cancellationToken);

        return result.Match<ActionResult<ProductReviewDto>>(
            review => CreatedAtAction(
                nameof(GetById),
                new { productId, reviewId = review.Id.Value },
                ProductReviewDto.FromDomainModel(review)),
            error => error.ToObjectResult());
    }

    [Authorize]
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProductReviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductReviewDto>> Update(
        Guid productId,
        [FromBody] UpdateProductReviewDto request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateProductReviewCommand(
            productId,
            request.Id,
            request.Rating,
            request.Comment);

        var result = await sender.Send(command, cancellationToken);

        return result.Match<ActionResult<ProductReviewDto>>(
            review => Ok(ProductReviewDto.FromDomainModel(review)),
            error => error.ToObjectResult());
    }

    [Authorize]
    [HttpDelete("{reviewId:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid productId, Guid reviewId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteProductReviewCommand(productId, reviewId), cancellationToken);

        return result.Match<IActionResult>(
            _ => NoContent(),
            error => error.ToObjectResult());
    }

    private async Task<ActionResult<ProductReviewDto>> NotFoundResultAsync(
        ProductId productId,
        ProductReviewId reviewId,
        CancellationToken cancellationToken)
        => await productQueries.ExistsAsync(productId, cancellationToken)
            ? new ProductReviewNotFoundException(reviewId).ToObjectResult()
            : new ProductReviewOwnerNotFoundException(productId).ToObjectResult();
}
