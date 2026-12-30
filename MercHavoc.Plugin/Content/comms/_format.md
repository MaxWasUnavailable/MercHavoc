# Writing comms lines

Every `*.md` file in this folder is read, in any layout; a file starting with `_` is not. Split them as you like.

    # event
    Plain text like this is a note to yourself. It is ignored.
    - speaker: A line.
    - speaker: A line the next one answers.
      other: The answer. Indent it.

    ## employer: militia | uee; difficulty: 6+
    - client: Only for those employers, at difficulty 6 or more.

    ## any
    - ops: Back to no conditions.

- `# event` says when the lines under it can be said. The events are listed below.
- `## key: value | value; key: value` limits the lines under it up to the next heading. Every key has to match, with one
  of its values. A new `# event` starts without conditions.
- `- speaker: text` is a line. Speakers are in `comms.json`; `client` is the contact of the contract's employer, `squad` the
  squadmate who answers an order, only under the `order-` and `stance-` events.
- Errors, so that no line gets lost: a row starting with `-` that isn't `- speaker: text` (no speaker, no space after the
  `-`), a `*` or `+` bullet, an indented row under a line that isn't an answer, any other heading (`###`, `#event`). A line
  of dashes (`---`) is a note. A line with an error is left out, and so are the lines under a heading with one: up to the next heading
  for conditions, up to the next `# event` for the others.
- All lines that match are in the draw. Each key makes a line count once more, so specific lines come up more often.
- A line is said at most once a mission, and lines not said yet come first. There is no limit on lines a mission.
- At most 110 characters a message, 50 under `# failed` (the end screen follows), 40 under the `order-` and `stance-` events. No accents or curly quotes, no `<`.
- A line is true of every contract that can show it: `type` limits one that only suits some of them. Each type has openers of
  its own, and each employer has two or more for every type it offers.
- The tone is that of the briefings ("Writing them" in `../contracts/_format.md`), the rule on "they" and "them" included. A line
  is said aloud in the middle of a fight, about what is happening right then. No joke is told twice in the folder.
- The box types 20 characters a second and stops half a second at every `.` `,` `!` `:`. An ellipsis costs a second and a half.

## Events

`chance`, `wait`, `urgency`, `staleSeconds` and the numbers below are in `comms.json`; a `chance` of 0 silences an event.

- `deployed`: the squad is down and you have control
- `quiet`: no line, other event or damage to your squad for a while (`afterSeconds`, 75)
- `first-contact`: the first enemy comes near (`distance`, 80 units)
- `first-kill`: the first enemy is destroyed, by anyone
- `inbound`: enemy reinforcements arrive
- `hull-low`: the main unit's health falls under a percentage (`below`, 50)
- `hull-critical`: the same, lower (`below`, 20)
- `section-lost`: the main unit loses a weapon section
- `squadmate-lost`: a squadmate is destroyed
- `objective-done`: an objective is completed, bonus ones too
- `objective-failed`: an objective is failed and the mission goes on, so a bonus one (a main one is `failed`)
- `site-lost`: a site to protect is destroyed
- `escorted-lost`: a unit you escort is destroyed
- `escorted-home`: a unit you escort is home
- `time-short`: the time limit is close (`seconds` left, 120)
- `completed`: the mission is completed and the extraction opens
- `failed`: the mission is failed, other than by losing the main unit
- `escort-moving`: the escorted vehicle sets off
- `escort-armor`: its armor is gone
- `escort-half`: it is down to half
- `escort-critical`: it is down to less than a quarter
- `order-follow`, `order-engage`, `order-hold`, `order-take-position`, `order-flank`, `order-focus-fire`, `order-guard`: the
  squad or one squadmate is given that order
- `stance-aggressive`, `stance-defensive`, `stance-evasive`: the same for a stance

The `order-` and `stance-` events are answers. Their lines come round again within a mission, never the same twice in a row
while there is another. After an answer the squad is silent on orders for `apartSeconds` (12). Only the newest order is answered.

## The queue

Lines follow each other without a pause. When the box is free, the waiting event with the highest `urgency` speaks, the
oldest first. One that has waited for the box longer than its `staleSeconds` is dropped, and so is one that is out of date:

- `hull-low` once `hull-critical` can be said
- an `escort-` event once a worse one can be said
- `objective-done`, `time-short`, `escorted-home` and the `escort-` events once `completed` can be said
- everything once the mission is failed, the main unit is destroyed or the end screen comes up

Events that carry news have no `chance` and always speak, as long as they have a line left; the others have a `chance` and
urgency 0. Give what can't wait an urgency of 3, what is soon out of date 2, and what stays true 1 with a long
`staleSeconds`. Short lines keep the queue short.

`failed` doesn't queue: it cuts off the line in the box and is the last one said. The end screen comes up 7 seconds after the failure.

`comms reload` in the debug channel reads these files while the game runs; `comms check` only checks them.

## Conditions

- As in briefings: `template`, `type`, `employer`, `employerKind`, `target`, `targetKind`, `region`, `map`, `objective` (a main
  objective of the contract)
- `standing`, `targetStanding`: the words of the Overview (`Hostile`, `Trusted`), with the employer and with the target
- Numbers, as `5`, `6+`, `-4` or `1-4`: `difficulty`; `hull` in percent; `squad`, the squadmates alive; `time`, the minutes left
- Only under some events: `bonus` (`yes`, `no`) objective-done, objective-failed; `inbound` (a squad pattern of
  `force-recipes.json` or a squad of `forces.json` or a faction) inbound

## Placeholders

- As in briefings: `{contract} {employer} {target} {map} {region} {difficulty} {pay} {bonus} {salvage} {timeLimit}`
- `{employer.short} {target.short}`: the way people say it ("the Militia", "HIVE"), capitalised at the start of a sentence, which
  is also after an abbreviation: "Sgt. {employer.short}" becomes "Sgt. The Militia"
- `{unit}` the main unit, `{outfit}` the outfit. A unit is said by its variant's nickname, else its short designation ("Doorknocker",
  "Badger R-3"); a name the player gave it and the names of other units are said as they are.
- Only under some events: `{objective}` objective-done, objective-failed; `{squadmate}` squadmate-lost (named as `{unit}`), also the one who answers under `order-` and `stance-` (the pilot's callsign, or the unit for the base crew); `{escorted}` escorted-lost, escorted-home ("Mule R-1 #2"); `{section}`
  section-lost ("left arm", capitalised as the short names are); `{kill}` first-kill (an enemy vehicle of a variant is named as a unit is)
- `{target:is|are}`: singular or plural, by the name. Works for employer and target.
- A line with a placeholder that has no value (`{bonus}` without bonus objectives) stays out of the draw.
