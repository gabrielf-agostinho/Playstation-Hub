using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using PlayStationHub.Application.Common;
using PlayStationHub.Domain.Common;

namespace PlayStationHub.Api.ErrorHandling;

/// <summary>Turns validation failures raised by the application and domain layers into 400 responses.</summary>
internal sealed class ValidationExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (field, message) = exception switch
        {
            RequestValidationException e => (e.Field, e.Message),
            DomainValidationException e => (e.Field, e.Message),
            _ => (null, null),
        };

        if (message is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        var problem = new HttpValidationProblemDetails(new Dictionary<string, string[]>
        {
            [JsonNamingPolicy.CamelCase.ConvertName(field ?? string.Empty)] = [message],
        })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Dados inválidos.",
            Detail = message,
        };

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        }).ConfigureAwait(false);
    }
}
