namespace Slotly.Api.Features.Booking;

using FluentValidation;

using Microsoft.AspNetCore.Http.HttpResults;

public static class CreateBooking
{
    // Bound from the JSON body. TenantId is NOT in the body: it comes from the API key.
    public sealed record Command(
        Guid ServiceId,
        Guid InstructorId,
        DateTimeOffset StartsAt,
        string CustomerName,
        string CustomerEmail);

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

            RuleFor(x => x.CustomerName).NotEmpty().MaximumLength(200);
            RuleFor(x => x.CustomerEmail).NotEmpty().MaximumLength(320).EmailAddress();
        }
    }
}