using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

// A player's goals, assists and (goalkeepers only) clean sheets per match, shown on their profile.
// Everyone signed in can see them; only administrators and the player's own coach can change them.
public static partial class PlayerManagementEndpoints
{
    private static async Task<IResult> GetMatchStatsAsync(Guid playerId, ApplicationDbContext db, HttpContext httpContext)
    {
        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanViewPlayer(player))
        {
            return Results.Forbid();
        }

        var canEdit = manager.CanManagePlayer(player);
        var statistics = await db.PlayerMatchStatistics
            .AsNoTracking()
            .Include(s => s.Match)
            .Where(s => s.PlayerId == playerId)
            .ToListAsync();

        var records = statistics
            .OrderByDescending(s => s.Match.MatchDate)
            .Select(s => new
            {
                matchId = s.MatchId,
                opponent = s.Match.Opponent,
                matchDate = s.Match.MatchDate,
                isHome = s.Match.IsHome,
                competition = s.Match.Competition,
                result = s.Match.Result,
                goals = s.Goals,
                assists = s.Assists,
                cleanSheet = s.CleanSheet,
                canEdit = canEdit && s.Match.TeamId == player.TeamId,
            })
            .ToList();

        // Matches of the player's current team that have been played and have no stats for them yet.
        var availableMatches = new List<object>();
        if (canEdit && player.TeamId is { } teamId)
        {
            var recorded = statistics.Select(s => s.MatchId).ToHashSet();
            var lastPlayable = Today().AddDays(1).ToDateTime(TimeOnly.MinValue);
            var played = await db.Matches
                .AsNoTracking()
                .Where(m => m.TeamId == teamId && m.MatchDate < lastPlayable)
                .OrderByDescending(m => m.MatchDate)
                .ToListAsync();

            availableMatches.AddRange(played
                .Where(m => !recorded.Contains(m.Id))
                .Select(m => new { matchId = m.Id, opponent = m.Opponent, matchDate = m.MatchDate, isHome = m.IsHome, result = m.Result }));
        }

        return Results.Ok(new
        {
            playerId = player.Id,
            position = player.Position,
            isGoalkeeper = PlayerManagementRules.IsGoalkeeper(player),
            canEdit,
            totals = new
            {
                matches = statistics.Count,
                goals = statistics.Sum(s => s.Goals),
                assists = statistics.Sum(s => s.Assists),
                cleanSheets = statistics.Count(s => s.CleanSheet),
            },
            records,
            availableMatches,
        });
    }

    private static async Task<IResult> SaveMatchStatsAsync(Guid playerId, Guid matchId, SaveMatchStatsRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManagePlayer(player))
        {
            return Results.Forbid();
        }

        var match = await db.Matches.FirstOrDefaultAsync(m => m.Id == matchId);
        if (match is null)
        {
            return Results.NotFound(new { message = "Match was not found." });
        }

        if (player.TeamId is null || match.TeamId != player.TeamId)
        {
            return ValidationFailed("matchId", "Stats can only be recorded for a match of the player's own team.");
        }

        var errors = PlayerManagementRules.ValidateMatchStats(
            request.Goals,
            request.Assists,
            request.CleanSheet,
            PlayerManagementRules.IsGoalkeeper(player),
            match.MatchDate,
            Today());
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var statistic = await db.PlayerMatchStatistics.FirstOrDefaultAsync(s => s.MatchId == matchId && s.PlayerId == playerId);
        if (statistic is null)
        {
            statistic = new PlayerMatchStatistic { Match = match, Player = player };
            db.PlayerMatchStatistics.Add(statistic);
        }

        // Minutes, starts and substitutions are left as they are.
        statistic.Goals = request.Goals;
        statistic.Assists = request.Assists;
        statistic.CleanSheet = request.CleanSheet;

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            matchId = statistic.MatchId,
            playerId = statistic.PlayerId,
            goals = statistic.Goals,
            assists = statistic.Assists,
            cleanSheet = statistic.CleanSheet,
        });
    }

    private static async Task<IResult> DeleteMatchStatsAsync(Guid playerId, Guid matchId, ApplicationDbContext db, HttpContext httpContext)
    {
        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManagePlayer(player))
        {
            return Results.Forbid();
        }

        var statistic = await db.PlayerMatchStatistics.FirstOrDefaultAsync(s => s.MatchId == matchId && s.PlayerId == playerId);
        if (statistic is null)
        {
            return Results.NotFound(new { message = "No stats are recorded for this player in that match." });
        }

        db.PlayerMatchStatistics.Remove(statistic);
        await db.SaveChangesAsync();

        return Results.NoContent();
    }

    private sealed record SaveMatchStatsRequest(int Goals, int Assists, bool CleanSheet);
}
