using Api.Logging;
using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Errors;

public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails, ILogger<DomainExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            DomainException domain => Conflict(domain),
            ArgumentException argument when IsFromDomain(argument) => Invalid(argument),
            _ => null
        };

        if (problem is null)
            return false;

        logger.DomainRuleViolated(exception.Message);
        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });
    }

    private static ProblemDetails Conflict(DomainException domain) => new()
    {
        Status = StatusCodes.Status409Conflict,
        Title = "Конфлікт з бізнес-правилом.",
        Detail = domain.Message,
        Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
    };

    private static ValidationProblemDetails Invalid(ArgumentException argument)
    {
        var field = string.IsNullOrEmpty(argument.ParamName)
            ? "body"
            : char.ToUpperInvariant(argument.ParamName[0]) + argument.ParamName[1..];
        var message = string.IsNullOrEmpty(argument.ParamName)
            ? argument.Message
            : argument.Message.Replace($" (Parameter '{argument.ParamName}')", "", StringComparison.Ordinal);

        return new ValidationProblemDetails(new Dictionary<string, string[]> { [field] = [message] })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Порушено інваріант доменної моделі.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
        };
    }

    private static bool IsFromDomain(ArgumentException argument) =>
        argument.TargetSite?.DeclaringType?.Assembly == typeof(DomainException).Assembly;
}
