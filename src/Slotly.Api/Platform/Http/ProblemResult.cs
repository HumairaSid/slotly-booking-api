using Microsoft.AspNetCore.Mvc;

namespace Slotly.Api.Platform.Http;

/// <summary>
/// Writes a ProblemDetails through IProblemDetailsService so that every error
/// (handler results, filters, exceptions) gets the same enrichment (traceId, correlationId).
/// </summary>
internal sealed class ProblemResult(ProblemDetails problem) : IResult
{
    public async Task ExecuteAsync(HttpContext httpContext)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;

        IProblemDetailsService service = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        bool written = await service.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });

        if (!written)
        {
            // Client sent an Accept header the default writer can't satisfy. Still return JSON.
            await TypedResults.Problem(problem).ExecuteAsync(httpContext);
        }
    }
}