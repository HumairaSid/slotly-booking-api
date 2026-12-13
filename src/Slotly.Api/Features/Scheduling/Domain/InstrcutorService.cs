namespace Slotly.Api.Features.Scheduling.Domain;

public sealed class InstructorService
{
    public Guid TenantId { get; private set; }
    public Guid InstructorId { get; private set; }
    public Guid ServiceId { get; private set; }

    // EF Core navigation properties
    public Instructor Instructor { get; private set; } = null!;
    public Service Service { get; private set; } = null!;

    private InstructorService() { } // EF Core

    public InstructorService(
        Guid tenantId,
        Guid instructorId,
        Guid serviceId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }

        if (instructorId == Guid.Empty)
        {
            throw new ArgumentException("Instructor is required.", nameof(instructorId));
        }

        if (serviceId == Guid.Empty)
        {
            throw new ArgumentException("Service is required.", nameof(serviceId));
        }
        TenantId = tenantId;
        InstructorId = instructorId;
        ServiceId = serviceId;
    }
}
