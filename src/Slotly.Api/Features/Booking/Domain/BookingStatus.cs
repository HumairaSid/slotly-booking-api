namespace Slotly.Api.Booking.Domain;


/// <summary>
/// Lifecycle of a booking. Explicit integer values so the stored numbers
///
/// Allowed transitions (enforced in <see cref="Booking"/>, not here):
///   Pending   -> Confirmed | Cancelled
///   Confirmed -> Cancelled | Completed | NoShow
///   Cancelled, Completed, NoShow are terminal.
/// </summary>
public enum BookingStatus
{
    Pending = 0,
    Confirmed = 1,
    Cancelled = 2,
    Completed = 3,
    NoShow = 4
}