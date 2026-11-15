# 09 — Markets

**Size:** S logic, M UI · **Phase:** P1 (one market) → P2 (regional markets)

## Game facts
- Items have no price. Usable signals: vanilla `ResearchNoteData.ResourceCost` (the research cost of the note that unlocks an item), `VehicleDto` cost fields for JSON vehicles, and stats (size, weight, slot cost, HP/armor/shield, mounts).
- Research and resources are disabled in merc mode (D4), but their *data* is still a useful one-off input for generating a price table.

## Design
- **Price table** generated once from research costs plus stats, then hand-tuned; shipped as data with overrides.
- **Regional markets** (strategic-map regions) with different stock profiles; refresh weekly on the calendar.
- Units (chassis, possibly stripped), weapons, modules, support strikes and salvage pieces are all tradeable.
- Sell price is a fraction of base, adjusted for condition. Reputation gives discounts and access to restricted stock.

## Implementation
Core: `Market`, `PriceTable`, `Quote`. UI: reuse the vanilla item card and stat panel (seen in the Engineering tab: name, description, type/size, properties, damage table) for item details.
