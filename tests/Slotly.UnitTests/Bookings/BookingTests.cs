using Slotly.Api.Features.Bookings.Domain;

namespace Slotly.UnitTests.Bookings;

public sealed class BookingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan HoldWindow = TimeSpan.FromMinutes(15);

    private static Booking CreateHeld(
        Guid? instructorId = null,
        DateTimeOffset? startsAt = null,
        long depositMinor = 2500,
        string currency = "gbp",
        TimeSpan? duration = null,
TimeSpan? holdDuration = null)
    {
        DateTimeOffset start = startsAt ?? Now.AddDays(1);

        return Booking.Create(
            tenantId: Guid.NewGuid(),
            serviceId: Guid.NewGuid(),
            instructorId: instructorId ?? Guid.NewGuid(),
            customerId: Guid.NewGuid(),
            startsAtUtc: start,
            endsAtUtc: start + (duration ?? TimeSpan.FromHours(1)),
            depositMinor: depositMinor,
            currency: currency,
            holdDuration: holdDuration ?? HoldWindow,
            nowUtc: Now);
    }

    [Fact]
    public void Create_sets_instructor_hold_expiry_and_deposit_snapshot()
    {
        Guid instructorId = Guid.NewGuid();

        Booking booking = CreateHeld(instructorId: instructorId);

        Assert.Equal(instructorId, booking.InstructorId);
        Assert.Equal(BookingStatus.Held, booking.Status);
        Assert.Equal(Now.AddMinutes(15), booking.HoldExpiresAtUtc);
        Assert.Equal(2500, booking.DepositMinor);
        Assert.Equal("GBP", booking.Currency);
    }

    [Fact]
    public void Create_never_lets_a_hold_outlive_the_slot()
    {
        DateTimeOffset start = Now.AddMinutes(5);

        Booking booking = CreateHeld(startsAt: start);

        Assert.Equal(start, booking.HoldExpiresAtUtc);
    }

    [Fact]
    public void Create_rejects_an_empty_instructor()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => CreateHeld(instructorId: Guid.Empty));
        Assert.StartsWith("Instructor is required.", exception.Message);
        Assert.Equal("instructorId", exception.ParamName);

    }

    [Fact]
    public void Create_rejects_times_that_are_not_utc()
    {
        DateTimeOffset local = Now.AddDays(1).ToOffset(TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => CreateHeld(startsAt: local));
    }

    [Fact]
    public void Create_rejects_a_negative_deposit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateHeld(depositMinor: -1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("GB")]
    [InlineData("GBPP")]
    [InlineData("G1P")]
    public void Create_rejects_an_invalid_currency(string currency)
    {
        Assert.Throws<ArgumentException>(() => CreateHeld(currency: currency));
    }

    [Fact]
    public void MarkExpired_before_the_hold_window_ends_is_rejected()
    {
        Booking booking = CreateHeld();

        Assert.Throws<InvalidOperationException>(() => booking.MarkExpired(Now.AddMinutes(14)));
    }

    [Fact]
    public void MarkExpired_when_the_hold_window_ends_expires_the_hold_long_before_the_slot_starts()
    {
        Booking booking = CreateHeld(); // slot starts a full day away

        booking.MarkExpired(Now.AddMinutes(15));

        Assert.Equal(BookingStatus.Expired, booking.Status);
        Assert.False(booking.HoldsSlot);
    }

    [Fact]
    public void MarkExpired_on_a_confirmed_booking_is_rejected()
    {
        Booking booking = CreateHeld();
        booking.Confirm(Now.AddMinutes(1));

        Assert.Throws<InvalidBookingTransitionException>(() => booking.MarkExpired(Now.AddMinutes(20)));
    }

    [Fact]
    public void Confirm_moves_a_held_booking_to_confirmed()
    {
        Booking booking = CreateHeld();

        booking.Confirm(Now.AddMinutes(1));

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.True(booking.HoldsSlot);
    }
    [Theory]
    [InlineData(true, false, false, "tenantId")]
    [InlineData(false, true, false, "serviceId")]
    [InlineData(false, false, true, "customerId")]
    public void Create_reject_empty_ids(bool noTenant, bool noService, bool noCustomer, string paramName)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => Booking.Create(
            noTenant ? Guid.Empty : Guid.NewGuid(),
              noService ? Guid.Empty : Guid.NewGuid(),
        Guid.NewGuid(),
        noCustomer ? Guid.Empty : Guid.NewGuid(), Now.AddDays(1), Now.AddDays(1).AddHours(1),
        2500, "gbp", HoldWindow, Now));

        Assert.Equal(paramName, exception.ParamName);
    }


    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_rejects_an_end_not_after_the_start(int minutes) =>
        Assert.Throws<ArgumentException>(() => CreateHeld(duration: TimeSpan.FromMinutes(minutes)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_rejects_a_start_not_in_the_future(int minutes) =>
        Assert.Throws<ArgumentException>(() => CreateHeld(startsAt: Now.AddMinutes(minutes)));

    [Fact]
    public void Create_rejects_a_non_positive_hold_duration() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateHeld(holdDuration: TimeSpan.Zero));

    [Fact]
    public void Confirm_when_the_hold_window_has_ended_is_rejected()
    {
        Booking booking = CreateHeld();

        Assert.Throws<InvalidOperationException>(() => booking.Confirm(Now.AddMinutes(15)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancel_releases_a_held_or_confirmed_slot(bool confirmFirst)
    {
        Booking booking = CreateHeld();
        if (confirmFirst)
        {
            booking.Confirm(Now.AddMinutes(1));
        }

        booking.Cancel("  Sick  ", Now.AddMinutes(2));

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal("Sick", booking.CancellationReason);
        Assert.Equal(Now.AddMinutes(2), booking.CancelledAtUtc);
        Assert.False(booking.HoldsSlot);
    }

    [Fact]
    public void Cancel_stores_a_blank_reason_as_null()
    {
        Booking booking = CreateHeld();

        booking.Cancel("   ", Now.AddMinutes(1));

        Assert.Null(booking.CancellationReason);
    }

    [Fact]
    public void Cancel_twice_is_rejected()
    {
        Booking booking = CreateHeld();
        booking.Cancel(null, Now.AddMinutes(1));

        Assert.Throws<InvalidBookingTransitionException>(() => booking.Cancel(null, Now.AddMinutes(2)));
    }

    [Fact]
    public void Complete_requires_a_confirmed_booking()
    {
        Booking booking = CreateHeld();

        Assert.Throws<InvalidBookingTransitionException>(() => booking.Complete(Now.AddDays(1)));
    }

    [Fact]
    public void Complete_is_rejected_before_the_start_and_allowed_at_it()
    {
        Booking booking = CreateHeld();
        booking.Confirm(Now.AddMinutes(1));

        Assert.Throws<InvalidOperationException>(() => booking.Complete(booking.StartsAtUtc.AddTicks(-1)));
        booking.Complete(booking.StartsAtUtc);

        Assert.Equal(BookingStatus.Completed, booking.Status);
    }

    [Theory]
    [InlineData(-60, 0, false)]  // touches the start
    [InlineData(60, 120, false)] // touches the end
    [InlineData(30, 90, true)]   // partial overlap
    [InlineData(-30, 90, true)]  // contains the booking
    public void OverlapsWith_treats_touching_ends_as_free(int from, int to, bool expected)
    {
        Booking booking = CreateHeld();

        bool result = booking.OverlapsWith(
            booking.StartsAtUtc.AddMinutes(from), booking.StartsAtUtc.AddMinutes(to));

        Assert.Equal(expected, result);
    }

}