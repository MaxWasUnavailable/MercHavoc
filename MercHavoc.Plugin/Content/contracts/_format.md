# Contract templates

Every `*.json` file in this folder is read, in file-name order, and a template can be in any of them: the files group the templates by mission type. Each template id is used once across all files. A new contract is a copy of a template's block with an id of its own.

A template with a problem is left out and the others are offered; the BepInEx log names the file, the line its block starts on and the template. A file that isn't valid JSON leaves out all its templates, and an id used twice the later one. A field given twice in a block has its last value, and numbers aren't quoted.

Board size, pay and enemy scaling are in `../contracts.json`, the general briefing lines in `../briefings.json`, shared word lists in `../words.json`, and the changes some contracts have on top of their template in `../twists.json`.

## Texts

Briefing lines, objective labels and notices are written alike. Braces only enclose placeholders and forms.

`name`, `map`, `label`, `deliverLabel` and `prompt` are labels: every word has a capital but the small ones (a, an, and, at, by, for, from, in, of, on, or, per, the, to, with), as in "Hold the Yard" or "Get Out". A word of the `vars` is written as a sentence needs it and gets its capitals in a label. Briefing lines and notices are sentences.

| Text | Placeholders |
|---|---|
| `briefing` lines, `../briefings.json` | all below; a template's lines also its `vars` |
| objective `label`, `deliverLabel`, `prompt` and `notice` | all but `{objective}` `{timeLimit}` `{bonus}`, and the `vars` |
| `notice` (`../forces.json`, `../force-recipes.json`) | all but `{objective}` `{timeLimit}` `{bonus}`, no `vars` |
| `name` | none |

- **Placeholders:** `{contract}` `{employer}` `{employer.short}` `{target}` `{target.short}` `{map}` `{region}` `{objective}` `{difficulty}` `{days}` `{pay}` `{bonus}` `{salvage}` `{timeLimit}`. `{objective}` is a list of the required objectives' labels ("Destroy Radar, Destroy SAM"; with stages "Destroy Radar, then Get Out"). A contract can lack `{timeLimit}` (minutes) and `{bonus}`; a line that uses one is left out then.
- **Short names:** `{employer.short}` and `{target.short}` are the way people say the name ("the Militia", "HIVE"), capitalised at the start of a sentence; both HIVE strains are "HIVE", and `{target}` tells them apart ("HIVE Haven").
- **Forms:** faction names can be plural ("Dune Raiders", `plural` in the faction file). A verb or pronoun agreeing with one is `{target:has|have}` or `{employer:its|their}`, singular before the bar and plural after it; a possessive is `{target.short}{target:'s|'}`. A form holds no placeholders.
- **Map names** take the article they would have in speech, written in the line: "at the {map}" for Mill, Arena or Depot, "at {map}" for Small Town or Canyon Checkpoint, and "in the {map} area" in the general lines, which fit any map.

### `briefing`

A contract's briefing is one of its template's lines and nothing else. The lines of `../briefings.json` are for templates without any.

```jsonc
"briefing": [
  "Every truck on this road fills up at the {map}, and {target.short} {target:has|have} come to burn the tanks. Keep them standing.",
  { "when": { "targetKind": "raiders" }, "text": "{target} moved into {map} a month ago and have been eating everyone's food since. {employer.short} {employer:wants|want} them gone." }
]
```

- `when` limits a line to contracts that match every condition it lists: a text, or a list of texts of which one must match. `difficulty` is `{ "min": n, "max": n }`, either one optional.
- **Conditions:** `template`, `type` (the mission type), `employer`, `employerKind`, `target`, `targetKind`, `region` (the name of the map's sector, `world.json`), `map`, `objective` (a main objective's label, without placeholders), `difficulty`.
- Of the lines that match, the ones with the most conditions are used, one picked per contract.
- At least one line has no `when`, `{timeLimit}` or `{bonus}`. It shows only on contracts that no line with a `when` matches, so there has to be such a contract.
- Every contract of the shipped templates has at least two lines to pick from, for any employer, target and difficulty it can have. A line with a `when` hides those with fewer conditions, so conditioned lines come in twos as well.

Writing them:

- One to three plain sentences, at most 45 words, that say who wants what and why, the way a person would tell it. Name the map.
- Character comes from a concrete detail: a month of eaten food, crews who had to walk home, nineteen holes in a Tortoise. It doesn't come from a clever last line.
- Leave out closing quips and aphorisms, "X, not Y" and "nobody asks you to" turns, clipped fragments ("Make some."), pairs of short balanced sentences, jokes about pay or paperwork, and objects that act like people.
- Vary the openings, the sentence shapes and the last sentence from one template to the next; read a new line beside its neighbours in the file.
- After a sentence that names a faction, say who is meant in place of "they" or "them" wherever it could be the other side: "the walkers will follow you", since "they'll follow you" could be the enemy.
- Everything in it is true of every contract that can show it. A contract takes only 2 or 3 of a template's objectives, so a line that names one of several is limited with `when.objective` or speaks of the place.
- The contract details list the objectives, time, pay and difficulty beside the briefing. Repeat one only where the sentence needs it.
- A tip belongs in it only if it changes how the contract is played: an escort moves only while the player's unit is close, a convoy vehicle that gets across is gone, a scan takes a stop or only a close pass.

### `vars`

Placeholders of the template's own (optional). Names are letters and digits. Each is a word, a list of words or a list of `../words.json`. A contract picks one word for each and keeps it, so `{goods}` reads the same in its briefing and its objectives. A word holds no braces and doesn't start with `@`.

```jsonc
"vars": { "goods": ["fuel drums", "shell crates"], "clerk": "@clerks" }
```

## Mission and objectives

The template's `map`, or its `layout`, needs a place in a sector of `../world.json`; without one the template is left out.

- `layout` (optional) is the id of a hand-made map (`../maps/_format.md`), in place of `map`. The mission must be one of its shell's scene, and the mission's own objectives among the layout's `targets`.
- `mission` is the asset name of one of the game's missions, and `objectives` lists its objectives by asset name, as `merc contract missions` lists them. `required` marks the mission's Main objectives; the others are bonus objectives. Each contract takes 2 or 3 of the listed objectives (fewer when fewer are listed), at least one of them required; with stages, all of them. A required one of the mission with many targets can ask for a part of them (A share, below).
- An objective with a `kind` is one the game mode adds to the mission, with an id of its own and a `label` for the HUD. Every contract of the template includes it, so a template's objectives with a kind, plus a required objective of the mission when none of them is required, can't be more than 3 (6 objectives in all with stages).

| Kind | Fields |
|---|---|
| `survive` | `seconds` to hold out once it is active |
| `reach` | `place` and `radius` (default 30); optional `seconds` to stay inside in all, and `clear` (true: they stand still while an enemy is inside) |
| `destroy` | optional `tag`: it counts the units of the contract's force whose spawns have that tag in `../forces.json` or `../force-recipes.json` (without one, the force's targets), completes once every one fielded is destroyed, and fails once one escapes (a convoy unit at its route's end). Every force the template can field needs such units: a `forces` entry for each target faction, else the `recipe` (without both, every default recipe of the type), in a spawn that isn't `optional`, has no `chance` and no `minDifficulty` above the template's lowest. With a tag, optional `need` and `reveal` (Marked units) |
| `recover` | the cargo's `place` (`label` is also the pick-up prompt), a `deliverTo` place (default `nearExtraction`), a `radius` around it (default 30) and a `deliverLabel`, the HUD name once the cargo is picked up |
| `protect` | `sites` (1 to 4 depots, placed by `place`, `health` each), `structures` (a mission objective id) or `unit` (an escort, below), `lose` (`any`, `all` or a number; not with `unit`), `until` (seconds, or `cleared`), which a required one needs, and optional `turrets`, `artillery` and `guns` |
| `work` | `place`, `sites` (1 to 4 spots, default 1), `seconds` to stay at each once its prompt is used (default 0; leaving starts it over), `prompt` (default the `label`) and `find` (true, with 2 sites or more: one of them, not known beforehand, completes it) |
| `spare` | `tag` and `lose` (default 1); only as a bonus: it fails once `lose` units with the tag are destroyed, and completes with the mission |
| `escort` | `variant` (a unit variant), `count` (1 to 4, default 1) and `to` (`nearExtraction`, the default, or `site`): that many units of the variant, without their weapons (mounted turrets stay), follow the main unit and are home within 45 of the place; `need` (default all) home completes it, and it fails once too few are left. `stranded` (the id of a required `work` objective of its stage, at another place than the destination) fields the units beside that objective's first spot instead, holding there and taking no orders until it is done, and `hull` (above 0, at most 1) is the share of full health they start with. `column` (`true`) has them drive the map's escort path as a column instead, from its end nearer the drop to the other, where they are home within 45, while the main unit is within 60 of one of them; it takes no `to` or `stranded`, and only maps whose escort path wheeled units drive cleanly suit it. `byDifficulty` lists what the units are at some difficulties instead: each a `difficulty` (`{ "min", "max" }` within 1 to 10, either bound optional) with a `variant` in place of the objective's, `weapons` (`true`: they keep the variant's weapons) or both; the ranges must not overlap, and the one holding the contract's difficulty applies. Armed units fire at what they see but never engage on order, and hold their fire while stranded. Or `of`, the id of an escort objective of its stage with a `variant`, to count that one's units with a `need` of its own: a bonus for all of them. Only in stage 1 |
| `rest` | `of`, the id of an objective of the mission with a `count` and `need`, of its stage: its targets beyond the `need`, each of which pays; only as a bonus (A share, below) |
| `allies` | none; only as a bonus, in a template with `allies` (Allies, below) |

- `within` (reach, destroy, recover, work and escort): seconds after the objective activates until it fails, counted down on the HUD, more than its own `seconds` (for `work`, at all its `sites`). A required one that fails fails the mission, a bonus one only itself.
- Places: `sectors`, `sector:<name>`, `waveArea`, `nearObjective:<id>` (of a protect objective, the sites left of it), `nearExtraction`, `site`, `points`, `point:<name>` (Points, below).
- `turrets`: the game's drop-pod turrets placed around the sites at the start, a number or `{ "min", "max" }` from difficulty 1 to 10 for a 300 s hold, scaled by the hold's length. `artillery` (0 to 4, counted as turrets): HIVE artillery pieces on the player's side placed beyond the turrets.
- `guns` (1 to 6 points): copies of the map's Pylon-PL turrets that stand cold from the start, ignored by both sides, and switch on with the objective, on the player's side. They stand exactly there, so keep them off walls and off the escort's way, which doesn't lead round them, and only on a map where one of the missions has such a turret.

### A share

```jsonc
{ "id": "Obj_Collection_CollectMaterials", "label": "Collect Materials", "required": true, "count": 8, "need": 5 },
{ "id": "rest", "kind": "rest", "label": "Collect More Materials", "required": false, "of": "Obj_Collection_CollectMaterials" }
```

- `count` and `need` on a required collect or destroy objective of the mission: `need` of its `count` targets complete it, and it fails once too few are left. `count` is the number the mission has, checked against the `targets` of a hand-made map; elsewhere a wrong one is logged in the mission.
- The `rest` objective counts the others. It comes with the one it names and isn't one of the 2 or 3 a contract takes. A template has one `rest`, and an objective with a `need` has to have it.
- The contract then pays `pay.shareFactor` of its pay for the `need`, and `pay.restFactor` of it spread evenly over the others (`../contracts.json`).
- It suits long tours: about 60% as the `need`, where that saves a quarter of the way or more.
- The contract lists "Collect Materials (5 of 8)" and "Collect More Materials ×3". A `rest` label of up to 22 letters stays on one line of the HUD. Briefings don't ask for all of them.

### Site and escorts

```jsonc
"site": { "x": 313, "y": 287 },
"objectives": [
  { "id": "Obj_Crossing-Escort_Main_Escort", "label": "Escort Tortoise", "required": true, "escortTo": "site" },
  { "id": "hold", "kind": "protect", "unit": "Obj_Crossing-Escort_Main_Escort", "guns": [{ "x": 267, "y": 330 }, { "x": 339, "y": 316 }],
    "until": 180, "label": "Hold the Yard", "required": true, "stage": 2, "notice": "Guns are ours." }
]
```

- `site` (optional) is a point of the map as made, in the coordinates `merc contract places` lists on a contract whose map is as made; it is turned with the map and moved to the nearest walkable ground. The template's objectives name it as `place` or `deliverTo`, its forces and recipes as `at`.
- `"escortTo": "site"`, on an escort of the mission: the Tortoise follows its own path as far as the stretch nearest the site, then drives to the site and stays there, which completes the objective. The site is marked until then.
- The Tortoise moves while the player's unit is near it, and its loss before it arrives fails the objective. Escorts are in stage 1, and a template has one `escortTo` at most.
- `unit` holds the escort that arrived: the id of a required objective of an earlier stage with `escortTo`. Assaulting waves go for it, its loss fails the objective, and with a required one also its loss before the hold starts.
- Spawns of the force with `"at": "site", "order": "hold"` guard the site and aren't called away by the Tortoise, which calls every other unit within 200 as it drives; they do fight and follow what they see. One without a clear post holds its sector and is called away, as any fielded within 175 of a standing protect site is, so it belongs in the start.
- Built sites keep 10 off the spot where the Tortoise stops, and turrets and `guns` 20. A required `protect` at the site in stage 1 drops the squad there, away from the Tortoise.

### Points

```jsonc
"points": [ { "name": "north-yard", "x": 362, "y": 132 }, { "name": "south-yard", "x": 366, "y": 38 } ],
"objectives": [
  { "id": "strongbox", "kind": "recover", "label": "Recover the Strongbox", "deliverLabel": "Deliver the Strongbox", "required": true, "place": "points" }
]
```

- `points` (optional) lists 1 to 8 places of the map as made, in the coordinates of `site`, each with a name of its own (small letters, digits and hyphens). They turn with the map.
- `points` as a `place` or `deliverTo` is the contract's point: one of the list, drawn once per contract, the same for everything that names it. `point:<name>` is always that one.
- Forces place spawns at either, recipes only at `points`. A squad that guards or holds a point stands on it (a recipe's `"at": "points", "order": "guard"`), so give it 6 clear all round.
- Every point is named by an objective, a spawn or the way of the allies. One at a wall (within 2), off the walkable ground or cut off from the player's unit is left out in the mission, with a line in the BepInEx log, and the next one drawn is used; without any left, the place is a sector's defend point.
- A cargo's point is 120 or more from the extraction and 175 or more from the player's start: with a single place to choose from, nothing moves it.
- `merc contract places` lists a mission's extraction and start, `layout shot <name> <x> <y> <half height>` takes a picture of a place, and `force contest` shows whether the guards see it.

### Allies

```jsonc
"type": "frontline",
"allies": { "share": 0.5, "count": [2, 4], "way": ["assembly", "gate", "yard"] },
"objectives": [
  { "id": "through", "kind": "allies", "label": "Bring the Allies Through", "required": false }
]
```

- Only a `frontline` template has `allies`, and each has them: vehicles of the employer's own catalogue that fight beside the outfit. Every employer is a faction with variants.
- `count` is the fewest and the most of them, within 1 to 4, and `share` the part of the difficulty's budget (`../force-recipes.json`) that buys them.
- `way` names `points` of the template: the first is where they start, the others where they drive once a stage has begun, the second with stage 1, the third with stage 2. They leave the second only once the player's unit is within 90 of them. With one point they stay there. It has at most one point more than the template has stages.
- The `allies` objective fails once fewer than half of them are left and completes with the mission.

### Marked units

```jsonc
{ "id": "freight", "kind": "destroy", "label": "Stop the Marked Haulers", "tag": "marked", "need": 2, "reveal": { "fromDifficulty": 4, "within": 90 }, "required": true },
{ "id": "all", "kind": "destroy", "label": "Stop Every Marked Hauler", "tag": "marked", "reveal": { "fromDifficulty": 4, "within": 90 }, "required": false },
{ "id": "plain", "kind": "spare", "label": "Leave the Plain Haulers", "tag": "plain", "lose": 2, "required": false }
```

- `need`: how many of the tagged units complete it. It fails once too many have escaped, or failed to spawn, to reach that number.
- `reveal`: from difficulty `fromDifficulty` (default 1) a tagged unit is marked only once the player's unit or any player-side AI vehicle is within `within` (default 90) and sees it, and then stays marked; below that, from the start. Objectives of one tag have the same `reveal`.
- Where an objective has `need` or `reveal`, each unit of its tag is marked, otherwise one at a time. Of the objectives of a tag only one marks at once: a required one, else the first.
- Every force the template can field has as many units with the tag as `need` (`lose`) asks for, at every difficulty, in slots and spawns that can't be left out, one copy of each. Only waves that come whatever happens count: `afterSeconds`, `everySeconds` and `objectiveGroup` up to the objective's stage. With a `need` no other wave has the tag.
- The tags are on the slots of the recipe's patterns (`../force-recipes.json`), where `same` slots make the decoys look alike; of a group of several units only the largest counts. A spawn's `tag` counts all its units.

### Stages

```jsonc
"objectives": [
  { "id": "Obj_DuneDepot_Ordnance", "label": "Burn the {goods}", "required": true },
  { "id": "out", "kind": "reach", "label": "Get Out", "place": "nearExtraction", "within": 120, "required": true, "stage": 2, "notice": "That woke them up." }
]
```

- `stage` (1 to 4, default 1), on any objective: a stage starts once the required objectives of the one before are done, so every stage before the last needs one. A last stage of bonus objectives only is an offer: the extraction is open meanwhile. It takes no `protect` or `spare`, which would be completed at once.
- Every contract takes all of a staged template's objectives, at most 6.
- `notice`: a line shown as the objective's stage starts (stage 2 and later). Without any in a stage, its objectives are named.
- What a later stage's mission objectives target stands from the start, and counts when destroyed early. Escorts and protect objectives with `structures` can only be in stage 1.
- Forces and recipes wait for a stage with `"objectiveGroup": n`. In both, a wave a later stage's destroy objective counts needs a `tag` of its own: the objective completes as its stage starts when everything it counts so far is already destroyed.

## Type, factions and force

- `type` is the mission type (with stages, the first stage's), shown on the board, matched by briefings and weighing the standing a failure costs (`failureFactors` in `../reputation.json`): `strike` (fight the target's forces), `installations` (destroy structures), `assassination` (destroy named units), `convoy` (stop a column before it leaves), `recovery` (collect or carry something out, or scan places), `defence` (protect sites against attackers), `escort` (bring the game's Tortoise through, walk units out, or drive them out as a column), `frontline` (fight beside the employer's own troops: Allies, above; it names a `recipe`, and is posted only in a contested sector, for one of its two sides against the other) or `duel` (fight a squad of the target's, as large as the player's own: the template's `maxSquadmates` is its size minus 1, and its `recipe` is the duel recipe of that size, which the recipes file checks; a duel larger than the outfit's squad limit isn't posted).
- `maxSquadmates` (0 to 3, optional) caps the squadmates that deploy beside the main unit.
- A contract's map is as made or turned by 180 degrees. `asMade` (optional, the reason) keeps the template's as made, such as where a label or briefing line names a compass direction.
- Factions, employers and targets alike, are defined in `../factions/`. `native` is the faction the map fields by itself; another target faction is fielded through its `enemyType`, or, for a faction of variants (the human factions), only by the contract's force. A contract is posted by one of `employers` against one of `targets` the employer is hostile to.
- The enemy force is a hand-written force of the target's faction among `forces` (`../forces.json`), else one generated from `recipe` or a default recipe of the mission `type` and the target's catalogue (`../force-recipes.json`). `"recipe": "none"` keeps the map's own spawning. A type without a default recipe (convoy) needs a `recipe`, or a hand-written force for every target.
