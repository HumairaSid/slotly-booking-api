namespace Slotly.Api.Features.Scheduling.Domain;

public sealed class Service
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = null!;
    public int DurationMinutes { get; private set; }

    private Service() { } // EF Core

    public Service(Guid tenantId, string name, int durationMinutes)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Service name is required.", nameof(name));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMinutes);


        Id = Guid.NewGuid();
        TenantId = tenantId;
        Name = name.Trim();
        DurationMinutes = durationMinutes;
    }

    public void Update(string name, int durationMinutes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Service name is required.", nameof(name));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMinutes);

        Name = name.Trim();
        DurationMinutes = durationMinutes;
    }
}
