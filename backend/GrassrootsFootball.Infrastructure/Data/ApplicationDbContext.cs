using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Academy> Academies => Set<Academy>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Coach> Coaches => Set<Coach>();
    public DbSet<Player> Players => Set<Player>();
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Academy>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Name).IsRequired().HasMaxLength(200);
            entity.Property(a => a.Description).HasMaxLength(1000);
            entity.Property(a => a.Location).HasMaxLength(200);
            entity.Property(a => a.ContactEmail).HasMaxLength(200);
            entity.Property(a => a.ContactPhone).HasMaxLength(50);

            entity.HasMany(a => a.Teams)
                .WithOne(t => t.Academy)
                .HasForeignKey(t => t.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(a => a.Coaches)
                .WithOne(c => c.Academy)
                .HasForeignKey(c => c.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(a => a.Players)
                .WithOne(p => p.Academy)
                .HasForeignKey(p => p.AcademyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Team>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Name).IsRequired().HasMaxLength(200);
            entity.Property(t => t.AgeGroup).IsRequired().HasMaxLength(50);

            entity.HasOne(t => t.Coach)
                .WithMany(c => c.Teams)
                .HasForeignKey(t => t.CoachId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(t => t.Players)
                .WithOne(p => p.Team)
                .HasForeignKey(p => p.TeamId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(t => t.TrainingSessions)
                .WithOne(ts => ts.Team)
                .HasForeignKey(ts => ts.TeamId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Coach>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.LastName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Email).IsRequired().HasMaxLength(200);
            entity.Property(c => c.Phone).HasMaxLength(50);
        });

        modelBuilder.Entity<Player>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(p => p.LastName).IsRequired().HasMaxLength(100);
            entity.Property(p => p.PreferredFoot).HasMaxLength(20);

            entity.HasMany(p => p.AttendanceRecords)
                .WithOne(ar => ar.Player)
                .HasForeignKey(ar => ar.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainingSession>(entity =>
        {
            entity.HasKey(ts => ts.Id);
            entity.Property(ts => ts.Focus).IsRequired().HasMaxLength(200);
            entity.Property(ts => ts.Notes).HasMaxLength(1000);

            entity.HasMany(ts => ts.AttendanceRecords)
                .WithOne(ar => ar.TrainingSession)
                .HasForeignKey(ar => ar.TrainingSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendanceRecord>(entity =>
        {
            entity.HasKey(ar => ar.Id);
            entity.Property(ar => ar.Status).HasConversion<int>();
            entity.HasIndex(ar => new { ar.TrainingSessionId, ar.PlayerId }).IsUnique();
        });
    }
}
