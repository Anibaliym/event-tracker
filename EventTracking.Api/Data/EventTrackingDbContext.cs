using EventTracking.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventTracking.Api.Data;

public sealed class EventTrackingDbContext(DbContextOptions<EventTrackingDbContext> options)
    : DbContext(options)
{
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<Event> Events => Set<Event>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EventTrackingDbContext).Assembly);
    }
}
