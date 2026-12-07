using GolfParser.Api.Models;

namespace GolfParser.Api.Services.Parsing;

public interface ITournamentParser
{
    Task<ParsedTournament> ParseAsync(string url, CancellationToken cancellationToken);
}

public record ParsedTournament(string Name, string Source, List<GolfPlayer> Players, string Message)
{
    public bool IsPlayoff { get; init; }
}
