namespace Slotly.Api.Features.Bookings.Domain;

public sealed class Booking
{

    // EF Core needs a parameterless constructor; keep it private so
    // the only way to create a valid Booking is Booking.Create(...).
    private Booking() { }

    public Guid Id { get; private set; }

    // Multi-tenancy: every query must filter on this (global query filter in EF).
    public Guid TenantId { get; private set; }
    public Guid ServiceId { get; private set; }
    public Guid CustomerId { get; private set; }

    public Guid InstructorId { get; private set; }
    public DateTimeOffset StartsAtUtc { get; private set; }
    public DateTimeOffset EndsAtUtc { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public string? CancellationReason { get; private set; }
    // A Held booking that is not confirmed by this instant is eligible for expiry.
    public DateTimeOffset HoldExpiresAtUtc { get; private set; }

    public long DepositMinor { get; private set; }
    public string Currency { get; private set; } = null!;
    public uint Version { get; private set; }


    public static Booking Create(
        Guid tenantId,
        Guid serviceId,
        Guid instructorId,
        Guid customerId,
        DateTimeOffset startsAtUtc,
        DateTimeOffset endsAtUtc,
        long depositMinor,
     string currency,
      TimeSpan holdDuration,
        DateTimeOffset nowUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }
        if (serviceId == Guid.Empty)
        {
            throw new ArgumentException("Service is required.", nameof(serviceId));
        }
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException("Customer is required.", nameof(customerId));
        }
        if (instructorId == Guid.Empty)
        {
            throw new ArgumentException("Instructor is required.", nameof(instructorId));
        }
        if (startsAtUtc.Offset != TimeSpan.Zero || endsAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Times must be UTC.");
        }
        if (endsAtUtc <= startsAtUtc)
        {
            throw new ArgumentException("Booking must end after it starts.", nameof(endsAtUtc));
        }
        if (startsAtUtc <= nowUtc)
        {
            throw new ArgumentException("Booking must start in the future.", nameof(startsAtUtc));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(depositMinor);
        if (holdDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(holdDuration), "Hold duration must be positive.");
        }

        // A hold never outlives the slot it protects.
        DateTimeOffset holdUntil = nowUtc + holdDuration;
        return new Booking
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ServiceId = serviceId,
            CustomerId = customerId,
            InstructorId = instructorId,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            Status = BookingStatus.Held,
            CreatedAtUtc = nowUtc,
            HoldExpiresAtUtc = holdUntil < startsAtUtc ? holdUntil : startsAtUtc,
            DepositMinor = depositMinor,
            Currency = NormalizeCurrency(currency),
            UpdatedAtUtc = nowUtc
        };
    }

    public void Confirm(DateTimeOffset nowUtc)
    {
        EnsureStatus(BookingStatus.Held, nameof(Confirm));
        if (nowUtc >= HoldExpiresAtUtc)
        {
            throw new InvalidOperationException("Cannot confirm a hold after its hold window ends.");
        }
        Status = BookingStatus.Confirmed;
        UpdatedAtUtc = nowUtc;
    }

    public void Cancel(string? reason, DateTimeOffset nowUtc)
    {
        if (Status is not (BookingStatus.Held or BookingStatus.Confirmed))
        {
            throw new InvalidBookingTransitionException(Id, Status, nameof(Cancel));
        }
        Status = BookingStatus.Cancelled;
        CancelledAtUtc = nowUtc;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        UpdatedAtUtc = nowUtc;
    }

    public void Complete(DateTimeOffset nowUtc)
    {
        EnsureStatus(BookingStatus.Confirmed, nameof(Complete));
        if (nowUtc < StartsAtUtc)
        {
            throw new InvalidOperationException("Cannot complete a booking that has not started.");
        }
        Status = BookingStatus.Completed;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkExpired(DateTimeOffset nowUtc)
    {
        EnsureStatus(BookingStatus.Held, nameof(MarkExpired));
        if (nowUtc < HoldExpiresAtUtc)
        {
            throw new InvalidOperationException("Cannot expire a hold before its hold window ends.");
        }
        Status = BookingStatus.Expired;
        UpdatedAtUtc = nowUtc;
    }



    // Only Held and Confirmed bookings hold a slot
    public bool HoldsSlot => Status is BookingStatus.Held or BookingStatus.Confirmed;

    // Two bookings clash if their time ranges overlap (touching ends are fine).
    public bool OverlapsWith(DateTimeOffset startUtc, DateTimeOffset endUtc) =>
     StartsAtUtc < endUtc && startUtc < EndsAtUtc;
    private static string NormalizeCurrency(string currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new ArgumentException("Currency is required.", nameof(currency));
        }

        string normalized = currency.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("Currency must be a 3-letter code.", nameof(currency));
        }

        return normalized;
    }
    private void EnsureStatus(BookingStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidBookingTransitionException(Id, Status, action);
        }
    }
}

public sealed class InvalidBookingTransitionException : Exception
{
    public InvalidBookingTransitionException(Guid bookingId, BookingStatus current, string action)
        : base($"Booking {bookingId} is {current}; cannot {action}.") { }
}
