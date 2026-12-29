# Encounters

Every `*.json` file in this folder is read. An encounter is a short text and two or three choices that comes up while days pass. One with a problem is left out and the others stay; the BepInEx log names the file, the line and the encounter. A file that isn't valid JSON leaves out all of its own. How often one comes up is `encounters` in `../world.json`.

```jsonc
{
  "schemaVersion": 1,
  "flags": { "helped-haulers": "The outfit helped a hauler convoy", "seen-leaving": { "text": "It was seen leaving in a hurry", "days": 20 } },
  "encounters": [
    {
      "id": "raider-toll", "title": "Road Block", "with": "raiders",
      "at": ["travel", "arrival", "waiting"], "weight": 3,
      "when": { "biome": "desert", "water": "no" },
      "text": [ "Two armed cars are parked across the road." ],
      "choices": [
        { "text": "Drive through them", "outcomes": [
          { "weight": 3, "text": "The cars fold up under the front legs.", "effects": [ { "kind": "standing", "faction": "raiders", "change": -3 } ] },
          { "weight": 2, "text": "There were rockets up on the rocks.", "effects": [ { "kind": "damage", "hull": 0.15 } ] } ] },
        { "text": "Take the long way round", "outcomes": [ { "text": "It adds a day.", "effects": [ { "kind": "days", "days": 1 } ] } ] }
      ]
    }
  ]
}
```

- **`title`** is a label, with capitals as in `../contracts/_format.md`. **`with`** is a faction's id, optional.
- **`at`**: on the road (`travel`), on the day the outfit gets to a contract (`arrival`), or while it waits (`waiting`). One or a list.
- **`weight`** (1 if left out) is how often it is picked beside the others that fit; an outcome's is its chance beside the others of its choice.
- **`text`** is a list of lines, each a text or an object with `when` and `text`. Of those that fit, the ones with the most conditions are used. One needs no `when` and no placeholder but `{sector}`.
- **Placeholders:** `{sector}` anywhere. The names have no article, so "in the {sector} area" fits all of them. A line of `text` can also use those of briefings; without an accepted contract it is left out then.

## Conditions

`when` can stand on an encounter, a line of its text and a choice. All it lists must hold. At least one choice has none; a choice whose conditions don't hold isn't shown.

| Condition | Value |
|---|---|
| `sector`, `biome`, `holder` | ids as in `../world.json`, one or a list of which one must match |
| `contested`, `home`, `damaged` | `yes` or `no`: the sector is attacked, is a home, a unit that can deploy is below full hull |
| `water` | `yes` or `no`: the outfit is on a leg over water (`"water": true` in `../world.json`). On the shore at either end it isn't, nor while it waits or on the day it arrives |
| `employer`, `target`, `type`, `difficulty` | of the accepted contract; none of them holds without one |
| `day`, `scrip`, `ceiling`, `difficulty` | `{ "min": n, "max": n }`, either one optional |
| `standing` | such a range for each faction: `{ "haulers": { "min": -19 } }` |
| `flags`, `notFlags` | a flag or a list: all of them set, none of them set |

## Effects

| `kind` | Fields | What it does |
|---|---|---|
| `days` | `days` 1 or 2 | the trip takes that much longer; off the road they pass at once. The encounter doesn't come up while an upkeep the outfit can't pay falls due within them |
| `scrip` | `amount` up to 2,000 either way | funds never go below 0 by it, so a choice to pay asks for `scrip` |
| `standing` | `faction`, `change` up to 10 either way | |
| `repair` | `hull` up to 0.5 | hull for the unit with the least, of those that can deploy |
| `damage` | `hull` up to 0.5 | hull off a random unit that can deploy, never below 40% |
| `stock` | `item` or `piece` (a chassis), `count` 1 to 5 | |
| `offer` | `employer`, optional | one more offer, within a day; on the next board while a contract is accepted |
| `front` | `for`: `holder` or `attacker` | one segment in this sector; needs `contested: yes` on the encounter or the choice |
| `flag` | `set` or `clear` | |

An outcome has one effect of a kind, but for standing with different factions, different items and different flags.

A flag is declared with a sentence that says what the outfit did; with `days` it is forgotten after that many. It counts in every file of the folder.

## Writing them

The rules for briefings in `../contracts/_format.md` count here as well, and these:

- Nobody has a name, and no choice is about one particular person. Flags stay general: helped the haulers, crossed the raiders.
- A choice says what the outfit does, in at most 40 letters. It never says what it gets, though its wording may hint at a risk.
- A text has at most 45 words. An outcome is one or two sentences that say what happened; the list below it has the numbers.
- What an outcome says is true whatever the outfit has: a damaged unit may not be there, so the text speaks of the walker.
- An encounter is worth about nothing, and at most about 2,000 Scrip or two days either way: the mean of what the four outfits below get, each picking the choice that suits it, over its outcomes. `EncounterBalanceTests` works it out: a day is 1,000 Scrip, a full hull 9,000, a point of standing 200, an offer 500, a segment of a front 300, and an item what the market pays for it (one it doesn't list needs its price there).
- No choice is the best one for every outfit: one short of Scrip, one with damaged units, one in a hurry and one that looks after its standing don't all pick the same.
- On a leg over water the outfit is still in the sector it left. A `travel` encounter that needs land (a road, a settlement, a hill) has `water: no`, one that needs the sea `water: yes`, and one on board neither.
- It is an event on the road and not a story. A follow-up reads a flag and works for somebody who forgot the first one.
