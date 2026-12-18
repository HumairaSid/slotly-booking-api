using Slotly.Api.Platform.Tenancy;
using Slotly.Api.Features.Bookings;
using Slotly.Api.Features.Scheduling;

namespace Slotly.Api;

public static class ApiEndpoints
{
    public static WebApplication MapApi(this WebApplication app)
    {
        // Boundary 1: tenant API (API key)
        RouteGroupBuilder tenant = app.MapGroup(string.Empty).RequireTenant();

        RouteGroupBuilder instructors = tenant.MapGroup("/instructors").WithTags("Scheduling");
        CreateInstructor.Map(instructors);

        RouteGroupBuilder bookings = tenant.MapGroup("/bookings").WithTags("Booking");
        CreateBooking.Map(bookings);

        // Boundary 2: PSP webhooks (HMAC signature, no tenant)
        RouteGroupBuilder webhooks = app.MapGroup("/webhooks").WithTags("Payments");
        // webhooks.RequireWebhookSignature(); PspWebhook.Map(webhooks);

        return app;
    }
}