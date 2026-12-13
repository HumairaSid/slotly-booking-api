namespace Slotly.Api.Features.Scheduling.Domain;

public sealed class Instructor
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = null!;
    public string TimeZoneId { get; private set; } = null!;

    private Instructor() { } // EF Core

    public Instructor(
        Guid tenantId,
        string name,
        string timeZoneId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));

        }
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Instructor name is required.", nameof(name));
        }

        ValidateTimeZone(timeZoneId);

        Id = Guid.NewGuid();
        TenantId = tenantId;
        Name = name.Trim();
        TimeZoneId = timeZoneId;
    }

    public void ChangeTimeZone(string timeZoneId)
    {
        ValidateTimeZone(timeZoneId);
        TimeZoneId = timeZoneId;
    }

    public void UpdateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name is required.", nameof(name));
        }
        Name = name.Trim();
    }

    private static void ValidateTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new ArgumentException("Time zone is required.", nameof(timeZoneId));
        }

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            throw new ArgumentException("Invalid time zone.", nameof(timeZoneId));
        }
        catch (InvalidTimeZoneException)
        {
            throw new ArgumentException("Invalid time zone.", nameof(timeZoneId));
        }
    }
}
