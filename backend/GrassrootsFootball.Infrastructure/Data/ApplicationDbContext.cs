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
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<PlayerMatchStatistic> PlayerMatchStatistics => Set<PlayerMatchStatistic>();
    public DbSet<PlayerAssessment> PlayerAssessments => Set<PlayerAssessment>();
    public DbSet<DevelopmentGoal> DevelopmentGoals => Set<DevelopmentGoal>();
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
    public DbSet<TrainingAttendance> TrainingAttendances => Set<TrainingAttendance>();
    public DbSet<DevelopmentReport> DevelopmentReports => Set<DevelopmentReport>();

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
            entity.Property(a => a.LogoUrl).HasMaxLength(300);
            entity.Property(a => a.BrandColour).HasMaxLength(7);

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
        });

        modelBuilder.Entity<Coach>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.LastName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Email).IsRequired().HasMaxLength(200);
            entity.Property(c => c.Phone).HasMaxLength(50);

            entity.HasMany(c => c.Assessments)
                .WithOne(a => a.Coach)
                .HasForeignKey(a => a.CoachId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(c => c.DevelopmentGoals)
                .WithOne(g => g.Coach)
                .HasForeignKey(g => g.CoachId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Player>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(p => p.LastName).IsRequired().HasMaxLength(100);
            entity.Property(p => p.PreferredFoot).HasMaxLength(20);
            entity.Property(p => p.Position).HasMaxLength(PlayerManagementRules.PositionMaxLength);
            entity.Property(p => p.GuardianName).HasMaxLength(PlayerManagementRules.NameMaxLength);
            entity.Property(p => p.GuardianRelationship).HasMaxLength(PlayerManagementRules.RelationshipMaxLength);
            entity.Property(p => p.GuardianPhone).HasMaxLength(PlayerManagementRules.PhoneMaxLength);
            entity.Property(p => p.GuardianEmail).HasMaxLength(PlayerManagementRules.EmailMaxLength);

            entity.HasMany(p => p.MatchStatistics)
                .WithOne(m => m.Player)
                .HasForeignKey(m => m.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(p => p.Assessments)
                .WithOne(a => a.Player)
                .HasForeignKey(a => a.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(p => p.DevelopmentGoals)
                .WithOne(g => g.Player)
                .HasForeignKey(g => g.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Match>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Opponent).IsRequired().HasMaxLength(200);
            entity.Property(m => m.Competition).IsRequired().HasMaxLength(100);
            entity.Property(m => m.Venue).HasMaxLength(200);
            entity.Property(m => m.Result).HasMaxLength(50);
            entity.Property(m => m.Notes).HasMaxLength(1000);

            entity.HasOne(m => m.Team)
                .WithMany(t => t.Matches)
                .HasForeignKey(m => m.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(m => m.PlayerStatistics)
                .WithOne(s => s.Match)
                .HasForeignKey(s => s.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlayerMatchStatistic>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.Player)
                .WithMany(p => p.MatchStatistics)
                .HasForeignKey(s => s.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Match)
                .WithMany(m => m.PlayerStatistics)
                .HasForeignKey(s => s.MatchId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(s => new { s.MatchId, s.PlayerId })
                .IsUnique();
        });

        modelBuilder.Entity<PlayerAssessment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Category).IsRequired().HasMaxLength(100);
            entity.Property(a => a.Area).IsRequired().HasMaxLength(100);
            entity.Property(a => a.Notes).HasMaxLength(1000);

            entity.HasOne(a => a.Player)
                .WithMany(p => p.Assessments)
                .HasForeignKey(a => a.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Coach)
                .WithMany(c => c.Assessments)
                .HasForeignKey(a => a.CoachId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DevelopmentGoal>(entity =>
        {
            entity.HasKey(g => g.Id);
            entity.Property(g => g.Title).IsRequired().HasMaxLength(200);
            entity.Property(g => g.Description).HasMaxLength(1000);
            entity.Property(g => g.Category).IsRequired().HasMaxLength(100);
            entity.Property(g => g.Status).IsRequired().HasMaxLength(50);
            entity.Property(g => g.CoachNotes).HasMaxLength(1000);

            entity.HasOne(g => g.Player)
                .WithMany(p => p.DevelopmentGoals)
                .HasForeignKey(g => g.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(g => g.Coach)
                .WithMany(c => c.DevelopmentGoals)
                .HasForeignKey(g => g.CoachId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TrainingSession>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Focus).IsRequired().HasMaxLength(200);
            entity.Property(s => s.Notes).HasMaxLength(1000);

            entity.HasOne(s => s.Team)
                .WithMany(t => t.TrainingSessions)
                .HasForeignKey(s => s.TeamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Coach)
                .WithMany(c => c.TrainingSessions)
                .HasForeignKey(s => s.CoachId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasMany(s => s.Attendance)
                .WithOne(a => a.TrainingSession)
                .HasForeignKey(a => a.TrainingSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrainingAttendance>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Notes).HasMaxLength(500);
            entity.Property(a => a.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasOne(a => a.TrainingSession)
                .WithMany(s => s.Attendance)
                .HasForeignKey(a => a.TrainingSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Player)
                .WithMany(p => p.TrainingAttendances)
                .HasForeignKey(a => a.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(a => new { a.TrainingSessionId, a.PlayerId }).IsUnique();
        });

        modelBuilder.Entity<DevelopmentReport>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Season).IsRequired().HasMaxLength(100);
            entity.Property(r => r.Summary).IsRequired().HasMaxLength(2000);
            entity.Property(r => r.TotalMinutesPlayed).IsRequired();
            entity.Property(r => r.Goals).IsRequired();
            entity.Property(r => r.Assists).IsRequired();
            entity.Property(r => r.AttendancePercentage).IsRequired();

            entity.HasOne(r => r.Player)
                .WithMany(p => p.DevelopmentReports)
                .HasForeignKey(r => r.PlayerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.Coach)
                .WithMany(c => c.DevelopmentReports)
                .HasForeignKey(r => r.CoachId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Team)
                .WithMany(t => t.DevelopmentReports)
                .HasForeignKey(r => r.TeamId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
