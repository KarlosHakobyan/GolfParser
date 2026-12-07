using GolfParser.Api.Models;

namespace GolfParser.Api.Services.Calculations;

public class GolfCalculationEngine
{
    private static readonly HashSet<string> Europe = new(StringComparer.OrdinalIgnoreCase)
    { "AUT","BEL","CZE","DEN","ENG","ESP","FIN","FRA","GER","GRE","HUN","IRL","ITA","NED","NOR","POL","POR","SCO","SWE","SUI","WAL","GBR","NIR","ISL","SVK","UKR" };
    private static readonly HashSet<string> Americas = new(StringComparer.OrdinalIgnoreCase)
    { "USA","CAN","MEX","ARG","BRA","CHI","COL","VEN","PER","URU","PAR" };
    private static readonly HashSet<string> GbIreland = new(StringComparer.OrdinalIgnoreCase)
    { "ENG","SCO","WAL","NIR","IRL","GBR" };
    private static readonly HashSet<string> Asia = new(StringComparer.OrdinalIgnoreCase)
    { "JPN","KOR","CHN","IND","THA","PHI","MAS","MYS","SIN","IDN","TPE","HKG","PAK","BAN","SRI","VIE" };

    public object Calculate(Tournament tournament)
    {
        var players = tournament.Players.Where(IsClassified).ToList();
        var rounds = Enumerable.Range(1, 4).Select(r => new
        {
            Round = r,
            Leaders = LeadersAfter(players, r).Select(PlayerDto).ToList()
        }).ToList();

        if (players.Count == 0)
        {
            return new
            {
                tournament = new { tournament.Id, tournament.Name, tournament.Source, tournament.IsPlayoff, PlayerCount = 0 },
                message = "No completed player scores are available. Import a completed leaderboard first."
            };
        }

        var winnerScore = players.Min(p => p.Total!.Value);
        var winners = players.Where(p => p.Total == winnerScore).ToList();
        var secondScore = players.Where(p => p.Total > winnerScore).Select(p => p.Total!.Value).DefaultIfEmpty().Min();
        var second = secondScore == int.MaxValue ? new List<GolfPlayer>() : players.Where(p => p.Total == secondScore).ToList();

        return new
        {
            tournament = new { tournament.Id, tournament.Name, tournament.Source, tournament.IsPlayoff, PlayerCount = players.Count },
            leaderAfterRounds = rounds.Take(3),
            leaderAfterEveryRoundAndWinner = new
            {
                Rounds = rounds,
                Winner = winners.Select(PlayerDto),
                WinningScore = winnerScore
            },
            topFinishes = new
            {
                Top5 = TopFinish(players, 5),
                Top10 = TopFinish(players, 10),
                Top20 = TopFinish(players, 20),
                Top30 = TopFinish(players, 30)
            },
            toBePlayOff = tournament.IsPlayoff ? "Yes" : "No",
            nationalityOfWinner = winners.Select(p => new { p.Name, Country = Country(p) }),
            nationalityLeaders = new
            {
                TopEuropean = RegionalLeaders(players, Europe),
                TopAmerican = RegionalLeaders(players, Americas),
                TopGbIreland = RegionalLeaders(players, GbIreland),
                TopAsian = RegionalLeaders(players, Asia),
                TopRestOfWorld = RegionalLeaders(players, new HashSet<string>(
                    players.Select(p => Code(p)).Where(c => c != null && !Europe.Contains(c) && !Americas.Contains(c) && !Asia.Contains(c)),
                    StringComparer.OrdinalIgnoreCase))
            },
            dualForecast = winners.SelectMany(w => second.Select(s => new { Winner = w.Name, Second = s.Name })).ToList(),
            winningMargin = tournament.IsPlayoff ? "PlayOff" : second.Count == 0 ? "N/A" : (secondScore - winnerScore).ToString()
        };
    }

    private static bool IsClassified(GolfPlayer p) =>
        p.Total.HasValue && !new[] { "WD", "DQ", "DNS", "CUT", "MDF" }.Contains(p.Status.ToUpperInvariant());

    private static IEnumerable<GolfPlayer> LeadersAfter(List<GolfPlayer> players, int round)
    {
        var scored = players.Select(p => new { Player = p, Score = p.GetCumulativeScore(round) })
            .Where(x => x.Score.HasValue).ToList();
        if (scored.Count == 0) return [];
        var min = scored.Min(x => x.Score!.Value);
        return scored.Where(x => x.Score == min).Select(x => x.Player);
    }

    private static object TopFinish(List<GolfPlayer> players, int cutoff)
    {
        var ordered = players.OrderBy(p => p.Total).ToList();
        var groups = ordered.GroupBy(p => p.Total!.Value).ToList();
        var result = new List<object>();
        var rank = 1;
        foreach (var group in groups)
        {
            var tied = group.ToList();
            if (rank > cutoff) break;
            // Only charge a dead-heat coefficient when the tie extends beyond
            // the available qualifying places. A tie occupying positions 9 and 10
            // in Top 10 uses two available places, so each coefficient is 1.00.
            // Six tied players at rank 2 in Top 5 occupy four qualifying places: 6 / 4 = 1.50.
            // Six tied players starting exactly at rank 5 occupy one qualifying place: 6 / 1 = 6.00.
            var availablePlaces = cutoff - rank + 1;
            var qualifyingPlaces = Math.Min(tied.Count, availablePlaces);
            var coefficient = tied.Count > qualifyingPlaces
                ? (double)tied.Count / qualifyingPlaces
                : 1d;
            // A tie crossing the boundary gets tied players / available qualifying slots.
            // Example: six players tied from 2nd through 7th in Top 5 => 6 / 4 = 1.5.
            // Six players tied exactly at 5th => 6 / 1 = 6.
            foreach (var p in tied)
                result.Add(new { p.Name, Place = rank, Coefficient = Math.Round(coefficient, 4), p.Total, p.CountryCode });
            rank += tied.Count;
        }
        return new { Cutoff = cutoff, QualifiedPlayers = result };
    }

    private static object RegionalLeaders(List<GolfPlayer> players, HashSet<string> region)
    {
        var eligible = players.Where(p => Code(p) is string code && region.Contains(code)).ToList();
        if (eligible.Count == 0) return new { Status = "No eligible players", Players = Array.Empty<object>() };
        var best = eligible.Min(p => p.Total!.Value);
        return new { Status = "Available", Players = eligible.Where(p => p.Total == best).Select(PlayerDto).ToList() };
    }

    private static object PlayerDto(GolfPlayer p) => new
    { p.Name, p.CountryCode, p.CountryName, p.Position, p.Total, p.ToPar, p.Status };

    private static string? Code(GolfPlayer p) => p.CountryCode?.Trim().ToUpperInvariant();
    private static string Country(GolfPlayer p) => p.CountryName ?? p.CountryCode ?? "Unknown";
}
