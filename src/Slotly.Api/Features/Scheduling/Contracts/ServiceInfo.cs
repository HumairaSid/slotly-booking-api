namespace Slotly.Api.Features.Scheduling.Contracts;

public sealed record ServiceInfo(int DurationMinutes, long DepositMinor, string Currency);
