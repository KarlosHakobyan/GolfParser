namespace GolfParser.Api.Models;

public class GolfPlayer
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public string Name { get; set; } = "";
    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }
    public int? Position { get; set; }
    public int? Round1 { get; set; }
    public int? Round2 { get; set; }
    public int? Round3 { get; set; }
    public int? Round4 { get; set; }
    public int? Total { get; set; }
    public int? ToPar { get; set; }
    public string Status { get; set; } = "Active";
    public int? PlayoffScore { get; set; }

    public int? GetRound(int round) => round switch
    {
        1 => Round1, 2 => Round2, 3 => Round3, 4 => Round4, _ => null
    };

    public int? GetCumulativeScore(int round)
    {
        var scores = Enumerable.Range(1, round).Select(GetRound).ToList();
        return scores.All(x => x.HasValue) ? scores.Sum(x => x!.Value) : null;
    }
}
