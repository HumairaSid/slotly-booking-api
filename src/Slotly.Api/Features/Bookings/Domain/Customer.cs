namespace Slotly.Api.Features.Bookings.Domain;

public sealed class Customer
{
    private Customer() { }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }

    public Customer(Guid tenantId, Guid id)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }

        if (id == Guid.Empty)
        {
            throw new ArgumentException("Customer is required.", nameof(id));
        }

        TenantId = tenantId;
        Id = id;
    }
}
