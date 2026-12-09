using Serilog.Context;

namespace Slotly.Api.Platform.Http;

public static class HttpContextCorrelationExtensions
{
    public static string GetCorrelationId(this HttpContext context) =>
        context.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out object? value) && value is string id
            ? id
            : context.TraceIdentifier;
}

internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "Slotly.CorrelationId";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        string correlationId = ResolveCorrelationId(context.Request);
        context.Items[ItemKey] = correlationId;

        // OnStarting, not a direct set: the exception handler clears response headers.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    // Accept the caller's ID only if it is short and boring. This blocks log injection
    // (newlines, JSON fragments) and unbounded values. Otherwise generate our own.
    private static string ResolveCorrelationId(HttpRequest request)
    {
        string incoming = request.Headers[HeaderName].ToString();

        bool isSafe = incoming.Length is > 0 and <= MaxLength
            && incoming.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

        return isSafe ? incoming : Guid.NewGuid().ToString("N");
    }
}