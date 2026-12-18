using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using FluentValidation;

using Microsoft.AspNetCore.Mvc;
using Slotly.Api.Persistence;
using Slotly.Api.Platform.Tenancy;
using Slotly.Api.Platform.Validation;
using Slotly.Api.Platform;
using Slotly.Api.Platform.Http;
using Slotly.Api.Features.Bookings.Domain;
using Slotly.Api.Features.Scheduling.Contracts;

using Microsoft.EntityFrameworkCore;

namespace Slotly.Api.Features.Bookings;



public static class CreateBooking
{
    private const int MaxIdempotencyKeyLength = 200;
    private const int MaxAttempts = 3;
    // Bound from the JSON body. TenantId is NOT in the body: it comes from the API key.
    public sealed record Command(
        Guid ServiceId,
        Guid InstructorId,
        DateTimeOffset StartsAt,
        Guid CustomerId
       );

    public sealed record Response(
        Guid BookingId,
        string Status,
        DateTimeOffset StartsAt,
        DateTimeOffset EndsAt,
        DateTimeOffset HoldExpiresAt,
        long DepositMinor,
        string Currency);

    //Validator
    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator(TimeProvider clock)
        {
            RuleFor(x => x.ServiceId).NotEmpty();
            RuleFor(x => x.InstructorId).NotEmpty();

            RuleFor(x => x.StartsAt)
                .Must(startsAt => startsAt > clock.GetUtcNow())
                .WithMessage("Start time must be in the future.");

            RuleFor(x => x.CustomerId).NotEmpty()
                .WithMessage("CustomerId must be a non-empty GUID.");
        }
    }

    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("", Handle)
            .RequireTenant()
            .WithValidation<RouteHandlerBuilder, Command>()
            .WithName("CreateBooking")
            .WithSummary("Hold a booking slot")
            .WithDescription("Creates a booking hold if the instructor is available. Retries with the same Idempotency-Key replay the original response.")
            .Produces<Response>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> Handle(
        Command command,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        SlotlyDbContext db,
        ITenantContext tenant,
        TimeProvider clock,
                ISchedulingReader scheduling,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        ILogger logger = loggerFactory.CreateLogger(nameof(CreateBooking));

        Result<Response> result;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                result = await Execute(
                    command, idempotencyKey, db, tenant, clock, scheduling, logger, ct);
                break;
            }
            catch (Exception exception) when (
                FindPostgresException(exception)?.SqlState == Npgsql.PostgresErrorCodes.DeadlockDetected)
            {
                db.ChangeTracker.Clear();
                logger.LogWarning("Deadlock while booking, attempt {Attempt}", attempt);

                if (attempt == MaxAttempts)
                {
                    result = Result<Response>.Failure(Error.Conflict(
                        "booking.slot_unavailable",
                        "The slot is being booked by another request. Please retry."));
                    break;
                }
            }
        }
        return result.ToHttpResult(response =>
       Results.Created($"/bookings/{response.BookingId}", response));
    }

    private static async Task<Result<Response>> Execute(
        Command command,
        string? idempotencyKey,
        SlotlyDbContext db,
        ITenantContext tenant,
        TimeProvider clock,
        ISchedulingReader scheduling,
        ILogger logger,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            return Result<Response>.Failure(Error.Validation(
                "booking.idempotency_key_invalid",
                $"Idempotency-Key is required and must be at most {MaxIdempotencyKeyLength} characters."));
        }

        Guid tenantId = tenant.Tenant.Id;
        Guid customerId = command.CustomerId;
        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset startsAt = command.StartsAt.ToUniversalTime();
        byte[] requestHash = CreateRequestHash(command.ServiceId, command.InstructorId, startsAt, customerId);

        BookingIdempotencyRecord? priorRequest = await db.BookingIdempotencyRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(record => record.Key == idempotencyKey, ct);
        if (priorRequest is not null)
        {
            return ReplayOrConflict(priorRequest, requestHash);
        }


        var (service, endsAt, failure) = await CheckValidScheduling(
     command.ServiceId,
     command.InstructorId,
     scheduling,
     startsAt,
     ct);
        if (failure is not null)
        {
            return failure;
        }

        if (!await db.Customers.AnyAsync(customer => customer.Id == customerId, ct))
        {
            return Result<Response>.Failure(Error.NotFound(
                "booking.customer_not_found",
                "The customer does not exist."));
        }
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Release stale holds before checking availability. The exclusion constraint
        // provides the final concurrency-safe guard at insert time.
        await db.Bookings
            .Where(booking =>
                booking.InstructorId == command.InstructorId &&
                booking.Status == Domain.BookingStatus.Held &&
                booking.HoldExpiresAtUtc <= now)
            .ExecuteUpdateAsync(update => update
                .SetProperty(booking => booking.Status, Domain.BookingStatus.Expired)
                .SetProperty(booking => booking.UpdatedAtUtc, now), ct);

        bool overlaps = await db.Bookings.AnyAsync(booking =>
            booking.InstructorId == command.InstructorId &&
            (booking.Status == Domain.BookingStatus.Held ||
             booking.Status == Domain.BookingStatus.Confirmed) &&
            booking.StartsAtUtc < endsAt &&
            startsAt < booking.EndsAtUtc, ct);
        if (overlaps)
        {
            BookingIdempotencyRecord? sameRequest = await db.BookingIdempotencyRecords
    .AsNoTracking()
    .SingleOrDefaultAsync(record => record.Key == idempotencyKey, ct);
            if (sameRequest is not null)
            {
                return ReplayOrConflict(sameRequest, requestHash);
            }

            logger.LogInformation("Slot taken for instructor {InstructorId}", command.InstructorId);
            return Result<Response>.Failure(Error.Conflict(
                "booking.slot_unavailable",
                "The instructor already has a booking during that time."));
        }

        Domain.Booking booking = Domain.Booking.Create(
            tenantId,
            command.ServiceId,
            command.InstructorId,
            customerId,
            startsAt,
            endsAt,
            service!.DepositMinor,
            service.Currency,
            TimeSpan.FromMinutes(15),
            now);

        var response = new Response(
            booking.Id,
            booking.Status.ToString(),
            booking.StartsAtUtc,
            booking.EndsAtUtc,
            booking.HoldExpiresAtUtc,
            booking.DepositMinor,
            booking.Currency);

        db.Bookings.Add(booking);
        db.BookingIdempotencyRecords.Add(new BookingIdempotencyRecord(
            tenantId,
            idempotencyKey,
            requestHash,
            JsonSerializer.Serialize(response),
            now));

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Result<Response>.Success(response);
        }
        catch (DbUpdateException exception) when (FindPostgresException(exception) is { } postgresException)
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();

            if (postgresException.ConstraintName is BookingIdempotencyRecord.UniqueConstraintName or "ex_booking_instructor_time")
            {
                BookingIdempotencyRecord? concurrentRequest = await db.BookingIdempotencyRecords
                    .AsNoTracking()
                    .SingleOrDefaultAsync(record => record.Key == idempotencyKey, ct);
                if (concurrentRequest is not null)
                {
                    return ReplayOrConflict(concurrentRequest, requestHash);
                }
            }

            if (postgresException.ConstraintName == "ex_booking_instructor_time")
            {
                return Result<Response>.Failure(Error.Conflict(
                    "booking.slot_unavailable",
                    "The instructor already has a booking during that time."));
            }

            throw;
        }
    }

    private static async Task<(
    ServiceInfo? Service,
    DateTimeOffset EndsAt,
    Result<Response>? Failure)> CheckValidScheduling(
        Guid serviceId,
        Guid instructorId,
        ISchedulingReader scheduling,
        DateTimeOffset startsAt,
        CancellationToken ct)
    {
        ServiceInfo? service = await scheduling.GetServiceAsync(serviceId, ct);
        if (service is null)
        {
            return (null, default, Result<Response>.Failure(Error.NotFound(
                "booking.service_not_found",
                "The requested service does not exist.")));
        }

        bool instructorOffersService = await scheduling.InstructorOffersAsync(
            instructorId, serviceId, ct);

        if (!instructorOffersService)
        {
            return (null, default, Result<Response>.Failure(Error.Unprocessable(
                "booking.instructor_service_mismatch",
                "The instructor does not offer this service.")));
        }

        DateTimeOffset endsAt;
        try
        {
            endsAt = startsAt.AddMinutes(service.DurationMinutes);
        }
        catch (ArgumentOutOfRangeException)
        {
            return (null, default, Result<Response>.Failure(Error.Validation(
                "booking.start_time_invalid",
                "The requested start time is outside the supported range.")));
        }
        if (!await scheduling.IsAvailableAsync(instructorId, startsAt, endsAt, ct))
        {
            return (null, default, Result<Response>.Failure(Error.Conflict(
                "booking.slot_unavailable",
                "The instructor is not available at that time.")));
        }
        return (service, endsAt, null);
    }

    private static Result<Response> ReplayOrConflict(
        BookingIdempotencyRecord priorRequest,
        byte[] requestHash)
    {
        if (!CryptographicOperations.FixedTimeEquals(priorRequest.RequestHash, requestHash))
        {
            return Result<Response>.Failure(Error.Conflict(
                "booking.idempotency_key_reused",
                "The Idempotency-Key was already used with a different request."));
        }

        Response response = JsonSerializer.Deserialize<Response>(priorRequest.ResponseJson)
            ?? throw new InvalidOperationException("The stored idempotency response is invalid.");
        return Result<Response>.Success(response);
    }

    private static byte[] CreateRequestHash(
        Guid serviceId,
        Guid instructorId,
        DateTimeOffset startsAt,
        Guid customerId)
    {
        byte[] request = JsonSerializer.SerializeToUtf8Bytes(
            new IdempotencyRequest(serviceId, instructorId, startsAt, customerId));
        return SHA256.HashData(request);
    }

    private static Npgsql.PostgresException? FindPostgresException(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is Npgsql.PostgresException postgresException)
            {
                return postgresException;
            }
        }

        return null;
    }

    private sealed record IdempotencyRequest(
        Guid ServiceId,
        Guid InstructorId,
        DateTimeOffset StartsAt,
        Guid CustomerId);
}