using Application.ProductReviews.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class ProductReviewErrorFactory
{
    public static ObjectResult ToObjectResult(this ProductReviewException error)
    {
        var (statusCode, type) = error switch
        {
            ProductReviewAlreadyExistsException => (
                StatusCodes.Status409Conflict,
                "https://tools.ietf.org/html/rfc9110#section-15.5.10"),
            ProductReviewNotFoundException => (
                StatusCodes.Status404NotFound,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5"),
            ProductReviewOwnerNotFoundException => (
                StatusCodes.Status404NotFound,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5"),
            ProductReviewUnhandledException => (
                StatusCodes.Status500InternalServerError,
                "https://tools.ietf.org/html/rfc9110#section-15.6.1"),
            _ => throw new NotImplementedException(
                $"Error '{error.GetType().Name}' is not mapped to an HTTP status code."),
        };

        return new ObjectResult(new ProblemDetails
        {
            Type = type,
            Title = error.Message,
            Status = statusCode,
        })
        {
            StatusCode = statusCode,
        };
    }
}
