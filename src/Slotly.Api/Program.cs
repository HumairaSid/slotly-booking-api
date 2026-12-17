using Slotly.Api.Persistence;
using Slotly.Api.Platform;
using Slotly.Api.Platform.Tenancy;
using Slotly.Api.Features.Scheduling;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.AddPlatform();
builder.AddPersistence();
builder.AddScheduling();

WebApplication app = builder.Build();
app.UsePlatform();
app.MapPlatformEndpoints();

// Temporary smoke-test endpoint for tenancy. Delete once real slices exist.
app.MapGet("/whoami", (ITenantContext tenant) => new { tenant.Tenant.Id, tenant.Tenant.Name })
    .RequireTenant();

app.Run();

// Lets WebApplicationFactory<Program> see the entry point from the test projects.
public partial class Program
{
}