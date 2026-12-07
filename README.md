# Golf Parser

Golf tournament leaderboard importer and calculation workspace.

## Stack
- Backend: ASP.NET Core 8 Web API, EF Core, SQL Server
- Parsing: HttpClient + AngleSharp; Playwright-ready source adapter boundary
- Frontend: React + TypeScript + Vite
- Calculations: 15 tournament markets

## Requirements
- .NET 8 SDK
- Node.js 20+
- SQL Server (LocalDB, Express, or full instance)

## Open in Visual Studio
1. Open `GolfParser.sln` from the repository root (not the `backend` folder).
2. Visual Studio will load `GolfParser.Api` as the startup-capable .NET project.
3. Set `GolfParser.Api` as Startup Project if Visual Studio does not select it automatically.
4. The React frontend remains a separate Node/Vite app in the `frontend` folder.

## Run backend
1. Update `backend/GolfParser.Api/appsettings.json` connection string.
2. From the repository root (or set `backend/GolfParser.Api` as the working directory):
   ```bash
   dotnet restore backend/GolfParser.Api/GolfParser.Api.csproj
   dotnet run --project backend/GolfParser.Api/GolfParser.Api.csproj
   ```
3. API defaults to `http://localhost:5080`.

The API creates the database on startup with `EnsureCreated()` for this MVP.
For production, replace this with EF Core migrations.

## Run frontend
From `frontend`:
```bash
npm install
npm run dev
```
Open the Vite URL (normally http://localhost:5173).

## Importing
Paste a tournament URL and choose Import. The source adapters attempt to retrieve public page HTML.
Some sports sites render results in JavaScript, require cookies, or restrict automated access. In those cases use
`POST /api/tournaments/{id}/players/import-csv` or the CSV upload control in the UI.

CSV columns:
`position,playerName,country,round1,round2,round3,round4,total,toPar,status`

Position and total may be blank; totals are calculated from available rounds when possible.
For accurate final calculations, import a completed tournament with all four rounds and playoff metadata.

## Important calculation rules
- Golf scores are strokes; lower is better.
- Tied ranks use competition ranking (1, 2, 2, 4).
- Top N settlement: if a tie straddles the cutoff, all players in that tied group receive
  `qualifyingSlots / tiedPlayers` as the coefficient. If the tie starts exactly at N, coefficient is
  `tiedPlayers / 1`. Otherwise coefficient is 1 for each qualified player.
- Nationality markets return every player tied for the best score in the configured region.
- Dual Forecast returns winner paired individually with every player tied for second.
- Winning Margin returns `PlayOff` when the tournament was decided by a playoff; otherwise second-lowest
  total minus winning total.
- Playoff detection is not reliably inferable from score totals alone. It can be supplied as tournament
  metadata or detected from source-specific playoff status.

## Current limitations
This is a clean MVP foundation, not a guarantee that every live provider page can be parsed immediately.
Provider DOM and anti-bot behavior change. Each provider parser is isolated so selectors/API extraction can
be updated without changing the calculation engine.


## Sportradar integration
The backend now has a Sportradar Golf API adapter for PGA Tour (`pga`) and DP World Tour (`euro`).
It calls the v3 Tournament Leaderboard feed and keeps the API key on the server.

Configure the key securely (recommended):
```bash
cd backend/GolfParser.Api
dotnet user-secrets init
dotnet user-secrets set "Sportradar:ApiKey" "YOUR_SPORTRADAR_API_KEY"
dotnet user-secrets set "Sportradar:AccessLevel" "trial"
```
Or set the environment variable `Sportradar__ApiKey`. Do not put the key in React or commit it to source control.

In the dashboard open "Import with Sportradar API", select tour and season, and enter the tournament UUID from the Sportradar Tournament Schedule. The schedule feed is the authoritative source for tournament IDs; the leaderboard feed returns player positions, overall score/strokes and round-level stats.

Note: the initial adapter expects the API's JSON leaderboard payload. It includes tolerant field lookup but should be validated against the exact response available to your account. Trial access, feed coverage and production entitlements are controlled by Sportradar.


## Sportradar schedule discovery
After setting `Sportradar:ApiKey`, use:
`GET /api/Tournaments/sportradar/schedule?tour=pga&seasonYear=2026`
or `tour=euro` for DP World Tour.

The backend calls the documented v3 schedule route, returns tournament IDs and metadata,
and the existing Sportradar import uses the documented v3 leaderboard route.


## Dashboard schedule picker
The Sportradar panel can now load the selected tour/season schedule, choose a tournament by name, and import its leaderboard without manually copying the tournament UUID.


## Recent fixes
- Top Finish dead-heat coefficients now use the number of available qualifying places. A tie occupying Top 9 and Top 10 in Top 10 is 1.00 each; a six-player tie spanning ranks 2–7 in Top 5 is 1.50 each; six players tied at rank 5 in Top 5 are 6.00 each.
- Leaderboard import does not apply a 20-player cap. The 2026 Hero World Challenge is itself a 20-player field, so a 20-player leaderboard for that event is expected. Other tournaments should return the full leaderboard supplied by the Sportradar endpoint.
- Added a persistent Light/Dark theme switch in the top bar.
- Country codes returned as ISO alpha-3 values (for example AUT) are now retained instead of being displayed as missing.


## Private access (no public registration)
The app now requires username/password login. Public registration is disabled. Follow `AUTH-SETUP.md` and run `backend/GolfParser.Api/setup-auth.ps1` once to generate a JWT signing key and create the initial Admin account. All tournament endpoints require authentication. Admins can create/disable accounts from Swagger via `/api/auth/users`; passwords are stored as ASP.NET Core password hashes.
