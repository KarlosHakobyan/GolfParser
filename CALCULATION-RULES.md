# Calculation rules — version 1

1. Leader after Round 1, 2, 3: minimum cumulative strokes; return every tied player.
2. Leader after every round and Winner: same calculation for R1–R4; final minimum is winner(s).
3–6. Top 5 / 10 / 20 / 30: order by total strokes ascending, use competition ranks.
   - If all tied players fit inside the remaining qualifying places: coefficient 1 for each.
   - If a tie crosses the cutoff: coefficient = number of tied players / remaining qualifying places.
   - If a tie begins exactly at the cutoff: remaining qualifying places = 1, so coefficient = tied players / 1.
   - Example Top 5, six tied players occupying ranks 2–7: 6 / 4 = 1.5 for each.
   - Example Top 5, six tied at rank 5: 6 / 1 = 6 for each.
7. To Be a Play Off: tournament metadata flag, manually set if source does not provide reliable playoff data.
8. Nationality of Winner: every player tied on the lowest final score, with country.
9–13. Top European / American / GB & Ireland / Asian / Rest of World: lowest final score among eligible country codes; return all tied leaders. If no eligible players, return "No eligible players".
14. Dual Forecast: each winner paired separately with every player tied for second.
15. Winning Margin: "PlayOff" when IsPlayoff is true; otherwise second-lowest distinct total minus winning total, in strokes.

Important: Region country-code sets are starter defaults and should be reviewed/configured for the tournament's market definition. Country code should be ISO-3 where possible.

## Additional markets

- **First Round TOP 5 / 10 / 20**: rank players by Round 1 score (lowest score first) and apply the same dead-heat coefficient rule used by tournament Top Finishes. Tied players are all shown, including ties that cross the qualifying cutoff.
- **Make / Miss Cut**: uses the imported leaderboard status and round data. `CUT` / `MISS CUT` players are listed as Missed Cut. Players with a Round 2 or later score (and `MDF`, meaning made cut but did not finish) are listed as Made Cut. Withdrawn, disqualified and did-not-start players are not treated as missed-cut selections.
- **Library removal**: the trash action removes the tournament and its associated player rows from the database after confirmation.
