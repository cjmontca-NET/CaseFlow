using CaseFlow.Cases.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace CaseFlow.Cases.Api;

/// <summary>Maps business rule violations to RFC 9457 problem details (HTTP 422).</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException) return false;

        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Title = "Business rule violated", Detail = domainException.Message, Status = 422 }
        });
    }
}
