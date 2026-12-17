using Microsoft.EntityFrameworkCore;

using Slotly.Api.Features.Scheduling.Contracts;
using Slotly.Api.Persistence;
using Slotly.Api.Platform.Tenancy;

namespace Slotly.Api.Features.Scheduling;

internal sealed class SchedulingReader(SlotlyDbContext db, ITenantContext tenant) : ISchedulingReader
{
    public Task<ServiceInfo?> GetServiceAsync(Guid serviceId, CancellationToken ct) =>
        db.Services
            .AsNoTracking()
            .Where(service => service.Id == serviceId)
            .Select(service => new ServiceInfo(service.DurationMinutes, service.DepositMinor, service.Currency))
            .SingleOrDefaultAsync(ct);

    public Task<bool> InstructorOffersAsync(Guid instructorId, Guid serviceId, CancellationToken ct) =>
        db.InstructorServices.AnyAsync(
            link => link.InstructorId == instructorId && link.ServiceId == serviceId, ct);

    public async Task<bool> IsAvailableAsync(
        Guid instructorId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct)
    {
        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(tenant.Tenant.TimeZoneId); // ASSUMED
        DateTimeOffset localStart = TimeZoneInfo.ConvertTime(startsAt, zone);
        DateTimeOffset localEnd = TimeZoneInfo.ConvertTime(endsAt, zone);

        // Bookings that cross local midnight are not supported.
        if (localStart.Date != localEnd.Date)
        {
            return false;
        }

        DayOfWeek day = localStart.DayOfWeek;
        TimeOnly from = TimeOnly.FromDateTime(localStart.DateTime);
        TimeOnly to = TimeOnly.FromDateTime(localEnd.DateTime);

        return await db.AvailabilityRules.AnyAsync(
            window => window.InstructorId == instructorId &&
                window.DayOfWeek == day &&
                window.StartTime <= from &&
                window.EndTime >= to, ct);
    }
}