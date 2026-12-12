using EscapeTogether.Server.Data.Entities;
using EscapeTogether.Shared.DTOs;
using EscapeTogether.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace EscapeTogether.Server.Data;

public sealed class MatchRepository
{
    private readonly AppDbContextFactory _dbFactory;

    public MatchRepository(AppDbContextFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<int> SaveMatchAsync(
        string roomCode,
        DateTime startedAtUtc,
        DateTime endedAtUtc,
        MatchResult result,
        int durationSeconds,
        int solvedPuzzleCount,
        int hintCount,
        IReadOnlyList<(int UserId, PlayerRole Role)> participants,
        CancellationToken cancellationToken = default)
    {
        await using AppDbContext db = _dbFactory.CreateDbContext();

        var match = new MatchEntity
        {
            RoomCode = roomCode,
            StartedAtUtc = startedAtUtc,
            EndedAtUtc = endedAtUtc,
            Result = result,
            DurationSeconds = Math.Max(0, durationSeconds),
            SolvedPuzzleCount = solvedPuzzleCount,
            HintCount = hintCount
        };

        foreach ((int userId, PlayerRole role) in participants)
        {
            match.Participants.Add(new MatchParticipantEntity
            {
                UserId = userId,
                PlayerRole = role
            });
        }

        db.Matches.Add(match);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return match.Id;
    }

    public async Task<List<MatchHistoryEntryDto>> GetHistoryForUserAsync(
        int userId,
        int limit = 30,
        CancellationToken cancellationToken = default)
    {
        int clampedLimit = Math.Clamp(limit, 1, 100);
        await using AppDbContext db = _dbFactory.CreateDbContext();

        List<MatchEntity> matches = await db.Matches
            .AsNoTracking()
            .Include(m => m.Participants)
                .ThenInclude(p => p.User)
            .Where(m => m.Participants.Any(p => p.UserId == userId))
            .OrderByDescending(m => m.EndedAtUtc)
            .Take(clampedLimit)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new List<MatchHistoryEntryDto>(matches.Count);
        foreach (MatchEntity match in matches)
        {
            MatchParticipantEntity? self = match.Participants.FirstOrDefault(p => p.UserId == userId);
            MatchParticipantEntity? partner = match.Participants.FirstOrDefault(p => p.UserId != userId);

            result.Add(new MatchHistoryEntryDto
            {
                MatchId = match.Id,
                RoomCode = match.RoomCode,
                StartedAtUtc = match.StartedAtUtc,
                EndedAtUtc = match.EndedAtUtc,
                Result = match.Result,
                DurationSeconds = match.DurationSeconds,
                SolvedPuzzleCount = match.SolvedPuzzleCount,
                HintCount = match.HintCount,
                YourRole = self?.PlayerRole ?? PlayerRole.None,
                PartnerUsername = partner?.User?.Username ?? "(Không xác định)"
            });
        }

        return result;
    }
}
