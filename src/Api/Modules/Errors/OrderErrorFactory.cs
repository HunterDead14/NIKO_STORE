using Application.Orders.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Api.Modules.Errors;

public static class OrderErrorFactory
{
    public static ObjectResult ToObjectResult(this OrderException error)
    {
        var (statusCode, type, title) = error switch
        {
            OrderNotFoundException => (
                StatusCodes.Status404NotFound,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                error.Message),
            OrderUserNotFoundException => (
                StatusCodes.Status404NotFound,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                error.Message),
            OrderProductsNotFoundException => (
                StatusCodes.Status404NotFound,
                "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                "One or more products were not found"),
            OrderInsufficientStockException => (
                StatusCodes.Status409Conflict,
                "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                "Not enough stock for one or more products"),
            OrderAlreadyCancelledException => (
                StatusCodes.Status409Conflict,
                "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                error.Message),
            OrderUnhandledException => (
                StatusCodes.Status500InternalServerError,
                "https://tools.ietf.org/html/rfc9110#section-15.6.1",
                error.Message),
            _ => throw new NotImplementedException(
                $"Error '{error.GetType().Name}' is not mapped to an HTTP status code."),
        };

        var problemDetails = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = statusCode,
        };

        if (error is OrderProductsNotFoundException productsNotFound)
        {
            problemDetails.Extensions["missingProductIds"] = productsNotFound.MissingProductIds
                .Select(id => id.Value)
                .ToList();
        }

        if (error is OrderInsufficientStockException insufficientStock)
        {
            problemDetails.Extensions["insufficientStockProductIds"] = insufficientStock.ProductIds
                .Select(id => id.Value)
                .ToList();
        }

        return new ObjectResult(problemDetails)
        {
            StatusCode = statusCode,
        };
    }
}
