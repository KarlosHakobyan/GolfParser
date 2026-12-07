namespace GolfParser.Api.Models;

public record ImportRequest(string Url, string? Name = null);
public record PlayoffRequest(bool IsPlayoff);
public record ImportResult(int TournamentId, string TournamentName, string Source, int PlayersImported, string Message);
