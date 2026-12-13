namespace Slotly.Api.Features.Scheduling.Domain;

public sealed class AvailabilityRule
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid InstructorId { get; private set; }

    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }

    private AvailabilityRule() { } // EF Core

    public AvailabilityRule(
        Guid tenantId,
        Guid instructorId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }

        if (instructorId == Guid.Empty)
        {
            throw new ArgumentException("Instructor is required.", nameof(instructorId));
        }
        if (endTime <= startTime)
        {
            throw new ArgumentException(
                "End time must be greater than start time.");
        }
        Id = Guid.NewGuid();
        TenantId = tenantId;
        InstructorId = instructorId;
        DayOfWeek = dayOfWeek;
        StartTime = startTime;
        EndTime = endTime;
    }

    public bool OverlapsWith(AvailabilityRule other)
    {
        if (InstructorId != other.InstructorId ||
            TenantId != other.TenantId ||
            DayOfWeek != other.DayOfWeek)
        {
            return false;
        }

        return StartTime < other.EndTime &&
               other.StartTime < EndTime;
    }
}
