using Slotly.Api.Features.Scheduling.Domain;
using Slotly.Api.Persistence;
using Slotly.Api.Platform.Tenancy;


namespace Slotly.Api.Features.Scheduling;


using Microsoft.EntityFrameworkCore;
public static class CreateInstructor
{
    public sealed record Command(
        string? Name,
        string? TimeZoneId,
        IReadOnlyCollection<Guid>? ServiceIds);

    public sealed record Response(
        Guid Id,
        string Name,
        string TimeZoneId);

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/instructors", Handle);

    private static async Task<IResult> Handle(
        Command req,
        SlotlyDbContext db,
        ITenantContext tenant,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();

        var name = req.Name?.Trim();
        var timeZoneId = req.TimeZoneId?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Name is required."];
        }

        if (!IsValidTimeZoneId(timeZoneId))
        {
            errors["timeZoneId"] =
                ["Must be a valid IANA time zone ID, e.g. America/Vancouver."];
        }

        var serviceIds = req.ServiceIds?.ToArray() ?? [];

        if (serviceIds.Any(id => id == Guid.Empty))
        {
            errors["serviceIds"] = ["Service IDs cannot be empty."];
        }

        if (serviceIds.Distinct().Count() != serviceIds.Length)
        {
            errors["serviceIds"] = ["Duplicate service IDs are not allowed."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }
        // Verify that all requested services belong to this tenant.
        if (serviceIds.Length > 0)
        {
            var existingServiceIds = await db.Services
                .Where(s =>
                    s.TenantId == tenant.Tenant.Id &&
                    serviceIds.Contains(s.Id))
                .Select(s => s.Id)
                .ToListAsync(ct);

            if (existingServiceIds.Count != serviceIds.Length)
            {
                return Results.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["serviceIds"] =
                        ["One or more services do not exist or are unavailable."]
                    });
            }
        }

        var instructor = new Instructor(
            tenant.Tenant.Id,
            name!,
            timeZoneId!);

        db.Instructors.Add(instructor);

        // Create instructor-service assignments.
        foreach (var serviceId in serviceIds)
        {
            db.InstructorServices.Add(
                new InstructorService(
                    tenant.Tenant.Id,
                    instructor.Id,
                    serviceId));
        }

        await db.SaveChangesAsync(ct);

        return Results.Created(
            $"/instructors/{instructor.Id}",
            new Response(
                instructor.Id,
                instructor.Name,
                instructor.TimeZoneId));
    }

    private static bool IsValidTimeZoneId(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return false;
        }

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}
