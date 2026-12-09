using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

using Serilog;
using Serilog.Context;

using Slotly.Api.Platform.Http;

namespace Slotly.Api.Platform.Tenancy;

/// <summary>What the rest of the app may know about the calling tenant. Never contains the key hash.</summary>
public sealed record TenantInfo(Guid Id, string Name, string TimeZoneId);

public interface ITenantContext
{
    TenantInfo Tenant { get; }
}

/// <summary>Looks up a tenant by the SHA-256 of its API key. Swap for an EF-backed version later.</summary>
public interface ITenantDirectory
{
    Task<TenantInfo?> FindByApiKeyHashAsync(byte[] apiKeyHash, CancellationToken cancellationToken);
}

public sealed class TenantOptions
{
    public const string SectionName = "Tenancy";

    public List<TenantEntry> Tenants { get; init; } = [];
}

public sealed class TenantEntry
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string TimeZoneId { get; init; } = "UTC";

    public string ApiKeySha256 { get; init; } = string.Empty;
}

internal sealed class TenantContext : ITenantContext
{
    private TenantInfo? _tenant;

    public TenantInfo Tenant => _tenant
        ?? throw new InvalidOperationException("No tenant resolved for this request. Is the endpoint missing RequireTenant()?");

    public void Set(TenantInfo tenant) => _tenant = tenant;
}

internal sealed class ConfigurationTenantDirectory : ITenantDirectory
{
    private readonly (TenantInfo Tenant, byte[] Hash)[] _tenants;

    public ConfigurationTenantDirectory(IOptions<TenantOptions> options)
    {
        _tenants = options.Value.Tenants
            .Select(t => (new TenantInfo(t.Id, t.Name, t.TimeZoneId), Convert.FromHexString(t.ApiKeySha256)))
            .ToArray();
    }

    public Task<TenantInfo?> FindByApiKeyHashAsync(byte[] apiKeyHash, CancellationToken cancellationToken)
    {
        TenantInfo? match = null;

        // Compare against every tenant, no early exit, so response time doesn't reveal which one matched.
        foreach ((TenantInfo tenant, byte[] hash) in _tenants)
        {
            if (CryptographicOperations.FixedTimeEquals(hash, apiKeyHash))
            {
                match = tenant;
            }
        }

        return Task.FromResult(match);
    }
}

internal sealed class RequireTenantFilter(
    ITenantDirectory directory,
    TenantContext tenantContext,
    IDiagnosticContext diagnosticContext) : IEndpointFilter
{
    public const string HeaderName = "X-Api-Key";

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        HttpContext http = context.HttpContext;

        if (!http.Request.Headers.TryGetValue(HeaderName, out StringValues header)
            || header.Count != 1
            || string.IsNullOrWhiteSpace(header[0]))
        {
            return InvalidKey();
        }

        // The raw key is hashed immediately and never stored or logged.
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(header[0]!));

        TenantInfo? tenant = await directory.FindByApiKeyHashAsync(hash, http.RequestAborted);
        if (tenant is null)
        {
            return InvalidKey();
        }

        tenantContext.Set(tenant);
        diagnosticContext.Set("TenantId", tenant.Id); // lands on the request-completed log line

        using (LogContext.PushProperty("TenantId", tenant.Id)) // lands on every log inside the handler
        {
            return await next(context);
        }
    }

    // Same response for missing and wrong keys so callers can't probe.
    private static IResult InvalidKey() =>
        Error.Unauthorized("auth.invalid_api_key", "A valid API key is required in the X-Api-Key header.").ToProblem();
}

public static class TenancyEndpointExtensions
{
    public static TBuilder RequireTenant<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter<TBuilder, RequireTenantFilter>();
}