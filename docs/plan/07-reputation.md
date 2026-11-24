# 07 — Reputation & employers

**Size:** M · **Phase:** P1 (flat employer standing) → P2 (notoriety, standing effects, minor factions)

## Goal
The contract board grows with the outfit: how well known it is caps the difficulty it is offered, and what each faction thinks of it decides what that faction offers, and what it sends when it is the opposing force (D58).

## Game facts
- No factions in code. The opposition is classified per mission by `EnemyTypeData` and `MissionHIVEType` ("HIVE type").
- Asset strings show a "Militia" (HQ, outposts, transports) and many machine enemy types (Technical, TukTuk, Marauder, Tyrant, Uhlan, Constable, SnapMite, Carrier, Cruiser…).

## Design
Two scores, both saved with the outfit's contracts. The numbers are starting values in content, to be tuned in playtesting.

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

- **Offers.** An employer draws the difficulty of its contracts from its band's weights, never above the ceiling nor below 1. An employer with very low standing still hires: its work is easier and pays badly. The pay factor covers pay and bonuses. High standing pays through difficulty, which pay already follows; it has no factor of its own.
- **Recovering with an employer** is working for it: its contracts give their full gain in every band.
- **How often an employer posts** doesn't depend on standing.

### Board
Five contracts, drawn one after the other:

1. An employer, weighted by the templates it can post, each template counting one over its number of employers (the shares an even draw of templates gives).
2. A difficulty from the employer's band.
3. A template of the employer that covers the difficulty and keeps to the board's limits (below); when there is none, the nearest difficulty that has one, the lower first, up to the ceiling; an employer without any isn't drawn. A ceiling below every template counts as the lowest of them.
4. A target and the rest, as before ([05](05-contracts.md)).

**Limits** (D63): a template is on the board once, its map once and its mission type at most twice. Each limit holds while a template in reach keeps to it and to the limits before it, so templates, maps and types repeat only when none is left and a board is never short. Two contracts share a map when their templates' `map` names are the same: the three duels share the Arena.

Drawing the difficulty before the template keeps added templates from shifting the difficulties offered. From ceiling 4 the fifth contract is the **easy slot**: its difficulty is drawn evenly from 1 to the ceiling minus 3, its highest, whatever the employer's band, and completing it gives 1 notoriety and at most 1 standing. It is drawn first, so the other contracts never take the few templates easy enough for it. Below ceiling 4 the bands reach difficulty 1 by themselves. So easy work fades to one slot and never disappears. Locked contracts aren't shown.

### Opposing factions
- **Who keeps standing as an opposing force**: a faction whose file has an `opposition` block: the Militia, the UEE, the Coalition, the Dune raiders and both HIVE strains. The HIVE broker, the Haulers and the Holdouts are never targets; their standing only decides their offers.
- **How it falls**: completing a contract against such a faction costs `opposition.standingLoss` (5) with it, failing one `opposition.failedStandingLoss` (2).
- **How it recovers**: an employer by working for it; a faction that hires no one by 1 every `opposition.recoveryDays` of the calendar while it is below 0, counted from the founding day: the raiders every 10 days (day 11, 21 and so on), the HIVE strains every 2. 57 to 67 % of the contracts offered are against a strain from ceiling 4 on, so with a slow recovery every outfit would be Hunted by both for good (Simulated, HIVE grudges).

A faction that is both employer and target has one standing: an outfit hunted by the Militia still gets its cheap work.

### Reinforcements and kill squads
A contract posted against a faction with standing -20 or lower gets extra reinforcements, and one at -40 or lower also a kill squad, from a `hostility` list in `force-recipes.json` ([14](14-opposing-forces.md)):

```jsonc
"squadPatterns": [
  { "id": "kill-squad", "slots": [ { "role": ["assault", "line"], "tier": 3 }, { "role": ["assault", "fire-support", "line"], "tier": 3 }, { "role": "scout", "optional": true } ] }
],
"hostility": [
  { "levels": ["reinforcements", "kill-squad"], "pattern": ["strike", "patrol"], "share": 0.3, "maxCopies": 2, "when": { "afterSeconds": 90 },
    "at": "sectors", "order": "assault", "notice": "Reinforcements inbound." },
  { "levels": ["kill-squad"], "pattern": "kill-squad", "share": 0.8, "maxCopies": 1, "when": { "afterSeconds": 150 },
    "at": "sectors", "order": "hunt", "notice": "Kill squad inbound." }
]
```

- **By hostility level**: the target's level is `Reputation.HostilityOf`, the `hostility` of the standing's band in `reputation.json`, and an entry is fielded at the levels it lists, so the thresholds are in one file.
- **As posted**: the level and the spawns are drawn with the contract and stored with its force (`ContractForce.Hostility`). Like the stakes, they stay as posted when the standing changes while the contract is on the board or accepted; the next board follows the new standing.
- **Fielded by the target faction** from its own catalogue, at the contract's difficulty and budget, on top of the contract's force, whichever recipe or hand-written force it is. They are drawn from a sequence of their own, so the rest of the force is what it would have been, and a spawn at both levels is the same at either. A spawn the catalogue can't fill is left out; a contract none of whose spawns can be filled has no hostility.
- **The squads** *(shipped catalogues, 500 seeds per faction and difficulty 1 to 10, every one filled)*: the human factions' reinforcements are 2 or 3 vehicles, seldom up to 6, mostly of tier 1 and 2 (a tier-3 one in 1 to 7 % of the squads at 8). Their kill squad is two vehicles and often a scout: of tier 2 up to difficulty 3 (one of them tier 1 for the Coalition at 1), of tier 3 from 5. At 4 the Militia and the raiders field two of tier 3, the UEE one, and the Coalition one in two thirds of the squads. At share 0.6 the Militia, the UEE and the Coalition field at most one tier-3 vehicle up to 6. HIVE reinforcements are 2 to 5 units on average and at most 10, of tier 1 and 2 (a tier-3 Haven unit in 1 to 4 % of the squads from 8). A HIVE kill squad is two tier-2 groups of 2 to 5 units up to difficulty 2. Haven's has one tier-3 unit at 3 and two from 4; Industrial's one, with a tier-1 unit, from 3 to 5 and two from 6. Both often bring a scout from 8.

| Threat added, mean (of the start's budget) | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Budget of the start | 70 | 90 | 110 | 130 | 150 | 170 | 190 | 210 |
| Militia, reinforcements | 17 (25 %) | 23 (25 %) | 29 (26 %) | 34 (26 %) | 41 (27 %) | 45 (26 %) | 50 (26 %) | 54 (26 %) |
| UEE, reinforcements | 16 (23 %) | 26 (29 %) | 27 (24 %) | 34 (26 %) | 41 (27 %) | 43 (25 %) | 53 (28 %) | 57 (27 %) |
| Coalition, reinforcements | 18 (25 %) | 22 (24 %) | 26 (23 %) | 29 (23 %) | 33 (22 %) | 43 (26 %) | 50 (26 %) | 54 (26 %) |
| Raiders, reinforcements | 17 (24 %) | 22 (25 %) | 29 (27 %) | 35 (27 %) | 39 (26 %) | 44 (26 %) | 46 (24 %) | 48 (23 %) |
| HIVE Haven, reinforcements | 18 (26 %) | 18 (20 %) | 18 (17 %) | 36 (28 %) | 39 (26 %) | 42 (25 %) | 42 (22 %) | 50 (24 %) |
| HIVE Industrial, reinforcements | 18 (25 %) | 22 (24 %) | 24 (22 %) | 31 (24 %) | 35 (23 %) | 40 (24 %) | 44 (23 %) | 47 (22 %) |
| Militia, kill squad | 52 (75 %) | 60 (67 %) | 66 (60 %) | 104 (80 %) | 113 (76 %) | 125 (73 %) | 126 (66 %) | 127 (61 %) |
| UEE, kill squad | 54 (77 %) | 66 (73 %) | 72 (65 %) | 86 (66 %) | 116 (78 %) | 126 (74 %) | 127 (67 %) | 133 (63 %) |
| Coalition, kill squad | 45 (65 %) | 70 (78 %) | 82 (75 %) | 93 (71 %) | 114 (76 %) | 114 (67 %) | 138 (73 %) | 153 (73 %) |
| Raiders, kill squad | 50 (71 %) | 57 (63 %) | 60 (54 %) | 100 (77 %) | 109 (73 %) | 110 (65 %) | 110 (58 %) | 110 (53 %) |
| HIVE Haven, kill squad | 54 (77 %) | 54 (60 %) | 83 (75 %) | 102 (78 %) | 102 (68 %) | 119 (70 %) | 138 (73 %) | 156 (74 %) |
| HIVE Industrial, kill squad | 49 (70 %) | 63 (70 %) | 73 (67 %) | 73 (56 %) | 73 (49 %) | 126 (74 %) | 143 (75 %) | 159 (76 %) |

- **Not the boss pattern.** A kill squad is for every faction from difficulty 1; the Coalition and the raiders have no boss, and the human bosses come in at difficulty 8 (D57). Its slots name tier 3, so it never holds a boss, whose price would leave the rest of the squad cheaper at 8 than at 7. A garrison's own heavy and boss drops are rolled as ever, on top.
- **Entry.** By the ground, at a sector point at least 175 units from the player's unit, after a time rather than on an objective, so neither lands with the heavy and boss drops of a completed objective. `assault` steers to the protect sites of a defence and hunts elsewhere.
- **Effects of existing rules.** They aren't elimination targets (D36); they keep the force finite, but the area isn't safe until both have come, so the escape menu's Exit doesn't complete a contract before then; the living-unit cap holds them back; their kills count and their wrecks are salvage. Pay doesn't change.
- **Duels** (the `duel` type and `startUnits` recipes) never get either (D50), nor does a contract without a force.

### Market access
At 40 or higher a faction's market stock opens to the outfit. Reputation answers one query, `Reputation.HasMarketAccess(factionId)`. The market's gating is [09](09-market.md)'s: stock that belongs to a faction is listed when the query holds, at the one place in Core that decides what is listed. Nothing in this plan builds stock.

## Simulated
*(The draw above on the shipped templates; a flat 85 % success at every difficulty; contracts picked at random unless said; half a bonus objective's pay per completed contract, upkeep and repairs left out; 1200 outfits for the table, the ceilings, the new outfit's pay and the share at -20, 300 or 600 for the rest, 5000 boards for a share of a board. Not playtest data.)*

| Contracts settled | 0 | 5 | 10 | 20 | 40 | 80 |
|---|---|---|---|---|---|---|
| Notoriety | 0 | 12 | 22 | 40 | 76 | 99 |
| Mean difficulty offered | 1.5 | 2.5 | 3.0 | 4.0 | 5.6 | 6.5 |
| Offers at difficulty 6+ | 0 % | 0 % | 0 % | 14 % | 62 % | 80 % |
| Easiest offer on the board | 1.0 | 1.1 | 1.2 | 1.7 | 2.5 | 3.0 |

- **Ceilings** 3 / 4 / 5 / 6 / 7 / 8 after 2 / 5 / 12 / 22 / 33 / 45 contracts (median).
- **New outfit.** A first board is 1.5 on average (5.0 without the ramp). Ten contracts earn 73,000 Scrip (122,000 without), 108,000 when the best paid is always taken. Duels are 18 % of a first board: nine templates reach difficulty 1, one of them a duel, and another eleven reach 2, one of them a duel.
- **Established.** Every board keeps one easy contract; from notoriety 90, succeeding 40 % of the time brings the ceiling from 8 to 7.4 after 5 contracts, 6.4 after 20 and 4.8 after 40.
- **Specialist.** Taking one employer's contracts first: the Militia 16 / 30 / 48 after 10 / 20 / 40 contracts, the Coalition 14 / 25 / 44, the Haulers 9 / 18 / 35. Favoured comes after about 26 contracts for the Militia, 31 for the Coalition and 46 for the Haulers. The Militia specialist is at -19 with the Coalition and -17 with the raiders after 40 contracts, -33 and -25 after 80, the Coalition specialist at -26 with the Militia and -33 with the UEE after 40; someone who goes after the raiders is at -20 after 7 contracts and -40 after 14. An outfit that picks at random is at -20 or lower with a human faction in 47 % of the runs after 40.
- **Hostility on the board.** An outfit that picks at random finds reinforcements or a kill squad on 0.7 / 3.6 / 8.6 % of the contracts offered after 10 / 20 / 40 (a kill squad on 0 / 0 / 0.4 %), and on 14 % after 80 (3 %); 3 / 13 / 29 / 48 % of its boards hold one. HIVE sends those of 0.2 / 1.2 / 3.5 / 4.2 % of the contracts. For the Militia specialist it is 16 % of the offers and 18 % of the contracts taken after 40. Someone who goes after the raiders has it on 14 % of the offers and 51 % of the contracts taken after 10 *(1200 outfits for the random picker, 600 for the others)*.
- **HIVE grudges.** With the random picker a strain is Cold or worse in 33 / 45 / 50 / 49 % of the runs after 10 / 20 / 40 / 80, Hostile in at most 7 % and almost never Hunted. An outfit that takes a HIVE contract whenever one is offered is at -20 with a strain after about 20 and finds a HIVE squad on 4 / 19 / 39 / 49 % of the offers (a kill squad on 0 / 0.7 / 9.6 / 27 %); one that only goes after HIVE Industrial is at -20 with it after 8 contracts and at -40 after 17. The days are the contracts' own (about 3.5 each); a day spent waiting after every contract cuts the HIVE-first outfit's share to 5 / 11 / 15 % after 20 / 40 / 80. From -50 a strain leaves Hunted after 22 days and Hostile after 62. Recovery every 10 days would have the random picker at about -40 with both strains after 40 contracts, and recovery every 3 days would put a HIVE squad on 24 % of its offers after 40 and 41 % after 80 *(1200 outfits; 600 for the HIVE-first and one strain, 300 with waiting and other recoveries)*.
- **Failing.** At 70 % the ceiling is 4.2 after 20 contracts and 5.1 after 40. At 50 % notoriety settles around 9 (ceiling 3) and stays there, the employers that are also targets turn Hostile (the Coalition -32, the UEE -27 after 80), the raiders are at -41 and the HIVE broker Cold (-10). Reinforcements or a kill squad are then on 18 % of the offers after 40 and 35 % after 80 (10 and 24 % if failing cost nothing with the target). At 40 % for one employer the ceiling stays at 2 or 3. An employer at -30 worked for at 85 % is Neutral or better after about 16 contracts (the Militia), 19 (the Coalition) or 41 (the UEE).
- **An employer's offers** at ceiling 5 (Militia, mean difficulty and pay): Hunted 3.0, 4,300; Hostile 3.3, 6,900; Cold 3.9, 10,300; Neutral 4.3, 11,000; Trusted 4.7, 11,800; Favoured 4.8, 12,100.

Pace assumes that success doesn't fall with difficulty. With success of 95 / 85 / 68 / 45 % one below, at, one above and two above a strength of 2.5 + 0.1 per contract, and 20 % further above, ceiling 8 comes after 49 contracts instead of 45 *(median, 1200 outfits)*.

## UI
[11](11-ui.md) names the widgets. Words and bars only, no explaining text.

- **Contract row** (region popup): "D4" before the type on the second line, coloured by the difficulty itself on a dark chip: 1 and 2 green, 3 and 4 the text colour, 5 and 6 orange, 7 and up red. A contract with hostility, as posted, ends with "Reinforced" (orange) or "Kill squad" (red) on a chip of its own.
- **Contract details**: Difficulty as on the row; Target takes its band's word ("Planetary Militia, Hostile") where the target keeps standing; Standing is the employer's word with the number ("Trusted, +32"), since the panel itself only shows while its row is hovered or selected; At Stake is "+3 / -2"; Notoriety is "+4 / -3"; Opposition is the change in standing with the target ("-5"), shown where it keeps standing.
- **Overview** (Hub): the right third is headed Reputation. First a Notoriety bar, 0 to 100, with ticks at the ceilings and the current ceiling ("D5") at its end. Then a line per faction with a standing: name, band word in its colour, and a bar from -50 to 50 filled from its centre. Hovering a bar shows the exact number in a hover card (for notoriety also the next ceiling, "D6 at 45"). Every employer and every faction with `opposition` is listed, Neutral ones too.
- **Band colours:** Hunted and Hostile red, Cold orange, Neutral the text colour, Friendly and up green (`StandingRules.ToneAt`: by the side of the band of 0, red where the band is hostile).
- **Mission end debrief and settled contracts:** the changes, "Standing +3", "Notoriety +4" and, against a faction that keeps standing, its name and "-5".
- **Mission HUD:** the spawns' notices, nothing more.

## Implementation
- **Core** (`Reputations/`): `ReputationFile` parses `Content/reputation.json` (the notoriety's maximum, ceilings and stakes; the standing's cap, market access and bands, each with its offers, pay factor and hostility; the easy slot) into `ReputationRules`, with the factions, whose files hold `employment` and `opposition`. `Reputation` holds notoriety, standings and the day up to which standing has recovered, and answers `Ceiling`, `BandWith(faction)`, `HostilityOf(faction)` (none for a faction without `opposition`) and `HasMarketAccess(faction)`, for any faction. `ContractBook` owns it. `StakesOf(contract, easy)` gives a contract's stakes (`ContractStakes`: standing, notoriety and the target's standing, each for completion and failure), which a contract is generated with and keeps, so a later change of notoriety doesn't move them; a contract above the ceiling has the stakes of one at it. `Settle` applies them and returns what actually changed, which the record keeps (`Preview` gives the same without changing it); `Recover(today)` is the calendar's part, the same however often it is called. The book's `ClearBoard` makes way for a new board.
- **Hostility**: `ForceRecipeFile` parses the `hostility` list (`HostilitySpawn`), `ForceGenerator.HostilitySpawns` fills a level's spawns from a catalogue, and `ContractGenerator` adds them to the force of a contract it generates with a reputation, boards and `merc contract template` alike. `Contract.Hostility` is the level the contract was posted with.
- **Saved** in `Contracts.json` (schema 7) and the debrief in `Company.json` (schema 16).
- **Generator** (`ContractGenerator`): `GenerateBoard` takes the reputation; the same seed and reputation give the same board. `merc contract template` and contracts generated for testing (`Generate`) take any difficulty of their template, with the pay and stakes of the reputation when given one.
- **Plugin**: `ContractRules` reads the file (without it contracts are unavailable), `OutfitContracts` calls the recovery when the outfit's contracts are used ([05](05-contracts.md), Settlement), and the contract rows, details, Overview and mission end debrief show the reputation ([11](11-ui.md)).
- **Debug:** `merc reputation` lists notoriety, ceiling and, per faction, whether it is an employer and an opposition, its standing, band, hostility and market access; `merc reputation notoriety <n>` and `merc reputation standing <faction> <n>` set them and post a new board. `merc contract list` shows each contract's stakes and hostility (the log of a posted board too), `force attach` and `force detach` replace the force, its hostility spawns included, and `merc contract report` each settled one's changes.

## Verification
Core: file checks; the ceiling and the notoriety change per difficulty, ending and easy slot; clamping and what the record keeps; bands at their edges; the draw (never above the ceiling, the easy slot from ceiling 4, no template or map twice, at most two of a type, each limit given up only when nothing else is left, never a short board, every employer at every ceiling it can serve, on many seeds and reputations); pay factors; target loss and recovery; hostility per threshold and recipe, none on duels, base force unchanged; the catalogue of every opposition fills both spawns at every difficulty; a schema 7 round trip. In game: a board at notoriety 0 and at 90; a Hostile and a Hunted target's contract fields its squads with their notices; the row, details, Overview and debrief.

## Later
Negotiation (pay against salvage share), rivalries (working for one faction lowering another's standing without a contract against it), difficulties 9 and 10.
