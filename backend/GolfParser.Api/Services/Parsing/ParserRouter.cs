using AngleSharp;
using GolfParser.Api.Models;

namespace GolfParser.Api.Services.Parsing;

public class ParserRouter(IHttpClientFactory httpClientFactory) : ITournamentParser
{
    public async Task<ParsedTournament> ParseAsync(string url, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("Please provide a valid http/https tournament URL.");

        var host = uri.Host.ToLowerInvariant();
        var source = host.Contains("europeantour") || host.Contains("dpworldtour") ? "DP World Tour"
            : host.Contains("flashscore") ? "Flashscore"
            : host.Contains("pgatour") ? "PGA Tour" : "Generic";

        var client = httpClientFactory.CreateClient("leaderboard");
        using var response = await client.GetAsync(uri, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"{source} returned HTTP {(int)response.StatusCode}. The provider may block automated requests.");

        var html = await response.Content.ReadAsStringAsync(cancellationToken);
        var context = BrowsingContext.New(Configuration.Default);
        var document = await context.OpenAsync(req => req.Content(html), cancellationToken);

        // Conservative generic extraction: provider-specific selectors belong in dedicated adapters.
        // Many live leaderboards are hydrated from JavaScript and will need a provider API/Playwright adapter.
        var title = document.QuerySelector("h1")?.TextContent.Trim()
                    ?? document.Title?.Trim()
                    ?? uri.Segments.LastOrDefault()?.Trim('/') ?? "Imported Tournament";

        var players = new List<GolfPlayer>();
        var rows = document.QuerySelectorAll("table tbody tr");
        foreach (var row in rows)
        {
            var cells = row.QuerySelectorAll("td").Select(x => x.TextContent.Trim()).ToList();
            if (cells.Count < 3) continue;
            var name = cells.FirstOrDefault(x => x.Length > 2 && x.Any(char.IsLetter));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 80) continue;
            var nums = cells.Select(ParseInt).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            if (players.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;

            players.Add(new GolfPlayer
            {
                Name = name,
                Position = nums.Count > 0 ? nums[0] : null,
                Round1 = nums.Count > 1 ? nums[1] : null,
                Round2 = nums.Count > 2 ? nums[2] : null,
                Round3 = nums.Count > 3 ? nums[3] : null,
                Round4 = nums.Count > 4 ? nums[4] : null,
                Total = nums.Count > 5 ? nums[5] : null,
                Status = "Active"
            });
        }

        var message = players.Count > 0
            ? $"Extracted {players.Count} possible leaderboard rows from static HTML. Verify provider field mapping."
            : "The page returned no parseable static leaderboard rows. This is common for JavaScript-rendered or protected sports pages. Use CSV import or add/update the provider-specific API adapter.";

        return new ParsedTournament(title, source, players, message);
    }

    private static int? ParseInt(string value)
    {
        var cleaned = value.Replace("−", "-").Replace("+", "").Trim();
        return int.TryParse(cleaned, out var result) ? result : null;
    }
}
