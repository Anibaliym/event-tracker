using EventTracking.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventTracking.Api.Data.Configurations;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("events");
        builder.HasKey(x => x.Id).HasName("pk_events");

        builder.Property(x => x.Id)
            .HasColumnName("id");

        builder.Property(x => x.ApplicationId)
            .HasColumnName("application_id");

        builder.Property(x => x.EventType)
            .HasColumnName("event_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(x => x.IpAddress)
            .HasColumnName("ip_address")
            .HasColumnType("inet")
            .IsRequired(false);

        builder.Property(x => x.SessionId)
            .HasColumnName("session_id");

        builder.Property(x => x.Path)
            .HasColumnName("path")
            .HasMaxLength(500);

        builder.Property(x => x.Referrer)
            .HasColumnName("referrer")
            .HasMaxLength(255);

        builder.Property(x => x.DeviceType)
            .HasColumnName("device_type")
            .HasMaxLength(30);

        builder.Property(x => x.Browser)
            .HasColumnName("browser")
            .HasMaxLength(50);

        builder.Property(x => x.OperatingSystem)
            .HasColumnName("operating_system")
            .HasMaxLength(50);

        builder.Property(x => x.Metadata)
            .HasColumnName("metadata")
            .HasColumnType("jsonb");

        builder.Property(x => x.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(x => x.Application)
            .WithMany(x => x.Events)
            .HasForeignKey(x => x.ApplicationId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_events_applications_application_id");

        builder.HasIndex(x => new { x.ApplicationId, x.CreatedAt })
            .HasDatabaseName("ix_events_application_id_created_at");

        builder.HasIndex(x => new { x.ApplicationId, x.EventType })
            .HasDatabaseName("ix_events_application_id_event_type");
    }
}
