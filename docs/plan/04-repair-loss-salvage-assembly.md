# 04 — Repair, unit loss, salvage-built chassis

**Size:** M · **Phase:** P1

## Rules (D9, D29, D30, D31)
- **Repair:** one job per unit restores every damaged weapon section and the hull. A destroyed section costs the full section rate and takes the most days; a damaged section costs its share of structure lost and takes a day; lost armor costs its share and takes no time; the hull costs its share of condition lost and takes that share of the hull days, at least one. Rates are `repair` in `economy.json` (placeholders). The unit is repaired from the start; the job holds it on the timeline until done, so it can't deploy, be refitted or sold. A repair is refused while the unit is in work, with nothing to repair, when the funds don't cover it, or when the engineering bay is full (a repair of armor only takes no time and no bay).
- **Hull:** each deployed unit that came back takes the pooled health it had left as its condition ([03](03-component-damage.md)), so the hull line of its repair quote reflects the mission's damage.
- **Totaled:** the main unit when it was destroyed in the mission (`MissionOutcome.MainUnitDestroyed`, set on `PlayerHealthManager.OnPlayerDeath` whatever the ending, so also on the way out after the objectives are done, when pay and ending stay `Completed`) or when the mission ended `UnitLost`, and each destroyed lancemate. It is recovered as a wreck by `losses.recoveryChance` (`completed` or `failed` contract), at `losses.wreckCondition`, else lost. Each fitted item rolls `losses.itemSurvival`: a wreck keeps survivors fitted, a lost unit's survivors go to stock. A lost selected unit hands the selection to the first unit that can deploy. Losing every unit doesn't end the outfit (D30).
- **Destroyed sections (D29):** every other unit rolls each item recorded on a destroyed section (`SectionCondition.Items`) against `losses.sectionItemSurvival`; failures leave its loadout from the mount they were on (`SectionCondition.Mounts`; a record without mounts falls back to the first fit of the item). The rolled items are cleared; the section stays destroyed until repaired.
- **Wrecks:** a recovered wreck and a unit assembled from pieces are `Wrecked`: they can't deploy, as main unit or lancemate, until repaired. The repair includes the hull from their low condition.
- **Chassis pieces:** come from salvage picks and contract rewards ([08](08-salvage.md)). `salvage.piecesPerChassis` (or the chassis's own number in `salvage.chassisPieces`) assemble a **stripped** unit as soon as they are in stock: named after the chassis, nothing fitted, a wreck at `salvage.strippedCondition`, so it needs a repair and fitting from stock before deployment.

Rolls are seeded from the contract id (`SeededRandom.From`), and a debrief resolves once per contract; every roll is made before the company changes. Items on destroyed sections that no debrief rolled (a contract settled by the crash reconciliation) roll when the unit is repaired (`Debriefing.RollItemsAtRisk`); `Company.Repair` refuses while they are at risk (`RepairRefusal.ItemsAtRisk`). A debrief closes without picks even when `debrief.json` failed to load.

## Core
- `Debriefs/Debriefing.Resolve(company, record, outcome, rules, chassisName)` / `Close(company, picks, salvageRules, chassisName)`; `DebriefRules` = `LossRules` + `SalvageRules` + `LootTables`, parsed by `DebriefFile` from `debrief.json`.
- `Debrief` record on `Company.Debrief`: contract, ending, pay, standing change, `UnitFate`s (`Returned`/`Recovered`/`Lost` with items lost and kept), kills, rewards, salvage pool, picks, claimed indexes, assembled units, closed.
- `RepairQuote.For(unit, RepairRates)` (a `RepairLine` per section and the hull), `Company.Repair(unitId, rates, bay)` → `RepairOutcome`, `RepairJob(UnitId, Start, Completes, Parts)` on the `Timeline`, `LedgerEntryKind.Repair`.
- `UnitInstance.Wrecked`, `Company.ChassisPieces` (a `Stock` by chassis id), `UnitLoadout.Without(item)`, `LancemateRefusal.Wrecked`.
- `Company.json` version 7 adds `Wrecked` per unit, `ChassisPieces`, `Repair` jobs with their `Parts`, and `Debrief`; version 6 reads with none of them.

## Plugin
- `OutfitContracts.Settle(report, outcome)` resolves the debrief (`OutfitDebrief.Resolve`) before the contract's ledger entry and days, so units lost don't count toward upkeep charged on the way; lost lancemates leave the squad. A contract applied by the crash reconciliation has no debrief.
- A contract can't be accepted while the debrief is open, nor a mission launched with no unit or a wrecked selected unit (`UnitBay.DeployRefusal`). Replays return to base, so the debrief always follows the one mission exit.
- Hub: the Debrief page (selected once per outfit and open debrief on returning to the main game menu) shows pay and standing, each deployed unit's fate, items lost and kept, damage with a repair button, enemies destroyed, the contract reward and the salvage pool with pick buttons up to the share and "Claim … and close debrief". The Unit Bay shows wrecks, repair quotes with a repair button and chassis pieces; the Timeline lists repair completions. The ended-outfit window lists the last ledger entries under how the outfit ended.
- Commands: `merc debrief [close [<pick>...]]`, `merc repair <unit-id>`, `merc-mission kill [<count>]`.

## Verification
Core tests: repair quote, cost, job and refusals; loss, recovery and section-item rolls; salvage picks by share and only on completion; assembly; idempotent resolve; `Company.json` v7 round trip and v6 read. In game: contract with lancemate → `merc-mission kill` → `merc contract complete` → exit → the Hub tab opens on its Debrief page; `merc-mission die` for a totaled main unit; repair → Timeline → wait → unit ready.
