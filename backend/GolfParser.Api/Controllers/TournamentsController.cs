using System.Globalization;
using CsvHelper;
using GolfParser.Api.Data;
using GolfParser.Api.Models;
using GolfParser.Api.Services.Calculations;
using GolfParser.Api.Services.Parsing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace GolfParser.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class TournamentsController(GolfDbContext db, ITournamentParser parser, SportradarGolfClient sportradar, GolfCalculationEngine calculations) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await db.Tournaments.Include(x => x.Players).OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Id, x.Name, x.Source, x.SourceUrl, x.Status, x.IsPlayoff, PlayerCount = x.Players.Count, x.CreatedAtUtc })
            .ToListAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var tournament = await db.Tournaments.Include(x => x.Players).FirstOrDefaultAsync(x => x.Id == id);
        return tournament is null ? NotFound() : Ok(tournament);
    }

    [HttpPost("import")]
    public async Task<IActionResult> Import([FromBody] ImportRequest request, CancellationToken ct)
    {
        try
        {
            var parsed = await parser.ParseAsync(request.Url, ct);
            var tournament = new Tournament
            {
                Name = request.Name ?? parsed.Name,
                Source = parsed.Source,
                SourceUrl = request.Url,
                Status = parsed.Players.Count > 0 ? "Imported - verify data" : "Needs CSV import",
                Players = parsed.Players
            };
            db.Tournaments.Add(tournament);
            await db.SaveChangesAsync(ct);
            return Ok(new ImportResult(tournament.Id, tournament.Name, tournament.Source, tournament.Players.Count, parsed.Message));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }



    [HttpGet("sportradar/schedule")]
    public async Task<IActionResult> GetSportradarSchedule([FromQuery] string tour = "pga", [FromQuery] int seasonYear = 2026, CancellationToken ct = default)
    {
        try
        {
            var schedule = await sportradar.GetScheduleAsync(tour, seasonYear, ct);
            return Ok(new { tour, seasonYear, count = schedule.Count, tournaments = schedule });
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("import-sportradar")]
    public async Task<IActionResult> ImportSportradar([FromBody] SportradarImportRequest request, CancellationToken ct)
    {
        try
        {
            var parsed = await sportradar.GetLeaderboardAsync(request.Tour, request.SeasonYear, request.TournamentId, ct);
            var tournament = new Tournament
            {
                Name = request.Name ?? parsed.Name,
                Source = "Sportradar",
                SourceUrl = request.SourceUrl ?? $"https://developer.sportradar.com/golf",
                Status = parsed.Players.Count > 0 ? "Imported from Sportradar" : "Needs data verification",
                IsPlayoff = parsed.IsPlayoff,
                Players = parsed.Players
            };
            db.Tournaments.Add(tournament);
            await db.SaveChangesAsync(ct);
            return Ok(new ImportResult(tournament.Id, tournament.Name, tournament.Source, tournament.Players.Count, parsed.Message));
        }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("{id:int}/players/import-csv")]
    public async Task<IActionResult> ImportCsv(int id, IFormFile file, CancellationToken ct)
    {
        var tournament = await db.Tournaments.Include(x => x.Players).FirstOrDefaultAsync(x => x.Id == id);
        if (tournament is null) return NotFound();
        if (file.Length == 0) return BadRequest(new { message = "Empty CSV file." });

        using var reader = new StreamReader(file.OpenReadStream());
        using var csv = new CsvReader(reader, CultureInfo.InvariantCulture);
        csv.Context.RegisterClassMap<GolfPlayerCsvMap>();
        var rows = csv.GetRecords<GolfPlayerCsvRow>().ToList();
        db.Players.RemoveRange(tournament.Players);
        tournament.Players = rows.Select(x => new GolfPlayer
        {
            TournamentId = id, Name = x.PlayerName, CountryCode = x.Country, Position = x.Position,
            Round1 = x.Round1, Round2 = x.Round2, Round3 = x.Round3, Round4 = x.Round4,
            Total = x.Total ?? new[] { x.Round1, x.Round2, x.Round3, x.Round4 }.Where(v => v.HasValue).Sum(v => v!.Value),
            ToPar = x.ToPar, Status = string.IsNullOrWhiteSpace(x.Status) ? "Active" : x.Status
        }).ToList();
        tournament.Status = "CSV imported";
        await db.SaveChangesAsync(ct);
        return Ok(new { imported = tournament.Players.Count });
    }

    [HttpPatch("{id:int}/playoff")]
    public async Task<IActionResult> SetPlayoff(int id, PlayoffRequest request)
    {
        var tournament = await db.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();
        tournament.IsPlayoff = request.IsPlayoff;
        await db.SaveChangesAsync();
        return Ok(new { tournament.Id, tournament.IsPlayoff });
    }

    [HttpGet("{id:int}/calculations")]
    public async Task<IActionResult> Calculate(int id)
    {
        var tournament = await db.Tournaments.Include(x => x.Players).FirstOrDefaultAsync(x => x.Id == id);
        return tournament is null ? NotFound() : Ok(calculations.Calculate(tournament));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var tournament = await db.Tournaments.FindAsync(id);
        if (tournament is null) return NotFound();
        db.Tournaments.Remove(tournament);
        await db.SaveChangesAsync();
        return NoContent();
    }
}

public class GolfPlayerCsvRow
{
    public int? Position { get; set; }
    public string PlayerName { get; set; } = "";
    public string? Country { get; set; }
    public int? Round1 { get; set; }
    public int? Round2 { get; set; }
    public int? Round3 { get; set; }
    public int? Round4 { get; set; }
    public int? Total { get; set; }
    public int? ToPar { get; set; }
    public string? Status { get; set; }
}

public sealed class GolfPlayerCsvMap : CsvHelper.Configuration.ClassMap<GolfPlayerCsvRow>
{
    public GolfPlayerCsvMap()
    {
        Map(x => x.Position).Name("position").Optional();
        Map(x => x.PlayerName).Name("playerName", "player", "name");
        Map(x => x.Country).Name("country", "countryCode").Optional();
        Map(x => x.Round1).Name("round1", "r1").Optional();
        Map(x => x.Round2).Name("round2", "r2").Optional();
        Map(x => x.Round3).Name("round3", "r3").Optional();
        Map(x => x.Round4).Name("round4", "r4").Optional();
        Map(x => x.Total).Name("total", "score").Optional();
        Map(x => x.ToPar).Name("toPar").Optional();
        Map(x => x.Status).Name("status").Optional();
    }
}

public record SportradarImportRequest(string Tour, int SeasonYear, string TournamentId, string? Name = null, string? SourceUrl = null);
