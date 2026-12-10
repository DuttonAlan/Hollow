using Hollow.Server.Services.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Hollow.Server.Controllers.Filters;

/// <summary>
/// Turns the exceptions services throw for expected failures into responses. Any other exception is a bug or an
/// outage and passes through.
/// </summary>
public sealed class ServiceExceptionFilter : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext context)
    {
        IResult? result = context.Exception switch
        {
            NotFoundException => TypedResults.NotFound(),
            ValidationException ex => TypedResults.ValidationProblem(ex.Errors),
            UnauthorizedException ex => TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status401Unauthorized),
            ForbiddenException ex => TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden),
            FileTooLargeException ex => TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status413PayloadTooLarge),
            _ => null,
        };

        if (result is not null)
        {
            await result.ExecuteAsync(context.HttpContext);
            context.Result = new EmptyResult();
            context.ExceptionHandled = true;
        }
    }
}
