using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Responde.Models;

namespace Responde.Data;

public class AppDbContext : IdentityDbContext<IdentityUser<Guid>, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<EmergencyType> EmergencyTypes => Set<EmergencyType>();
    public DbSet<RescueTeam> RescueTeams => Set<RescueTeam>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<EmergencyReport> EmergencyReports => Set<EmergencyReport>();
    public DbSet<RescueAssignment> RescueAssignments => Set<RescueAssignment>();
    public DbSet<OperationUpdate> OperationUpdates => Set<OperationUpdate>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Explicit primary keys
        b.Entity<EmergencyReport>().HasKey(x => x.ReportId);
        b.Entity<RescueTeam>().HasKey(x => x.TeamId);
        b.Entity<RescueAssignment>().HasKey(x => x.AssignmentId);
        b.Entity<OperationUpdate>().HasKey(x => x.UpdateId);

        // ---- EmergencyTypes ----
        b.Entity<EmergencyType>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
        });

        // ---- RescueTeams ----
        b.Entity<RescueTeam>(e =>
        {
            e.Property(x => x.AvailabilityStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.ToTable(t => t.HasCheckConstraint("CK_RescueTeams_Availability",
                "\"AvailabilityStatus\" IN ('Available','Busy','Offline')"));
        });

        // ---- UserProfiles (UserId comes from the auth provider) ----
        b.Entity<UserProfile>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).ValueGeneratedNever();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Team).WithMany(t => t.Members)
                .HasForeignKey(x => x.TeamId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<IdentityUser<Guid>>().WithOne()
                .HasForeignKey<UserProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---- EmergencyReports ----
        b.Entity<EmergencyReport>(e =>
        {
            e.HasIndex(x => x.ReferenceCode).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.CreatedAt);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.EmergencyType).WithMany(t => t.Reports)
                .HasForeignKey(x => x.EmergencyTypeId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_EmergencyReports_Status",
                "\"Status\" IN ('Submitted','Verified','Dispatched','InProgress','Resolved','FalseReport')"));
        });

        // ---- RescueAssignments ----
        b.Entity<RescueAssignment>(e =>
        {
            e.Property(x => x.AssignmentStatus).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.AssignedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Report).WithMany(r => r.Assignments)
                .HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Team).WithMany(t => t.Assignments)
                .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ReportId, x.TeamId }).IsUnique();
            e.HasIndex(x => new { x.TeamId, x.AssignmentStatus });
            e.ToTable(t => t.HasCheckConstraint("CK_RescueAssignments_Status",
                "\"AssignmentStatus\" IN ('Assigned','EnRoute','OnScene','Completed','FalseReport')"));
        });

        // ---- OperationUpdates ----
        b.Entity<OperationUpdate>(e =>
        {
            e.Property(x => x.OperationStatus).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            e.HasOne(x => x.Assignment).WithMany(a => a.Updates)
                .HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.AssignmentId);
        });

        // ---- AuditLogs ----
        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            e.HasIndex(x => x.CreatedAt);
        });

        // ---- Seed data ----
        var seedDate = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        b.Entity<EmergencyType>().HasData(
            new EmergencyType { EmergencyTypeId = 1, Name = "Flood", IsActive = true },
            new EmergencyType { EmergencyTypeId = 2, Name = "Medical", IsActive = true },
            new EmergencyType { EmergencyTypeId = 3, Name = "Other", IsActive = true }
        );

        b.Entity<RescueTeam>().HasData(
            new RescueTeam { TeamId = 1, TeamName = "Alpha Team", TeamDescription = "Water rescue: inflatable boat, life vests", AvailabilityStatus = TeamAvailability.Available, CreatedAt = seedDate },
            new RescueTeam { TeamId = 2, TeamName = "Bravo Team", TeamDescription = "Medical response: first aid, stretcher", AvailabilityStatus = TeamAvailability.Available, CreatedAt = seedDate },
            new RescueTeam { TeamId = 3, TeamName = "Charlie Team", TeamDescription = "General rescue and evacuation", AvailabilityStatus = TeamAvailability.Available, CreatedAt = seedDate }
        );
    }
}