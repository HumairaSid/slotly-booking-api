using Microsoft.EntityFrameworkCore;

using Slotly.Api.Persistence;
using Slotly.Api.Platform.Tenancy;

namespace Slotly.UnitTests.Persistence;

public sealed class SlotlyDbContextTests
{
    [Fact]
    public void Scheduling_queries_are_filtered_to_the_current_tenant()
    {
        var tenantId = Guid.NewGuid();
        var options = new DbContextOptionsBuilder<SlotlyDbContext>()
            .UseNpgsql("Host=localhost;Database=slotly;Username=slotly;Password=slotly")
            .Options;

        using var db = new SlotlyDbContext(
            options,
            new TestTenantContext(tenantId));

        AssertTenantFilter(db.Instructors.ToQueryString(), tenantId);
        AssertTenantFilter(db.Services.ToQueryString(), tenantId);
        AssertTenantFilter(db.InstructorServices.ToQueryString(), tenantId);
        AssertTenantFilter(db.AvailabilityRules.ToQueryString(), tenantId);
    }

    private static void AssertTenantFilter(string sql, Guid tenantId) =>
        Assert.Contains(tenantId.ToString(), sql, StringComparison.OrdinalIgnoreCase);

    private sealed class TestTenantContext(Guid tenantId) : ITenantContext
    {
        public TenantInfo Tenant { get; } = new(tenantId, "Test tenant", "UTC");
    }
}
