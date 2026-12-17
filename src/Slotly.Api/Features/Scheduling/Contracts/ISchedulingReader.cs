namespace Slotly.Api.Features.Scheduling.Contracts;

public interface ISchedulingReader
{
    Task<ServiceInfo?> GetServiceAsync(Guid serviceId, CancellationToken ct);
    Task<bool> InstructorOffersAsync(Guid instructorId, Guid serviceId, CancellationToken ct);
    Task<bool> IsAvailableAsync(Guid instructorId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct);
}