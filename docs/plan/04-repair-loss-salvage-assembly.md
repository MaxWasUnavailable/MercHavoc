# 04 — Repair, unit loss, salvage-built chassis

**Size:** M · **Phase:** P1

## Rules (D9)
- **Repair:** per section. Structure costs funds plus days; armor is cheap and fast; destroyed sections cost the most and take the longest. Units in repair can't deploy. Repairs tick on the calendar ([01](01-merc-mode-company-saves.md)).
- **Totaled** (core destroyed): permadeath by default. A **small recovery chance** (modified by contract outcome, e.g. only if the contract succeeded or the field was held) returns the unit heavily damaged. Mounted items roll individually for survival.
- **Salvage pieces:** come from salvage and contract rewards. Collecting N (default 3, per chassis class) pieces of a chassis assembles a **stripped** instance: no weapons or modules, sections at low structure, so it needs repair time before deployment and has to be fitted from stock.

## Core
`RepairJob { UnitId, Start, Completes, Sections, Cost }`, a `ScheduledJob` on the company's `Timeline` ([01](01-merc-mode-company-saves.md)), `LossResolver` (seeded RNG: recovery roll, item survival), `ChassisAssembly` (pieces → stripped instance).

## Verification
Core tests for cost/time formulas, loss rolls (seeded) and assembly thresholds. In-game: `damage` → `finish-mission` → hub shows the repair job → `advance-days` → unit `Ready`.
