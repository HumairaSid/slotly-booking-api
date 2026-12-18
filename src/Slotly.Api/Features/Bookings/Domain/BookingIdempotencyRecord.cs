namespace Slotly.Api.Features.Bookings.Domain;

public sealed class BookingIdempotencyRecord
{
    public const string UniqueConstraintName = "pk_booking_idempotency_records";

    private BookingIdempotencyRecord() { }

    public Guid TenantId { get; private set; }
    public string Key { get; private set; } = null!;
    public byte[] RequestHash { get; private set; } = null!;
    public string ResponseJson { get; private set; } = null!;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public BookingIdempotencyRecord(
        Guid tenantId,
        string key,
        byte[] requestHash,
        string responseJson,
        DateTimeOffset createdAtUtc)
    {
        TenantId = tenantId;
        Key = key;
        RequestHash = requestHash;
        ResponseJson = responseJson;
        CreatedAtUtc = createdAtUtc;
    }
}
