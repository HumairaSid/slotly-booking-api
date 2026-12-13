using Microsoft.EntityFrameworkCore;

using Slotly.Api.Features.Scheduling.Domain;
using Slotly.Api.Platform.Tenancy;

namespace Slotly.Api.Persistence;

public sealed class SlotlyDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public SlotlyDbContext(
        DbContextOptions<SlotlyDbContext> options,
        ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<AvailabilityRule> AvailabilityRules => Set<AvailabilityRule>();

    public DbSet<Instructor> Instructors => Set<Instructor>();

    public DbSet<InstructorService> InstructorServices => Set<InstructorService>();

    public DbSet<Service> Services => Set<Service>();

    public Guid TenantId => _tenantContext.Tenant.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var instructors = modelBuilder.Entity<Instructor>();
        instructors.ToTable("instructors", "scheduling");
        instructors.HasKey(instructor => instructor.Id);
        instructors.HasAlternateKey(instructor => new { instructor.TenantId, instructor.Id });
        instructors.HasQueryFilter(instructor => instructor.TenantId == TenantId);

        var services = modelBuilder.Entity<Service>();
        services.ToTable("services", "scheduling");
        services.HasKey(service => service.Id);
        services.HasAlternateKey(service => new { service.TenantId, service.Id });
        services.HasQueryFilter(service => service.TenantId == TenantId);

        var instructorServices = modelBuilder.Entity<InstructorService>();
        instructorServices.ToTable("instructor_services", "scheduling");
        instructorServices.HasKey(
            assignment => new { assignment.TenantId, assignment.InstructorId, assignment.ServiceId });
        instructorServices.HasQueryFilter(assignment => assignment.TenantId == TenantId);
        instructorServices
            .HasOne(assignment => assignment.Instructor)
            .WithMany()
            .HasForeignKey(assignment => new { assignment.TenantId, assignment.InstructorId })
            .HasPrincipalKey(instructor => new { instructor.TenantId, instructor.Id });
        instructorServices
            .HasOne(assignment => assignment.Service)
            .WithMany()
            .HasForeignKey(assignment => new { assignment.TenantId, assignment.ServiceId })
            .HasPrincipalKey(service => new { service.TenantId, service.Id });

        var availabilityRules = modelBuilder.Entity<AvailabilityRule>();
        availabilityRules.ToTable("availability_rules", "scheduling");
        availabilityRules.HasKey(rule => rule.Id);
        availabilityRules.HasQueryFilter(rule => rule.TenantId == TenantId);
        availabilityRules
            .HasOne<Instructor>()
            .WithMany()
            .HasForeignKey(rule => new { rule.TenantId, rule.InstructorId })
            .HasPrincipalKey(instructor => new { instructor.TenantId, instructor.Id });
    }
}
