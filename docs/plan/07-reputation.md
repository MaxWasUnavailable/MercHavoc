# 07 — Reputation & employers

**Size:** M · **Phase:** P1 (flat employer standing) → P2 (notoriety, standing effects, minor factions)

## Goal
The contract board grows with the outfit: how well known it is caps the difficulty it is offered, and what each faction thinks of it decides what that faction offers, and what it sends when it is the opposing force (D58).

## Game facts
- No factions in code. The opposition is classified per mission by `EnemyTypeData` and `MissionHIVEType` ("HIVE type").
- Asset strings show a "Militia" (HQ, outposts, transports) and many machine enemy types (Technical, TukTuk, Marauder, Tyrant, Uhlan, Constable, SnapMite, Carrier, Cruiser…).

## Design
Two scores, both saved with the outfit's contracts. The numbers are starting values in content, to be tuned in playtesting. Points marked *(default, question n)* are not agreed; see Open questions.

### Notoriety
One score for the outfit, 0 to 100, starting at 0. It sets the **ceiling**, the highest difficulty any contract on the board has:

| Notoriety | 0 | 6 | 13 | 27 | 45 | 65 | 86 |
|---|---|---|---|---|---|---|---|
| Ceiling | 2 | 3 | 4 | 5 | 6 | 7 | 8 |

A settled contract changes it by its difficulty against the ceiling it was posted under. Every ending but completion is a failure, an abandoned contract included.

| Contract | Completed | Failed |
|---|---|---|
| at the ceiling | +4 | -3 |
| one below | +3 | -4 |
| two or more below | +2 | -5 |
| the easy slot | +1 | -5 |

Losing it lowers the ceiling again. It has no other effect and no drift.

### Standing
A score per faction, -50 to 50, starting at 0. An employer's `standingGain` and `standingLoss` (faction file) move it on settling, as posted with the contract; a change stops at the cap, and the record keeps what actually changed. Each band has a word:

| Band | Standing | Difficulty offered: ceiling / one below / two below | Pay | As the opposing force |
|---|---|---|---|---|
| Hunted | -50 to -40 | 0 / 0 / 100 % | × 0.5 | reinforcements and a kill squad |
| Hostile | -39 to -20 | 0 / 30 / 70 % | × 0.75 | reinforcements |
| Cold | -19 to -5 | 20 / 50 / 30 % | × 1 | |
| Neutral | -4 to 4 | 45 / 35 / 20 % | × 1 | |
| Friendly | 5 to 19 | 60 / 30 / 10 % | × 1 | |
| Trusted | 20 to 39 | 70 / 25 / 5 % | × 1 | |
| Favoured | 40 to 50 | 85 / 15 / 0 % | × 1 | (market access, below) |

- **Offers.** An employer draws the difficulty of its contracts from its band's weights, never above the ceiling nor below 1. An employer with very low standing still hires: its work is easier and pays badly. The pay factor covers pay and bonuses. High standing pays through difficulty, which pay already follows; it has no factor of its own *(default, question 6)*.
- **Recovering with an employer** is working for it: its contracts give their full gain in every band.
- **How often an employer posts** doesn't depend on standing.

### Board
Five contracts, drawn one after the other:

1. An employer, weighted by the templates it can post, each template counting one over its number of employers (the shares an even draw of templates gives).
2. A difficulty from the employer's band.
3. A template of the employer that covers the difficulty and isn't on the board; when there is none, the nearest difficulty that has one, the lower first, up to the ceiling; an employer without any isn't drawn. Templates repeat only when none is left in reach, and a ceiling below every template counts as the lowest of them, so a board is never short.
4. A target and the rest, as before ([05](05-contracts.md)).

Drawing the difficulty before the template keeps added templates from shifting the difficulties offered. From ceiling 4 the fifth contract is the **easy slot**: its difficulty is drawn evenly from 1 to the ceiling minus 3, its highest, whatever the employer's band, and completing it gives 1 notoriety and at most 1 standing. It is drawn first, so the other contracts never take the few templates easy enough for it. Below ceiling 4 the bands reach difficulty 1 by themselves. So easy work fades to one slot and never disappears. Locked contracts aren't shown.

### Opposing factions
- **Who keeps standing as an opposing force** *(default, question 1)*: a faction whose file has an `opposition` block, shipped for the Militia, the UEE, the Coalition and the Dune raiders. The HIVE strains have none: nobody can work for them and most contracts are against them, so every outfit would end up hunted for good (at the raiders' loss, -20 after about 11 contracts and -40 after about 22). The HIVE broker, the Haulers and the Holdouts are never targets; their standing only decides their offers.
- **How it falls** *(default, question 2)*: completing a contract against such a faction costs `opposition.standingLoss` (5) with it. Failing one costs `opposition.failedStandingLoss` (0).
- **How it recovers** *(default, question 3)*: an employer by working for it; a faction that hires no one (the raiders) by 1 every 10 days of the calendar while it is below 0 (`opposition.recoveryDays`, counted from the founding day: day 11, 21 and so on).

A faction that is both employer and target has one standing: an outfit hunted by the Militia still gets its cheap work.

### Reinforcements and kill squads
A contract posted against a faction with standing -20 or lower gets extra reinforcements, and one at -40 or lower also a kill squad *(default, question 4: both rather than one in place of the other)*, from a `hostility` list in `force-recipes.json` ([14](14-opposing-forces.md)):

```jsonc
"squadPatterns": [
  { "id": "kill-squad", "slots": [ { "role": ["assault", "line"], "tier": "ceiling" }, { "role": ["assault", "fire-support", "line"], "tier": "ceiling" }, { "role": "scout", "optional": true } ] }
],
"hostility": [
  { "levels": ["reinforcements", "kill-squad"], "pattern": ["strike", "patrol"], "share": 0.3, "maxCopies": 2, "when": { "afterSeconds": 90 },
    "at": "sectors", "order": "assault", "notice": "Reinforcements inbound." },
  { "levels": ["kill-squad"], "pattern": "kill-squad", "share": 0.8, "maxCopies": 1, "when": { "afterSeconds": 150 },
    "at": "sectors", "order": "hunt", "notice": "Kill squad inbound." }
]
```

- **By hostility level**: a contract stores its target's level (`Reputation.HostilityOf`, the `hostility` of the standing's band in `reputation.json`), and an entry is fielded at the levels it lists, so the thresholds are in one file.
- **Fielded by the target faction** from its own catalogue, at the contract's difficulty and budget, on top of the contract's force, whichever recipe or hand-written force it is. They are drawn from a sequence of their own, so the rest of the force is what it would have been, and stored with the contract. A spawn the catalogue can't fill is left out.
- **The squads** *(as garrison reinforcements with the shipped catalogues, 500 seeds per faction and difficulty 1 to 10, every one filled)*: the human factions' reinforcements are 2 to 3 vehicles, mostly of tier 1 and 2, up to difficulty 8. Their kill squad is two tier-2 vehicles up to difficulty 3 (one of them tier 1 for the Coalition at 1; often with a scout at 2 and 3), up to two of tier 3 at 4 and two of tier 3 from 5. At share 0.6 the Militia, the UEE and the Coalition field at most one tier-3 vehicle up to 6; at 1.0 the Militia's has a boss in it at 8 in every draw.
- **Not the boss pattern.** A kill squad is for every faction from difficulty 1; the Coalition and the raiders have no boss, and the human bosses come in at difficulty 8 (D57). A garrison's own heavy and boss drops are rolled as ever, on top.
- **Entry.** By the ground, at a sector point at least 175 units from the player's unit, after a time rather than on an objective, so neither lands with the heavy and boss drops of a completed objective. `assault` steers to the protect sites of a defence and hunts elsewhere.
- **Effects of existing rules.** They aren't elimination targets (D36); they keep the force finite, but the area isn't safe until both have come, so the escape menu's Exit doesn't complete a contract before then; the living-unit cap holds them back; their kills count and their wrecks are salvage. Pay doesn't change.
- **Duels** (`startUnits` recipes) never get either (D50), nor does a contract without a force.

### Market access
At 40 or higher a faction's market stock opens to the outfit. Reputation answers one query, `Reputation.HasMarketAccess(factionId)`. The market's gating is [09](09-market.md)'s: stock that belongs to a faction is listed when the query holds, at the one place in Core that decides what is listed. Nothing in this plan builds stock.

## Simulated
*(The draw above on the shipped templates including those of difficulty 6 to 8 and, where said, four assumed templates of difficulty 1 to 5 against human targets; a flat 85 % success at every difficulty; contracts picked at random unless said; half a bonus objective's pay per completed contract, upkeep and repairs left out; 1200 outfits each. Not playtest data.)*

| Contracts settled | 0 | 5 | 10 | 20 | 40 | 80 |
|---|---|---|---|---|---|---|
| Notoriety | 0 | 12 | 22 | 41 | 77 | 99 |
| Mean difficulty offered | 1.6 | 2.5 | 3.1 | 4.0 | 5.7 | 6.5 |
| Offers at difficulty 6+ | 0 % | 0 % | 0 % | 16 % | 66 % | 80 % |
| Easiest offer on the board | 1.0 | 1.3 | 1.4 | 1.7 | 2.6 | 3.0 |

- **Ceilings** 3 / 4 / 5 / 6 / 7 / 8 after 2 / 5 / 12 / 22 / 32 / 43 contracts (median).
- **New outfit.** A first board is 1.6 on average (4.4 without the ramp). Ten contracts earn 73,000 Scrip (113,000 without), 107,000 when the best paid is always taken (with the assumed templates). Duels are 28 % of a first board, 20 % with the assumed templates, since only four shipped templates reach difficulty 1.
- **Established.** Every board keeps one easy contract; from notoriety 90, succeeding 40 % of the time brings the ceiling from 8 to 7.4 after 5 contracts, 6.4 after 20 and 4.9 after 40.
- **Specialist.** Taking one employer's contracts first, with the assumed templates: the Militia 16 / 31 / 48 after 10 / 20 / 40 contracts, the Coalition 11 / 21 / 39, the Haulers 11 / 20 / 39. Favoured comes after about 25 contracts for the Militia and 40 for the others. The Militia specialist is at -19 with the Coalition and -17 with the raiders after 40 contracts, -45 and -39 after 80; someone who goes after the raiders is at -20 after 7 contracts and -40 after 15. An outfit that picks at random is at -20 or lower with someone in 49 % of the runs after 40, in 11 % without the assumed templates: the shipped boards hold under 20 % human targets up to ceiling 5, so the effects stay rare until more human contracts ship.
- **Failing.** At 70 % the ceiling is 4.2 after 20 contracts and 5.3 after 40. At 50 % notoriety settles around 10 (ceiling 3) and stays there, and employers with a high loss turn Cold (the UEE -16, the HIVE broker -13 after 80). At 40 % for one employer the ceiling stays at 2 or 3. An employer at -30 worked for at 85 % is Neutral or better after about 20 contracts.
- **An employer's offers** at ceiling 5 (Militia, mean difficulty and pay): Hunted 3.0, 4,300; Hostile 3.3, 6,800; Cold 3.9, 10,200; Neutral 4.3, 10,800; Trusted 4.7, 11,500; Favoured 4.9, 11,800.

Pace assumes that success doesn't fall with difficulty. With success of 95 / 85 / 68 / 45 % one below, at, one above and two above a strength of 2.5 + 0.1 per contract, ceiling 8 comes after 49 contracts instead of 44 (with the assumed templates).

## UI
[11](11-ui.md) names the widgets. Words and bars only, no explaining text.

- **Contract row** (region popup): "D4" before the type on the second line, coloured by the difficulty itself: 1 and 2 green, 3 and 4 the text colour, 5 and 6 orange, 7 and up red. A contract with hostility ends with "Reinforced" (orange) or "Kill squad" (red).
- **Contract details**: Target takes its band's word ("Planetary Militia, Hostile") where the target keeps standing; Standing is the employer's word with the number ("Trusted, +32"), since the panel itself only shows while its row is hovered or selected; At Stake is "+3 / -2"; Notoriety is "+4 / -3"; Opposition is "-5" with the target where it keeps standing.
- **Ledger** (Hub): the right third is headed Reputation. First a Notoriety bar, 0 to 100, with ticks at the ceilings and the current ceiling ("D5") at its end. Then a line per faction with a standing: name, band word in its colour, and a bar from -50 to 50 filled from its centre. Hovering a bar shows the exact number in a hover card (for notoriety also the next ceiling, "D6 at 45"). Every employer and every faction with `opposition` is listed, Neutral ones too.
- **Band colours:** Hunted and Hostile red, Cold orange, Neutral the text colour, Friendly and up green.
- **Mission end debrief and settled contracts:** the changes, "Standing +3", "Notoriety +4" and, against a faction that keeps standing, its name and "-5".
- **Mission HUD:** the spawns' notices, nothing more.

## Implementation
- **Core** (`Reputations/`): `ReputationFile` parses `Content/reputation.json` (the notoriety's maximum, ceilings and stakes; the standing's cap, market access and bands, each with its offers, pay factor and hostility; the easy slot) into `ReputationRules`, with the factions, whose files hold `employment` and `opposition`. `Reputation` holds notoriety, standings and the day up to which standing has recovered, and answers `Ceiling`, `BandWith(faction)`, `HostilityOf(faction)` (none for a faction without `opposition`) and `HasMarketAccess(faction)`, for any faction. `ContractBook` owns it. `StakesOf(contract, easy)` gives a contract's stakes (`ContractStakes`: standing, notoriety and the target's standing, each for completion and failure), which a contract is generated with and keeps, so a later change of notoriety doesn't move them; a contract above the ceiling has the stakes of one at it. `Settle` applies them and returns what actually changed, which the record keeps (`Preview` gives the same without changing it); `Recover(today)` is the calendar's part, the same however often it is called. The book's `ClearBoard` makes way for a new board. The hostility is read and checked but not yet in play.
- **Saved** in `Contracts.json` (schema 7) and the debrief in `Company.json` (schema 16).
- **Generator** (`ContractGenerator`): `GenerateBoard` takes the reputation; the same seed and reputation give the same board. `merc contract template` and contracts generated for testing (`Generate`) take any difficulty of their template, with the pay and stakes of the reputation when given one.
- **Plugin**: `ContractRules` reads the file (without it contracts are unavailable), `OutfitContracts` calls the recovery when the outfit's contracts are used ([05](05-contracts.md), Settlement), and the mission end debrief shows the changes ([11](11-ui.md)). Planned: the rest of UI above.
- **Debug:** `merc reputation` lists notoriety, ceiling and, per faction, whether it is an employer and an opposition, its standing, band, hostility and market access; `merc reputation notoriety <n>` and `merc reputation standing <faction> <n>` set them and post a new board. `merc contract list` shows each contract's stakes, and `merc contract report` each settled one's changes.

## Verification
Core: file checks; the ceiling and the notoriety change per difficulty, ending and easy slot; clamping and what the record keeps; bands at their edges; the draw (never above the ceiling, the easy slot from ceiling 4, no template twice, never a short board, every employer at every ceiling it can serve, on many seeds and reputations); pay factors; target loss and recovery; hostility per threshold and recipe, none on duels, base force unchanged; every human catalogue fills both spawns at every difficulty; a schema 7 round trip. In game: a board at notoriety 0 and at 90; a Hostile and a Hunted target's contract fields its squads with their notices; the row, details, Ledger and debrief.

## Later
Negotiation (pay against salvage share), rivalries (working for one faction lowering another's standing without a contract against it), difficulties 9 and 10.

## Open questions
Each has the default used above.

| # | Question | Default |
|---|---|---|
| 1 | Which factions hold grudges as an opposing force? | Militia, UEE, Coalition and raiders; the HIVE strains don't |
| 2 | What lowers a target's standing, and by how much? | completing a contract against it, -5; failing costs nothing with it (`failedStandingLoss`) |
| 3 | How does it recover with the raiders, who hire no one? | +1 every 10 days while below 0; employers only by working for them |
| 4 | Is the kill squad added to the -20 reinforcements, or instead of them? And does it walk in (after 150 s, 175 units away) or drop next to the player? | added; walks in |
| 5 | What stock does +40 open: only factions with a catalogue of their own, or every employer? | decided with the market's stock design; the query answers for any employer |
| 6 | Does high standing also raise pay? | no, it offers harder and so better paid work |
| 7 | Notoriety bar on the Ledger only, or on the status bar too? | Ledger only |
