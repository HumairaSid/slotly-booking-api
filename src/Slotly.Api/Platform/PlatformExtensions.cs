using System.Diagnostics;

using FluentValidation;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;

using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

using Slotly.Api.Platform.Http;
using Slotly.Api.Platform.Tenancy;
using Slotly.Api.Persistence;

namespace Slotly.Api.Platform;

public static class PlatformExtensions
{
    public static WebApplicationBuilder AddPlatform(this WebApplicationBuilder builder)
    {
        IServiceCollection services = builder.Services;

        // Logging: JSON to stdout, levels from config, CorrelationId/TenantId via LogContext.
        // AddSerilog (not a static bootstrap logger) so WebApplicationFactory can start many hosts in tests.
        services.AddSerilog((sp, logger) => logger
            .ReadFrom.Configuration(sp.GetRequiredService<IConfiguration>())
            .ReadFrom.Services(sp)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "Slotly.Api")
            .WriteTo.Console(new RenderedCompactJsonFormatter()));

        services.AddSingleton(TimeProvider.System);

        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = ctx =>
            {
                ctx.ProblemDetails.Instance ??= ctx.HttpContext.Request.Path;
                ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
                ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.GetCorrelationId();
            });
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddValidatorsFromAssembly(typeof(PlatformExtensions).Assembly, includeInternalTypes: true);
        services.Configure<TenantOptions>(builder.Configuration.GetSection(TenantOptions.SectionName));
        services.AddSingleton<ITenantDirectory, ConfigurationTenantDirectory>();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());

        services.AddDbContext<SlotlyDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider
                .GetRequiredService<IConfiguration>()
                .GetConnectionString("Slotly")
                ?? throw new InvalidOperationException(
                    "Connection string 'Slotly' is required to use the database.");

            options.UseNpgsql(connectionString);
        });

        services.AddHealthChecks();

        return builder;
    }

    public static WebApplication UsePlatform(this WebApplication app)
    {
        // Order matters:
        // 1. correlation first, so everything after it is tagged
        // 2. request logging outside the exception handler, so it records the final 500
        // 3. exception handler, then status-code pages (404/405 as Problem Details)
        app.UseMiddleware<CorrelationIdMiddleware>();

        app.UseSerilogRequestLogging(options =>
            options.GetLevel = (httpContext, _, exception) =>
                exception is not null || httpContext.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : httpContext.Request.Path.StartsWithSegments("/health")
                        ? LogEventLevel.Verbose
                        : LogEventLevel.Information);

        app.UseExceptionHandler();
        app.UseStatusCodePages();

        return app;
    }

    public static WebApplication MapPlatformEndpoints(this WebApplication app)
    {
        // Liveness: process is up, runs no checks. Readiness: only checks tagged "ready" (DB later).
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready")
        });

        return app;
    }
}