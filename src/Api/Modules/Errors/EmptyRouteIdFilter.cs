using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Api.Modules.Errors;

public sealed class EmptyRouteIdFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var errors = context.ActionDescriptor.Parameters
            .Where(parameter => parameter.ParameterType == typeof(Guid)
                && parameter.BindingInfo?.BindingSource == BindingSource.Path
                && context.ActionArguments.TryGetValue(parameter.Name, out var value)
                && value is Guid id
                && id == Guid.Empty)
            .ToDictionary(
                parameter => parameter.Name,
                parameter => new[] { $"'{parameter.Name}' must not be empty." });

        if (errors.Count == 0)
        {
            return;
        }

        context.Result = new BadRequestObjectResult(new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
        });
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
