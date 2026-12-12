using EscapeTogether.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace EscapeTogether.Server.Data;

public sealed class UserRepository
{
    private readonly AppDbContextFactory _dbFactory;

    public UserRepository(AppDbContextFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<UserEntity?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        string normalized = username.Trim().ToUpperInvariant();
        await using AppDbContext db = _dbFactory.CreateDbContext();
        return await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NormalizedUsername == normalized, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<(bool Created, UserEntity? User, string Error)> CreateUserAsync(
        string username,
        string passwordHash,
        CancellationToken cancellationToken = default)
    {
        string trimmed = username.Trim();
        string normalized = trimmed.ToUpperInvariant();

        await using AppDbContext db = _dbFactory.CreateDbContext();
        bool exists = await db.Users.AnyAsync(u => u.NormalizedUsername == normalized, cancellationToken).ConfigureAwait(false);
        if (exists)
        {
            return (false, null, "Tên đăng nhập đã tồn tại.");
        }

        var entity = new UserEntity
        {
            Username = trimmed,
            NormalizedUsername = normalized,
            PasswordHash = passwordHash,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.Users.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return (true, entity, string.Empty);
        }
        catch (DbUpdateException)
        {
            return (false, null, "Tên đăng nhập đã tồn tại.");
        }
    }
}
