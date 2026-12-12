using EscapeTogether.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EscapeTogether.Server.Data;

/// <summary>
/// Entity Framework Core context mapping Users, Matches, and MatchParticipants to SQLite.
/// Never share a single DbContext instance across concurrent client threads.
/// </summary>
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<MatchEntity> Matches => Set<MatchEntity>();
    public DbSet<MatchParticipantEntity> MatchParticipants => Set<MatchParticipantEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Username).IsRequired().HasMaxLength(32);
            entity.Property(u => u.NormalizedUsername).IsRequired().HasMaxLength(32);
            entity.Property(u => u.PasswordHash).IsRequired().HasMaxLength(256);
            entity.Property(u => u.CreatedAtUtc).IsRequired();

            entity.HasIndex(u => u.NormalizedUsername).IsUnique();
        });

        modelBuilder.Entity<MatchEntity>(entity =>
        {
            entity.ToTable("Matches");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.RoomCode).IsRequired().HasMaxLength(16);
            entity.Property(m => m.StartedAtUtc).IsRequired();
            entity.Property(m => m.EndedAtUtc).IsRequired();
            entity.Property(m => m.Result).HasConversion<string>().IsRequired().HasMaxLength(16);
            entity.Property(m => m.DurationSeconds).IsRequired();
            entity.Property(m => m.SolvedPuzzleCount).IsRequired();
            entity.Property(m => m.HintCount).IsRequired();

            entity.HasIndex(m => m.EndedAtUtc);
        });

        modelBuilder.Entity<MatchParticipantEntity>(entity =>
        {
            entity.ToTable("MatchParticipants");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.PlayerRole).HasConversion<string>().IsRequired().HasMaxLength(16);

            entity.HasOne(p => p.Match)
                .WithMany(m => m.Participants)
                .HasForeignKey(p => p.MatchId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(p => p.User)
                .WithMany(u => u.MatchParticipants)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(p => new { p.MatchId, p.UserId }).IsUnique();
            entity.HasIndex(p => p.UserId);
        });
    }
}
