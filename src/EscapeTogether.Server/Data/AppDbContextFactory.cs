using EscapeTogether.Server.Data.Entities;
using EscapeTogether.Server.Security;
using Microsoft.EntityFrameworkCore;

namespace EscapeTogether.Server.Data;

/// <summary>
/// Thread-safe factory producing isolated AppDbContext instances per database operation.
/// </summary>
public sealed class AppDbContextFactory
{
    private readonly DbContextOptions<AppDbContext> _options;

    public AppDbContextFactory(string databasePath)
    {
        string fullPath = Path.GetFullPath(databasePath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var builder = new DbContextOptionsBuilder<AppDbContext>();
        builder.UseSqlite($"Data Source={fullPath};Cache=Shared");
        _options = builder.Options;
    }

    public AppDbContext CreateDbContext() => new(_options);

    public async Task InitializeAsync(bool seedDemoAccounts, CancellationToken cancellationToken = default)
    {
        await using AppDbContext db = CreateDbContext();
        await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken).ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=ON;", cancellationToken).ConfigureAwait(false);

        if (seedDemoAccounts)
        {
            await SeedAccountIfMissingAsync(db, "scientist_demo", "DemoLab123", cancellationToken).ConfigureAwait(false);
            await SeedAccountIfMissingAsync(db, "operator_demo", "DemoLab123", cancellationToken).ConfigureAwait(false);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SeedAccountIfMissingAsync(
        AppDbContext db,
        string username,
        string password,
        CancellationToken cancellationToken)
    {
        string normalized = username.ToUpperInvariant();
        bool exists = await db.Users.AnyAsync(u => u.NormalizedUsername == normalized, cancellationToken).ConfigureAwait(false);
        if (!exists)
        {
            db.Users.Add(new UserEntity
            {
                Username = username,
                NormalizedUsername = normalized,
                PasswordHash = PasswordHasher.HashPassword(password),
                CreatedAtUtc = DateTime.UtcNow
            });
        }
    }
}
