using FluentValidation;

using Microsoft.EntityFrameworkCore;

using Slotly.Api.Features.Scheduling.Domain;
using Slotly.Api.Persistence;
using Slotly.Api.Platform;
using Slotly.Api.Platform.Http;
using Slotly.Api.Platform.Tenancy;
using Slotly.Api.Platform.Validation;

namespace Slotly.Api.Features.Scheduling;

public static class CreateInstructor
{
    private const int MaxServicesPerInstructor = 50;

    // Nullable on purpose: a missing field must reach the validator and become a 400 with
    // field errors, not a deserialization failure. TenantId is NOT in the body: it comes from the API key.
    public sealed record Command(
        string? Name,
        string? TimeZoneId,
        IReadOnlyCollection<Guid>? ServiceIds);

    public sealed record Response(
        Guid Id,
        string Name,
        string TimeZoneId);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(200);

            RuleFor(x => x.TimeZoneId)
                .NotEmpty()
                .Must(TimeZones.IsValid)
                .WithMessage("Must be a valid IANA time zone ID, e.g. America/Vancouver.");

            RuleFor(x => x.ServiceIds)
                .Must(ids => ids is null || ids.Count <= MaxServicesPerInstructor)
                .WithMessage($"At most {MaxServicesPerInstructor} services can be assigned.")
                .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
                .WithMessage("Service IDs cannot be empty.")
                .Must(ids => ids is null || ids.Distinct().Count() == ids.Count)
                .WithMessage("Duplicate service IDs are not allowed.");
        }
    }

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/instructors", Handle)
            .RequireTenant()                                    // 1st: authenticate, set tenant
            .WithValidation<RouteHandlerBuilder, Command>();    // 2nd: validate the body

    private static async Task<IResult> Handle(
        Command command,
        SlotlyDbContext db,
        ITenantContext tenant,
        CancellationToken ct)
    {
        Result<Response> result = await Execute(command, db, tenant, ct);

        return result.ToHttpResult(response =>
            Results.Created($"/instructors/{response.Id}", response));
    }

    private static async Task<Result<Response>> Execute(
        Command command,
        SlotlyDbContext db,
        ITenantContext tenant,
        CancellationToken ct)
    {
        Guid[] serviceIds = command.ServiceIds?.ToArray() ?? [];

        // The global query filter already scopes Services to this tenant,
        // so a service from another tenant simply won't be counted.
        if (serviceIds.Length > 0)
        {
            int found = await db.Services.CountAsync(s => serviceIds.Contains(s.Id), ct);
            if (found != serviceIds.Length)
            {
                return Result<Response>.Failure(Error.Validation(
                    "instructor.services_not_found",
                    "One or more services do not exist or are unavailable."));
            }
        }

        // Name and TimeZoneId are non-null here: the validation filter has already run.
        var instructor = new Instructor(tenant.Tenant.Id, command.Name!, command.TimeZoneId!);
        db.Instructors.Add(instructor);

        foreach (Guid serviceId in serviceIds)
        {
            db.InstructorServices.Add(new InstructorService(tenant.Tenant.Id, instructor.Id, serviceId));
        }

        // One SaveChanges = one transaction: the instructor and its assignments are saved together or not at all.
        await db.SaveChangesAsync(ct);

        return Result<Response>.Success(
            new Response(instructor.Id, instructor.Name, instructor.TimeZoneId));
    }
}