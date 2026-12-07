namespace GolfParser.Api.Models;

public class Tournament
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string Status { get; set; } = "Imported";
    public bool IsPlayoff { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public List<GolfPlayer> Players { get; set; } = [];
}
