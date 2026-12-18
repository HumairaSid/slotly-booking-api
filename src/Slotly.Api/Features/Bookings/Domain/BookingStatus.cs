namespace Slotly.Api.Features.Bookings.Domain;


/// <summary>
/// Lifecycle of a booking. Explicit integer values so the stored numbers
/// Allowed transitions (enforced in <see cref="Booking"/>, not here):
///   Held   -> Confirmed | Cancelled | Expired
///   Confirmed -> Cancelled | Completed 
///   Cancelled, Completed, Expired are terminal.
/// </summary>
public enum BookingStatus
{
    Held = 0,
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3,
    Expired = 4
}