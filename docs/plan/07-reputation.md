# 07 — Reputation & employers

**Size:** S code, M design · **Phase:** P1 (flat employer standing) → P2 (tiers, minor factions)

## Game facts
- No factions in code. The opposition is classified per mission by `EnemyTypeData` and `MissionHIVEType` ("HIVE type").
- Asset strings show a "Militia" (HQ, outposts, transports) and many machine enemy types (Technical, TukTuk, Marauder, Tyrant, Uhlan, Constable, SnapMite, Carrier, Cruiser…). Read mission descriptions and localization tables before inventing employers (Q2).

## Design
- 3–5 mod-defined employers, each mostly posting contracts against certain enemy types and regions.
- Rep per employer, with tiers. Effects: available difficulty, pay multiplier, negotiation range (pay vs salvage share), market discounts and access.
- An overall company standing gates high-tier contracts.
- Failing or abandoning a contract costs rep. Rivalries are optional and later.
- Keep the terminology distinct from BattleTech/MechWarrior (D3).

## Implementation
Pure Core (`Reputation`, tier tables, effect queries). The plugin only shows it.
