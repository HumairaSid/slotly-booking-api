namespace Slotly.Api.Features.Scheduling.Domain;

public sealed class Service
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = null!;
    public int DurationMinutes { get; private set; }
    public long DepositMinor { get; private set; }
    public string Currency { get; private set; } = null!;

    private Service() { } // EF Core

    public Service(Guid tenantId, string name, int durationMinutes, long depositMinor, string currency)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant is required.", nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Service name is required.", nameof(name));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(depositMinor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMinutes);


        Id = Guid.NewGuid();
        TenantId = tenantId;
        Name = name.Trim();
        DurationMinutes = durationMinutes;
        DepositMinor = depositMinor;
        Currency = NormalizeCurrency(currency);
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

    private static string NormalizeCurrency(string currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new ArgumentException("Currency is required.", nameof(currency));
        }

        string normalized = currency.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("Currency must be a 3-letter code.", nameof(currency));
        }

        return normalized;
    }
}
