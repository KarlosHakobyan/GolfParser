using System.Globalization;
using System.Text.Json;
using GolfParser.Api.Models;
using Microsoft.Extensions.Options;

namespace GolfParser.Api.Services.Parsing;

public record SportradarTournamentItem(
    string Id, string Name, string Status, string? StartDate, string? EndDate,
    string? Venue, string? Country, string Tour, int SeasonYear);

public class SportradarGolfClient(HttpClient http, IOptions<SportradarOptions> options)
{
    private readonly SportradarOptions _options = options.Value;

    public async Task<List<SportradarTournamentItem>> GetScheduleAsync(string tour, int seasonYear, CancellationToken ct)
    {
        var normalizedTour = NormalizeTour(tour);
        var root = await GetJsonAsync(
            $"https://api.sportradar.com/golf/{_options.AccessLevel}/{normalizedTour}/{_options.ApiVersion}/{_options.LanguageCode}/{seasonYear}/tournaments/schedule.json",
            ct);

        var tournaments = FindArray(root, "tournaments");
        if (tournaments is null)
            throw new InvalidOperationException("Sportradar schedule response did not contain a tournaments array. Check API access and response schema.");

        var result = new List<SportradarTournamentItem>();
        foreach (var item in tournaments.Value.EnumerateArray())
        {
            var id = GetString(item, "id");
            var name = GetString(item, "name");
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)) continue;
            var venue = FindObject(item, "venue");
            result.Add(new SportradarTournamentItem(
                id,
                name,
                GetString(item, "status") ?? "unknown",
                GetString(item, "start_date"),
                GetString(item, "end_date"),
                venue.HasValue ? GetString(venue.Value, "name") : null,
                venue.HasValue ? GetString(venue.Value, "country") : null,
                normalizedTour,
                seasonYear));
        }
        return result.OrderBy(x => x.StartDate).ToList();
    }

    public async Task<ParsedTournament> GetLeaderboardAsync(string tour, int seasonYear, string tournamentId, CancellationToken ct)
    {
        var normalizedTour = NormalizeTour(tour);
        var root = await GetJsonAsync(
            $"https://api.sportradar.com/golf/{_options.AccessLevel}/{normalizedTour}/{_options.ApiVersion}/{_options.LanguageCode}/{seasonYear}/tournaments/{Uri.EscapeDataString(tournamentId)}/leaderboard.json",
            ct);

        var tournament = FindObject(root, "tournament") ?? root;
        var tournamentName = GetString(tournament, "name") ?? $"Sportradar {normalizedTour.ToUpperInvariant()} {seasonYear}";
        var tournamentStatus = GetString(tournament, "status") ?? GetString(root, "status") ?? "";
        var leaderboard = FindArray(tournament, "leaderboard") ?? FindArray(root, "leaderboard");
        if (leaderboard is null)
            throw new InvalidOperationException("Sportradar response did not contain tournament.leaderboard. Check the API response.");

        var players = new List<GolfPlayer>();
        // Intentionally process every player returned by Sportradar. Do not Take(20):
        // limited-field events such as Hero World Challenge have 20 entrants, while
        // regular tour events can have substantially larger fields.
        foreach (var player in leaderboard.Value.EnumerateArray())
        {
            var first = GetString(player, "first_name");
            var last = GetString(player, "last_name");
            var name = GetString(player, "name");
            if (string.IsNullOrWhiteSpace(name))
                name = string.Join(" ", new[] { first, last }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (string.IsNullOrWhiteSpace(name)) continue;

            var rounds = FindArray(player, "rounds");
            var roundScores = new Dictionary<int, int>();
            if (rounds is not null)
            {
                foreach (var round in rounds.Value.EnumerateArray())
                {
                    var number = GetInt(round, "sequence") ?? GetInt(round, "number");
                    var strokes = GetInt(round, "strokes");
                    if (number is >= 1 and <= 4 && strokes.HasValue) roundScores[number.Value] = strokes.Value;
                }
            }

            var country = GetString(player, "country");
            players.Add(new GolfPlayer
            {
                Name = name.Trim(),
                CountryName = country,
                CountryCode = CountryCodeFromName(country),
                Position = GetInt(player, "position"),
                Round1 = roundScores.TryGetValue(1, out var r1) ? r1 : null,
                Round2 = roundScores.TryGetValue(2, out var r2) ? r2 : null,
                Round3 = roundScores.TryGetValue(3, out var r3) ? r3 : null,
                Round4 = roundScores.TryGetValue(4, out var r4) ? r4 : null,
                Total = GetInt(player, "strokes"),
                ToPar = GetInt(player, "score"),
                Status = GetString(player, "status") ?? "Active"
            });
        }

        return new ParsedTournament(tournamentName, "Sportradar", players,
            $"Imported {players.Count} player records from Sportradar Golf API ({normalizedTour}, {seasonYear}).")
        {
            IsPlayoff = tournamentStatus.Equals("playoff", StringComparison.OrdinalIgnoreCase)
        };
    }

    private async Task<JsonElement> GetJsonAsync(string url, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("Sportradar API key is missing. Set Sportradar:ApiKey using .NET User Secrets.");
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("x-api-key", _options.ApiKey);
        request.Headers.Add("Accept", "application/json");
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            throw new InvalidOperationException("Sportradar returned 403. Verify API key, Golf Base trial entitlement and access level.");
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Sportradar rate limit reached (429). Wait before retrying.");
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Sportradar returned HTTP {(int)response.StatusCode}: {body}");
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.Clone();
    }

    private static string NormalizeTour(string tour) => tour.Trim().ToLowerInvariant() switch
    {
        "dp world tour" or "dpworldtour" or "european tour" or "euro" => "euro",
        "pga tour" or "pga" => "pga",
        var other when new[] { "champ", "liv", "lpga", "oly", "pgad", "usga" }.Contains(other) => other,
        _ => throw new ArgumentException("Unsupported Sportradar tour. Use pga or euro.")
    };

    private static JsonElement? FindObject(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(name) && property.Value.ValueKind == JsonValueKind.Object) return property.Value;
                var nested = FindObject(property.Value, name);
                if (nested.HasValue) return nested;
            }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindObject(item, name);
                if (nested.HasValue) return nested;
            }
        return null;
    }

    private static JsonElement? FindArray(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(name) && property.Value.ValueKind == JsonValueKind.Array) return property.Value;
                var nested = FindArray(property.Value, name);
                if (nested.HasValue) return nested;
            }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
            {
                var nested = FindArray(item, name);
                if (nested.HasValue) return nested;
            }
        return null;
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static int? GetInt(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return null;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) ? n
            : int.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : null;
    }

    private static string? CountryCodeFromName(string? country)
    {
        if (string.IsNullOrWhiteSpace(country)) return null;
        var value = country.Trim().ToUpperInvariant();

        // Sportradar may return either a country name or an ISO-style alpha-3 code.
        if (value.Length == 3 && value.All(char.IsLetter)) return value;

        return value switch
        {
            "UNITED STATES" or "UNITED STATES OF AMERICA" => "USA",
            "ENGLAND" => "ENG", "SCOTLAND" => "SCO", "WALES" => "WAL",
            "NORTHERN IRELAND" => "NIR", "IRELAND" => "IRL", "AUSTRIA" => "AUT",
            "AUSTRALIA" => "AUS", "CANADA" => "CAN", "JAPAN" => "JPN",
            "SOUTH KOREA" or "KOREA, REPUBLIC OF" => "KOR", "CHINA" => "CHN",
            "SPAIN" => "ESP", "FRANCE" => "FRA", "GERMANY" => "GER",
            "SWEDEN" => "SWE", "NORWAY" => "NOR", "DENMARK" => "DEN",
            "ITALY" => "ITA", "SOUTH AFRICA" => "RSA", "NEW ZEALAND" => "NZL",
            "MEXICO" => "MEX", "ARGENTINA" => "ARG", "BRAZIL" => "BRA",
            "BELGIUM" => "BEL", "NETHERLANDS" or "THE NETHERLANDS" => "NED",
            "SWITZERLAND" => "SUI", "FINLAND" => "FIN", "PORTUGAL" => "POR",
            "POLAND" => "POL", "CZECH REPUBLIC" or "CZECHIA" => "CZE",
            "THAILAND" => "THA", "INDIA" => "IND", "PHILIPPINES" => "PHI",
            "MALAYSIA" => "MAS", "TAIWAN" => "TPE", "HONG KONG" => "HKG",
            "CHILE" => "CHI", "COLOMBIA" => "COL", "VENEZUELA" => "VEN",
            "PARAGUAY" => "PAR", "URUGUAY" => "URU", "PERU" => "PER",
            "ZIMBABWE" => "ZIM", "FIJI" => "FIJ",
            _ => null
        };
    }
}
