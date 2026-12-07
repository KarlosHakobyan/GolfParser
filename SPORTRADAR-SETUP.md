# Sportradar setup

1. Create/sign in to a Sportradar developer account and request access to the Golf API.
2. Obtain a Golf API key and confirm whether the key uses `trial` or `production`.
3. Configure the key on the backend only:
   `dotnet user-secrets set "Sportradar:ApiKey" "YOUR_KEY"`
4. The dashboard's Sportradar import requires:
   - Tour: `pga` or `euro`
   - Season year
   - Tournament UUID from the Sportradar Tournament Schedule feed
5. The backend calls the v3 Tournament Leaderboard endpoint and maps player identity, country, position, score, total strokes and per-round strokes where present.

Official docs:
- https://developer.sportradar.com/golf/reference/golf-overview
- https://developer.sportradar.com/golf/reference/golf-tournament-schedule
- https://developer.sportradar.com/golf/reference/golf-tournament-leaderboard

The API key must never be placed in frontend code or committed to Git.
