# Iron Coffin story data

Everything the game says is written here, in plain JSON text files. No C# needs to change to add an order, a radio signal, a periscope sighting, something behind the hatch or a line of breakfast talk. Every `.json` file in a folder is loaded, so new files can be added freely.

| Folder | What is in it | Loaded by |
|---|---|---|
| `aegis/` | A.E.G.I.S. orders (`orders_*.json`), events (`events_*.json`), what the Stewards do each morning (`steward_acts`) | `Phase2/Story/StoryData.cs` |
| `radio/` | Radio intercepts, 88.0 - 148.0 MHz (see `radio/README.md`) | `Phase2/RadioData.cs` |
| `scope/` | Periscope sightings | `Phase2/Periscope.cs` |
| `hatch/` | What is outside the hull hatch, and what you hear with an ear against it | `Phase2/HullHatch.cs` |
| `crew/` | One file per person (voice, requests, abandoned broadcasts) plus `topics.json` (the Commander's replies), `talk.json` (what can be raised from the dossier) and `moods.json` (the words on the portraits) | `Phase2/Story/CrewVoices.cs`, `Phase2/MoodSense.cs` |
| `stewards/` | CANTOR and WARDEN as two different minds (`cantor.json`, `warden.json`) and what they say to each other (`crosstalk.json`) | `Phase2/Story/StewardData.cs` |
| `story/` | End states | `Phase2/Story/StoryData.cs` |
| `lore/` | `codex.json`: the hull's name and the lines that print it (`hull`), the CODEX pages (`codex`: the hull, ORTHO, the five Titan tiers, and pages earned in play). `doors.json`: the sealed bulkhead doors (`look` is `door_welded`, `door_quarantine`, `door_flooded`, `door_chained` or `door_barred`; where each door stands is `TankLayout.Doors`). `rooms.json`: the rooms behind them. `debates.json`: what the crew say before a door may be opened, and the ways to do it. `hideout.json`: who or what has shut itself into Yard Access, 3-C | `Phase2/Story/Lore.cs`, `Phase2/Bulkheads.cs` |
| `prologue/` | The cold open before the 90 seconds: beats with a header, a cast on the ship deck and up to five lines; `sleepers` shows who is asleep in the pods, `portrait` hangs a face beside the scene | `Phase1/Prologue.cs` |
| `missions/` | `missions.json` (dispatch, pep talk, target, arrival), `terrain.json` (ground, stopping places, what a halt offers), `encounters*.json` (what happens on the road: hails and breakdowns, `_intrigue`, `_ambush`), `halt_events.json` (choices at a halt), `guide.json` (the field manual of Mission 1), `opinions.json` (what the crew say about a road) | `Phase2/Route/RouteData.cs` |
| `intercom/` | `intercom.json`: everything said over the voice pipes between decks | `Phase2/Intercom.cs` |
| `balance/` | `gunnery.json`: every number the guns use (chances, costs, ranges, noise). Not story, but tuned the same way: edit, save, check | `Phase2/GunTable.cs` |

**After any edit, run the checks** (`godot --headless --path . -- --smoke`). `Phase2/Story/DataCheck.cs` reads every file and fails with the file name and id if anything is wrong: broken JSON, a `null`, a missing or misspelt key, a repeated id, a `requires` that mentions a flag nothing ever sets, a follow-up nothing schedules, an unknown `{token}`, two radio signals on the same frequency at the same time.

Rules for every file: valid JSON, no `null`, ids are unique (orders and events share one list of ids), text is plain (no markup).

## How a consequence travels

1. An order's `obey` / `defy` / `defer` (or an event option, a sighting, a hatch opening, a reply at breakfast) has **effects**.
2. Effects change numbers, people and **flags**, and can **schedule** another order or event 1 to 3 days later.
3. Anything can test flags and numbers in its **requires** list, so later orders, radio signals, crew lines and endings depend on what was done.

Example: defying `7-CHARLIE` sets `defied_7_charlie`, schedules the follow-up order `7-CHARLIE-2` two days later, lowers Compliance and Alignment, and unlocks crew lines that test the flag.

## `requires`: when something may appear

A list of short tests. All of them must be true. Put `!` in front to mean "not".

| Test | Meaning |
|---|---|
| `some_flag`, `!some_flag` | A flag is set / not set |
| `day>=4`, `compliance<40`, `hull<=50` | Number tests with `<= >= == < >`. Numbers: `day compliance alignment hull heat rations water pucks coolant shells medkits batteries tapes ammo spares fuel noise cold morale crew` (people alive) `lost` (people abandoned) `proof` (flags that start `proof_`) `friction` (worst grudge) `stage` (Stewards: 0 offline, 1 docile, 2 watchful, 3 interfering, 4 rogue) `deferred` (orders put off) `missions` (missions finished) `tour` (sector operations finished) `road_left` (watches left to walk) `halts_made` |
| `track:system`, `track:defiant`, `track:undecided` | Where the Trust / Alignment needle stands (system at +25, defiant at -25) |
| `alive:okafor`, `lost:volkova` | That person is aboard / was abandoned |
| `mission:blind_zone`, `done:relay_mast` | That mission is the one in hand / is finished |
| `belief:Every life counts` | Crew lines and replies only: the speaker holds that belief |
| `abandoned`, `no_abandoned` | Somebody / nobody is outside |
| `rogue`, `quota`, `silent`, `radar_contact`, `stewards_awake`, `stewards_asleep`, `stewards_known`, `last_obeyed`, `last_defied` (this morning's order), `has_radio`, `has_scope` (something is on file) | Built-in words |
| `walking`, `halted`, `on_range` | The hull is on the road / stopped at a place on it / at the mission's target |
| `lift_fixed` | The cargo lift has been mended: people can leave the hull |
| `alone` | Mission 1, before anybody else has been met |
| `at_stations`, `standing_down`, `radar_jammed` | Mission 1 before the new course is set (nobody eats or sleeps) / the first evening after it / the radar is dark this watch from interference |
| `their_trust<30` | Lines and talk only: a number about the speaker. `their_trust their_resentment their_stress their_health their_strain` (worst of stress, tiredness, hunger, thirst and injury) `their_stage` (a Steward's own stage) |

Flags set by the game itself: `obeyed_<id>`, `defied_<id>`, `deferred_<id>` (order id in lower case, `-` becomes `_`), `heard_<radio id>`, `talk_<crosstalk id>`, `saw_<sighting id>`, `hatch_<opening id>`, `end_<ending id>`, `asked_<crew>_<request>`, and `hatch_opened`, `used_scope`, `stewards_discovered`, `stewards_activated`, `steward_reaction_due`, `steward_link_cut`, `stewards_remote_started`, `rescued_someone`, `exiled_someone`.

## `effects`: what happens

```json
"effects": {
  "compliance": -8, "alignment": -10, "steward_pressure": 4,
  "rations": 4, "water": -2, "pucks": 0, "coolant": -10, "shells": -1, "medkits": 1, "batteries": -1, "tapes": 1, "spares": 1, "fuel": 1, "ammo": 2,
  "noise": 15, "heat": 10, "hull": -5, "cold": 20, "quota_days": 3, "threat": 10,
  "march_delay": 1, "march_calm": 2, "guests": 5, "taint": 10, "specimen": "slag_crab", "recruit": { "bram": "aboard" }, "contact": { "kind": "ENEMY WALKER", "range": 65 },
  "ping": true, "mission": "next", "overnight": ["ally"],
  "crew": { "stress": 5, "trust": -3 },
  "who": { "okafor": { "trust": -10, "resentment": 8 } },
  "belief": { "Every life counts": { "trust": 6 } },
  "friction": { "okafor|brandt": 25 }, "friction_top": 10,
  "flags": ["proof_air"], "clear": ["hatch_welded"],
  "schedule": [ { "id": "44-ECHO", "days": 2 } ], "cancel": ["supply_drop_small"],
  "stewards": "activate", "silent": true, "unlock": true, "rescue": true, "exile": true, "ghost": true,
  "detour": { "watches": 2, "then": "mercy_arrival" }, "board": true,
  "promise": "station:reactor", "promise_text": "the core manned",
  "record": { "kind": "LOG", "id": "page_id", "source": "WHERE IT CAME FROM", "title": "Short title", "text": "What happened.", "claim": "What A.E.G.I.S. says.", "note": "What you make of it." }
}
```

- **People** are addressed by scope (`speaker commander crew others worst random expendable rivals deck3`), by id under `who`, or by creed under `belief`. Each takes `trust resentment stress health fatigue hunger thirst hygiene` (numbers added) and `food` / `water_share` (`None Reduced Normal Extra`).
- `alignment`: plus moves towards WITH THE SYSTEM, minus towards DEFIANT. The crew take sides as it moves, by belief.
- `steward_pressure` makes the Stewards behave as if Compliance were that much lower (it fades by 2 a day).
- `stewards`: `discover` (found, left off), `activate`, `sleep`, `cut` (control cable pulled: they obey the Commander for good).
- `rescue` brings the abandoned crewmate aboard, `exile` puts the least trusting crewmate out, `ghost` puts a false contact on the radar for the day, `threat` moves the real contact closer, `unlock` reopens stations a Steward sealed.
- `march_delay` keeps the hull standing for that many watches, `march_calm` makes encounters rarer for that many, `contact` puts a new contact on the radar at that range (nothing happens if there already is one). A `kind` listed under `classes` in `balance/gunnery.json` is harder or easier to hit and hits harder or softer.
- `guests` lifts or lowers the spirits of everybody from the Small Mercy who is aboard (nothing happens if nobody is).
- `spoil` (v0.32) leaves this many days of food for everybody aboard in the store, and half as much again in pucks; the rest is lost. Nobody who has less than that loses anything. Counted before `rations` and `pucks` of the same effects.
- `shutdown` (v0.32) is a step of taking the terminal out: `start pull scar tear finish halt keep` (`Phase2/Shutdown.cs`).
- `taint` puts a foreign taste in the replicator (minus cleans it), `specimen` puts one sample of a species from `lab/lab.json` in the freezer, `recruit` says where a newcomer is now: `aboard`, `left` or `betrayed` (v0.31).
- `ping` shows an unknown blip on the radar that is no enemy, `mission` gives a mission by id (`next` = the one that follows), `overnight` marks something for the crew to talk about at the next meal.
- `detour` takes the hull off its road for `watches` watches, flat out, and raises the event `then` when she gets there; the mission's road waits where it was left. `board` starts the 90 seconds inside the Small Mercy as soon as the card is closed (words for it: `lore/mercy.json`). Never show or describe what brought her down (CLAUDE.md lock 31).
- `promise` rules: `food`, `water`, `care:Shower`, `care:Rest`, `care:Med`, `station:<id>`, `docked`, `lights`. Checked at lights out like any breakfast promise.
- `record` files a page in the COMMS LOG / DOSSIER: `claim` is the official version, `text` is what was seen or heard.

Station ids: `wartable radar scope terminal radio bunks replicator medbay entertainment washroom dining hullhatch reactor coolant bay1 bay2 cannon cannon2 magazine mortar mgport mgstar torpedo mgbelly mines cbrn`. Crew ids: `hale okafor brandt reyes tanaka volkova pereira novak kessler`. `station:` promises for a living space (`dining washroom entertainment bunks`) are kept when somebody has the day off; `station:hullhatch` needs an emergency order.

## Tokens in text

`{day}` `{long_day}` (days since launch, "3,662") `{compliance}` `{alignment}` `{crew}` `{abandoned}` `{abandoned_last}` `{rescued}` `{survivor}` `{survivor2}` `{expendable}` `{speaker}` `{rival}` `{rival_a}` `{rival_b}` `{radar}` `{range}` `{bearing}` `{last_radio}` `{last_scope}` `{last_hatch}` `{last_order}` `{station}` `{personal}` `{thief}` (whoever robbed the locker last night). After the rescue: `{saved}` (the names of those brought out of the Small Mercy), `{lost_line}` (a sentence for each one who was not) and `{haul}` (what of her stores was carried out). In the vote on the terminal: `{votes}` (the count, out loud) and `{vote_said}` (what the room thinks of the Commander's choice). `{heat}` is the true heat of the core.

**A sentence that is only true sometimes (v0.32):** `{if aegis_dark&!vault_safe|text}` is printed when every test holds (the same tests as `requires`) and vanishes when one does not. Use it for one sentence in a card that is otherwise the same; write a card of its own for anything longer. From Circle VI on nothing may have the terminal speak without `{if !aegis_dark|..}` round it or `!aegis_dark` in `requires` (`DataCheckDark`).

A text written all in capitals gets its names in capitals too.

## Orders (`aegis/orders_*.json`)

```json
{ "orders": [ {
  "id": "7-CHARLIE", "category": "rationing",
  "title": "WATER DISCIPLINE", "text": "WHAT THE TERMINAL PRINTS.",
  "fixed_day": 0, "follow_up": false, "repeat": false,
  "day_from": 3, "day_to": 9999, "weight": 1, "requires": [],
  "obey":  { "text": "Outcome line.", "effects": { } },
  "defy":  { "text": "Outcome line.", "effects": { } },
  "defer": { "text": "Outcome line.", "effects": { } }
} ] }
```

Categories: `rationing moral war reactor loyalty steward hatch`. `fixed_day` sends it on that day; `follow_up: true` means it is only sent when something schedules it; `repeat: true` lets it come back. One order a morning: scheduled ones first, then fixed days, then a weighted draw from what fits. Obey and Defy should move `compliance`; if they do not set `alignment` it moves 5 either way.

## Events (`aegis/events_*.json`)

```json
{ "events": [ {
  "id": "supply_drop_small", "when": "morning", "ambient": false, "repeat": false,
  "title": "CHUTE DELIVERY", "text": "Printed on the terminal.", "requires": [], "effects": { },
  "options": [ { "label": "TAKE IT", "hint": "Shown beside the button.", "text": "What happens.", "requires": [], "effects": { }, "next": "another_event" } ]
} ] }
```

`when`: `morning` (printed on the terminal, effects applied, no options), `watch` (a decision card during the day), `broadcast` (an abandoned crewmate breaks in), `scene` (opened by code: the bay doors, a sealed bulkhead, what is found in Yard Access and in the ammunition vault). `ambient: true` events are drawn at random (about 45% of days); the rest happen only when scheduled. A card needs two or more options and at least one with no `requires`. **A hint that names a number of a store (`+8 water`, `-6 compliance`) must be what the option's `effects` really do** (v0.28, `DataCheckHints`); options with a `gun` are exempt.

**`"picture": "rig/hall"`** shows a plate from `assets/art/` on the card. **`"drawer": 1` to `8`** makes a `scene` one of the eight drawers of the terminal: it gets the shutdown screen instead of a card, and must have an option that stops (v0.32; words in `lore/shutdown.json`).

**`"outside": true` on an option** (events, encounters, halt events, services, missions) = somebody has to leave the hull for it. It is greyed with the reason until the cargo lift is mended, and takes the lift down and up when chosen. Every card needs one option without it. **`"waits": [..]` on a `watch` event** = once it is due it stays due, however late, until these hold (`requires` would drop it). Use it with `missions>=2` for something that must not come before a certain mission. **Story threads (v0.27):** `aegis/events_apart|seals|lantern|guests|units.json`; anything that needs Pell and Strand aboard must be in the `cancel` list of every answer that clears `stow_here`.

`steward_acts` in `events_stewards.json` are what the Stewards do in the morning: `{ "id", "stage": "Logging" | "Interfering" | "Lockdown", "text", "effects", "requires" }`.

## The two Stewards (`stewards/`)

`cantor.json` and `warden.json` share one shape and must never share a line (the checks fail if they do):

`{ "id": "steward1", "name", "model", "doctrine", "origin", "refusal", "voice", "gauge_line", "readouts": {stage: [..]}, "logs": {stage: [..]}, "zone_acts": [ { "id", "zone", "stage", "text", "effects" } ] }`

- Stages: `offline docile logging interfering lockdown`. `readouts` are the few words on the unit's own card (three or more a stage, one for offline); `logs` are its line in the overnight log; `zone_acts` are what it does in the morning in the zone it was given (`Command Habitat Engineering`), at least one for each zone at each of the last three stages.
- `origin` and `voice` become its dossier page the day it is woken (`voice` is the Commander's note). `refusal` is what it says once it stops obeying. `gauge_line` may use `{gauge_true}` and `{gauge_told}`.
- **CANTOR prints in CAPITALS**, flat and literal, and never lies. **WARDEN writes in ordinary sentence case**, kind and reasonable, and corrects the facts. Keep that everywhere they speak, in every file.
- `crosstalk.json`: `{ "id", "lines": [..], "requires", "effects" }`, one conversation a morning at most, each once a run.

## Periscope (`scope/sightings.json`)

`{ "id", "shape", "title", "text", "claim", "note", "effects", "requires", "contact": false, "ghost": false }`. `shape` picks the silhouette drawn in the glass (`UI/PeriscopeView.cs`). Three unseen sightings are scattered round the horizon each day. `contact: true` sightings stand on the radar contact's bearing; `ghost: true` ones are what a false radar return really is.

`alone: true` = only to be seen while nobody else exists (Mission 1 before the Small Mercy), and then nothing else is. Keep living people out of those. `shape` must be one `UI/ScopeArt.cs` knows.

`targets.json`: what each kind of target looks like (`id` = the kind the radar gives it, then `shape title text claim note`). `dread.json` (v0.26): `fog` = the countries that are fog by nature, `dread` = the shapes bad air shows for a few seconds (`id file scale sunk`, optional `grounds`); never a target, never filed, never on the radar. `skylines.json` is written by `tools/make_scope.py`: do not edit it.

`grounds` = the countries it may stand in, `far: true` = it belongs on the skyline. Everything is set down on the painted ground by `Phase2/Outside.cs`; `GroundTests` fails if a shape floats or is in pieces.

## The cargo lift (`lore/lift.json`)

It stands in room 3-D. The door in front of it is `3d` in `doors.json`, `rooms.json` and `debates.json`; one of its two ways must need no stores, because a crew that cannot open it can never go outside.

`jobs`, in order: `{ "id", "title", "text", "work", "done", "voices", "ways" }`. A way: `label hint text`, `watches` somebody must be at the lift, `needs` and `effects` (paid when the work starts). The LAST way of each job must need nothing. `blocked` = what a greyed option says, `notice` / `waiting` = the line on the morning terminal, `running` / `fixed` = what is said afterwards, `reward` = effects when it runs.

## Rooms behind the sealed doors (`lore/rooms.json`)

`{ "id", "label", "requires", "refuse", "reveal", "features" }`. `id` is the door's id. `requires` = how far the campaign must be, `refuse` = what the card says until then, `reveal` = the first look inside. What it takes to open the door is in `debates.json`.

`features`: exactly what can be clicked in there, `{ "id", "at": [x, y], "title", "text", ... }`, with ordinary `effects`. `at` is a cell of that room's plan in `Phase2/RoomPlans.cs`. A use counts once, or once a day with `"daily": true`. A feature with `requires` is only there while they hold; the first one that fits a cell is used. Nothing here may mention the Stewards.

### Before a door opens (`lore/debates.json`)

One entry for each door: `{ "id", "title", "text", "voices", "ways" }`.

- `voices`: `{ "who", "favours", "text" }`. `favours` is the way they want (0 or 1), or 2 for leaving it shut. At most three who are aboard are shown.
- `ways`, exactly two: `label hint plan` (the button, its price, what is said when it is picked), `post watches job done` (which station must be held, for how many watches, what for, and what is said at the end), `open cost needs lack effects` (the button on the door, its price in words, the stores it needs, what is said without them, the price itself). Optional `requires` + `unmet` = one more condition at the door.
- `needs` and `effects` must agree, and `hint` / `cost` must tell the truth about them.

### Yard Access (`lore/hideout.json`)

`chances` (out of 100) for `people nest hound`; for each of them `sounds` (`sound` + `caption`), `listen` (an ear to the door, one a day in turn) and `traces` (what the night leaves; `food: true` takes half a ration). The scenes after the door is open are in `aegis/events_hideout.json`, together with the ammunition vault in 1-C (`vault_open`, then the order `1C-SEAL` and the event `vault_wire`).

## Hull hatch (`hatch/hatch.json`)

`openings`: `{ "id", "priority", "repeat", "title", "text", "claim", "note", "effects", "requires", "options" }`. The highest priority opening that fits is used; keep one with no `requires` and `repeat: true` as the fallback. `listen`: `{ "id", "text", "requires", "effects" }`, free to hear.

## Crew (`crew/<id>.json`, `crew/topics.json`)

```json
{ "id": "okafor", "manner": "How they talk, for whoever writes the next line.",
  "lines": { "hungry": ["First line.", "Second line."] },
  "requests": [ { "id": "tape", "tag": "REQUEST", "repeat": false, "weight": 2, "requires": ["tapes>=1"],
                  "lines": ["What they ask."], "options": [ { "label": "YES", "hint": "-1 tape", "text": "Outcome.", "effects": { } } ] } ],
  "abandoned": { "pleading": ["..."], "rage": ["..."], "paranoia": ["..."] } }
```

`lines` needs two or more entries for every topic in `topics.json` (the list is `Briefing.Raised`). `topics.json` gives each topic its tag and the Commander's replies (`label hint text requires effects`); keep at least two replies with no `requires`. Abandoned lines are used on the terminal, in watch broadcasts and on the suit radio; the stage moves from pleading to rage to paranoia with the days outside.

**The Commander is never he or she.** The player picks a male or a female Hale when a run starts, and every line has to be true of both: say Hale, the Commander or you.

### Bios and talk (`bio` and `talk` in each person's file, `crew/talk.json`)

`bio` is the paragraph in the dossier. `flaw_unsaid` replaces their flaw there while the Stewards are a secret. `talk` holds pools of lines, two or more each: `"talk": { "holding_ok": ["..."], "holding_bad": ["..."] }`.

`talk.json` lists what the Commander can raise: `{ "id", "for": "crew" | "commander" | "steward", "label", "hint", "group", "requires", "variants": [ { "say": "pool name", "requires": [], "effects": { "speaker": { "trust": 1 } } } ] }`. The first variant whose `requires` hold is used, so the last one must have none. Each subject works once a day per person; subjects with the same `group` share that one turn. Outside the `stewards_*` pools nobody may mention the Stewards, because the player may not have found them. CANTOR and WARDEN have the same two fields in `stewards/`.

## Moods (`crew/moods.json`, `states` in each Steward's file)

`moods`: `{ "id", "label", "calm" }`, one for each of `content steady stressed upset angry fractured` (the six states are fixed in code). `label` is the word on the crew card, `calm` the sentence in the file when nothing in particular is the cause.

`causes`: `{ "id", "text" }`, the sentence in the personnel file when one thing weighs most. Ids are fixed: `nerves hunger thirst fatigue hurt dirty trust resentment obeyed defied impact spike broadcast hatch exile theft steward rival`. `{rival}` and the other tokens work. The `steward` cause can only be picked once the Stewards are known.

Stewards have no moods. Each unit's file has `"states": { "off": ["LABEL", "Sentence."], ... }` for `off boot flat low docile logging interfering lockdown`: the word on its card (11 letters at most) and the line in its unit file. CANTOR's are capitals, WARDEN's are not, and the two share no label.

Painted faces are `assets/art/people/moods/<id>_<mood>.png` (128x128). A missing file is not an error: that mood shows the approved portrait under the mood's lighting.

## Gun numbers (`balance/gunnery.json`)

One object per weapon in `weapons` (ids are fixed: `cannon cannon2 salvo mortar mines bolters mgbelly torpedo`), plus `hull` and `stores`. Chances are 0 to 1. The check fails on a missing number, an unknown one, a negative one or a chance above 1. In the game, `[G]` opens the gunnery log; RELOAD NUMBERS reads the file again without restarting (a file that fails the check is refused and the old numbers stay).

| Number | Meaning |
|---|---|
| `aim_blind`, `aim_radar`, `aim_marked` | Main gun and mortar: no fix at all / one instrument (a ping or a scope mark) / both. They must rise in that order |
| `bonus_scope_and_breech`, `bonus_wartable`, `bonus_magazine`, `bonus_drilled`, `bonus_annex`, `bonus_stationary` | Added when those are manned too (`bonus_drilled`: a drill today or yesterday; `bonus_annex`: the computer in room 1-A runs; `bonus_stationary`: the target of a weapons test, which cannot move). None of them helps a blind shot. `chance_cap` is the most it can reach |
| `chance` | Torpedo, raking with a bolter or the belly gun |
| `shells`, `ammo`, `noise`, `hull_cost` | What one use costs |
| `range_min`, `range_max`, `range_sure` | Mortar cannot drop inside `range_min`; mines work between min and max; bolters reach `range_max`; the crew go to the torpedoes inside `range_sure` |
| `miss_draws_in`, `miss_drives_off`, `drives_off`, `watch_drives_off`, `miss_leaves_at` | What happens to the contact's range |
| `ambush.mines_chance`, `ambush.scramble_penalty` | In an ambush: the odds of a mine rolled out astern; taken off when nobody was at the gun |
| `classes` | Per kind of enemy: `hit` added to every chance, `damage` multiplies what it does to the hull, `note` is printed on the contact card |
| `watch_noise` | Bolters holding a contact off during a watch |
| `same_as` | Borrow every number from another weapon (the second cannon) |
| `hull.impact_damage`, `hull.impact_damage_defended` | Hull lost to something on the plating, without and with a gunner on it |
| `stores.ammo_per_packed_shell`, `stores.filter_days` | The loader's exchange rate; how long suit filters last |
| `stores.ammo_deep`, `stores.packed_when_deep` | From this much ammo on, the loader packs this many shells a day instead of one (v0.35) |

## Missions and the route map (`missions/`)

- **`missions.json`**: given in file order, `repeat: true` ones for ever after. `columns` = rows of stopping places between here and the target, `test: true` = the target has to be shot (at the gunnery station; write `report` for the terminal's question, and `success`, `miss`, `miss_both`, `faked`, `refused`), otherwise write `options` for the arrival. `accept` = effects when it is given. `stations`, `boost`, `boost_text`, `steel_days` belong to the opening of Mission 1 (an empty `who` is a caption). `late` = what A.E.G.I.S. says when it is taking too long.
  - `dispatch_dark` (v0.32) is the dispatch a hull without a terminal gets: what the crew work out for themselves. Every mission from Circle VI down needs one, and so do the standing orders.
  - What makes a mission feel different: `peaceful` (no ambush, no contact: Mission 1 only), `least` (at least this many encounters on the road), `first` (encounters that must come, in this order), `then` (the event raised the moment the mission is done), `risk` (multiplies the ground's risk), `blind` (percent of watches in which the radar is jammed), `pressure` (Steward pressure a day), `upkeep` (extra `heat` and `coolant` a watch).
  - `brisk`: a march of one day: every leg fits in one watch, every place on it is a stop, work at a stop costs no time. `halts` limits the kinds of stopping place.
  - `escalation`: what each finished sector operation adds to `risk`, `wear` and `stress`, up to `cap` of them.
- **`terrain.json`**: each ground has `pace` (km a watch), `risk` (chance of an encounter each watch, 0 to 1), `wear`, `heat`, `noise`, `stress` a watch, `rad`, a map sign `look` and a one-line `hazard`. Difficulty and the risk word are worked out from these. `halts` are kinds of stopping place with the `services` they offer; each service is one button with ordinary `requires` and `effects`, costs a watch, and has an `advocate` who asks for it with `say` when `when` holds.
  - What a service or a mission's drop gives is written for eleven people and grows with the head count; from Circle III down it is cut to what fits on the shelves (`Supply.cs`). Write the hint with the figure for eleven (`+6 rations`): the game puts the real one in. A service with a negative store is a swap and is never changed.
- **`encounters.json`**: `kind` is `enemy`, `hail` (with a `stance`), `anomaly` or `breakdown`; `ground` limits it to some terrains. `voices` are the team: who speaks, which option they are for (`favours`, counted from 0) and their words. Two or three of those aboard are heard. The last option must always be open. Going with somebody pleases them, going against them does not.
  - `missions` limits an encounter to some missions; `day_from`, `weight` and `requires` work as in events. A `peaceful` mission only draws encounters that name it, and none of those may be `enemy`.
  - `vista` puts a picture of its own in the scope (`graveyard`).
  - An ambush carries `"foe": { "kind", "range" }` and never opens as a card: the clock stops, the foe stands on the radar and in the scope, and each option with a `gun` is what is said when that weapon hits or misses. The last option (no gun) is what happens when the player carries on.
  - An option with a `gun` (`cannon cannon2 salvo mortar mines bolters mgbelly torpedo`) is a shot: the game works out the odds from who is on the gun, shows them on the firing key, takes the shells, writes the gunnery log and the after-action line. `effects` and `text` are for a hit, `miss_effects` and `miss` for a miss. What the gun costs is already in `gunnery.json`: do not take it twice.
  - People can be dead or left behind: name crew in card text with `{survivor}`, never outright. A voice whose speaker is not aboard is not heard.
- **`halt_events.json`**: same shape, `kind` `halt`, optional `places` (kinds of stopping place). At most one comes up when the hull stops, before the ordinary halt card, each once a journey.
- **The descent (v0.29), `missions_descent.json`, `encounters_descent.json`:** a mission may carry `layer` (1 to 9, the number of the circle), `layer_name`, `circle` (what it is about, one word), `delay` (minutes ORTHO takes to reply there), `own: true` (only encounters, halt events and halts that name it; needs at least `least` encounters of its own), `grounds` (the only kinds of ground on its map) and `after` (events raised when it is finished, each if its `requires` hold; this is how an old choice is answered). `deep: true` on a ground or a halt keeps it off every map that does not name it. Tokens `{layer}` and `{delay}`. A sighting with `grounds` in a deep country is only seen there (`scope/descent.json`); `air` in `scope/dread.json` gives a country `steam`, `sparks`, `motes`, `drip` or `soot`. Effect `"finale": "<ending id>"` ends the descent with that ending, which must be `final: true` in `story/endings.json`; `afterwords` there are lines the last card adds when their `requires` hold. Nothing in `missions/` may name the Stewards.
- **`guide.json`**: `{ "id", "when", "title", "requires", "ends", "text" }`, small pages that explain a thing at the moment it happens. `when`: `planning`, `watch` or `table`. `ends`: the act that closes it by itself (`duty walk intercom map guns care`). Each is shown once; NO MORE OF THESE stops them all.
- **`opinions.json`**: `about` is something true of a road (`short long risky quiet rad hot rough market stops nostops`), `stance` is `for` or `against`.

## Voices on event cards

An event in `aegis/` can carry `voices` like an encounter does. Siding with somebody pleases them, going against them does not.

## Codex pages earned in play (`lore/codex.json`)

A page with `requires` stays out of the list until they hold once. Then it is open for good (`codex_<id>`) and the log says so.

## Intercom (`intercom/intercom.json`)

`{ "id", "deck", "kind", "who", "requires", "weight", "text", "reply" }`. `deck` 1-3 = somebody on that deck says it, 0 = any deck. `kind`: `checkin` answers the Commander's call, `banter` is somebody calling through for no good reason, and the warnings `hit core contact hurt hatch range walk halt` come at most once a day each. `reply` is what the Commander says back. Anything about the Stewards needs `stewards_known`.

## Endings (`story/endings.json`)

`{ "id", "title", "requires", "text", "claim", "note", "epilogue" }`. In `account.json`, `terminal` is one line on what became of the terminal (first that fits). An ending never stops the game. The first time its `requires` hold it sets `end_<id>` and files a dossier page; when the run is finally lost, the last one reached is how the story is told.

## The science section (`lab/`, v0.31)
- `lab.json`: `lines` (every word on the science sheet), `species` (kilos in one sample, how much of it is food, taint, what a test finds) and `dishes` (price, stress, who loves it; `drink` for the cup).
- `recruits.json`: who comes to the cargo lift, on which `mission`, what they may turn out to be (`truths`: `sane fractured liability saboteur`; naming one twice makes it likelier) and what each test shows. Every truth needs an event `rec_<id>_<truth>` in `aegis/events_recruits.json`, raised three nights after they are let in, and it should have an option that needs `doubted_<id>`.
- Never let a line on the sheet say what somebody is. Flags are listed in CLAUDE.md, "The science section".

## Expeditions on foot (`away/`, v0.34)
- `away/kit.json`: `rules` (party size, air per stop and per round, leak, patch, chance limits, health floor), `cover` (four tiers with `mitigation` in percent), `suits`, `tanks`, `weapons`, `melee`, `robots` (`given` is the chalk name and is printed only with `robot_named_<id>`: never write it anywhere else), `foes`, `lines`. Every number of an expedition is here.
- A place is one file: `id`, `name`, `kind` (`story` or a template), `air` (`good`, `foul`, `none`), `rooms`, `fights`, `auto` (effects when nobody watches) and `auto_text`. A room has `rows` (`#` wall, `.` floor, letters = props), `entry`, `exit` and `nodes`.
- A node (a stop): `id`, `kind` (`door valve terminal search body sample ambush look forced`), `at` (the thing), `stand` (a free floor cell beside it), `title`, `text`, `options`. Or `card`: the id of an event in `aegis/`, shown and answered as that card. `after` on the place maps `"<card>:<option>"` to a forced node.
- An option: `label`, `hint`, `needs` (a weapon, `robot:<id>`, `door:<n>`), `requires`, `effects`, `text`, and one of `fight`, `retreat`, `next`. **The last option of a node does nothing, and a node with a `fight` has another option that needs no gun.**
- A fight: `id`, `room`, `title`, `text`, `foes` (`kind`, `at`), `ours` (start cells), `caches` (`at`, `kind` `search` or `salvage`, `name`, `effects`), `rounds` (0 = until one side is done), `win` / `lose` effects and words.
- To send a party from a card: `"outside": true, "away": "<place id>"` on an option, and one option without. Road cards are in `missions/encounters_away.json`.
- Flags: `away_open`, `away_been_<site>`, `fight_<fight id>_<result>`, `spool_<site>`, `robot_named_<id>`, `robot_tools`, `robot_lost_<id>`; `robot_shipmate_<id>` is kept free. Tokens `{crawler}` and `{hauler}` print the plain name, or the chalk name once it is allowed.

## Words that are retired

The player's machine is a Titan, `COLOSSUS-IV // PALE ANCHOR`: call it the hull, the Pale Anchor, the Colossus or the Titan, never a tank (the check fails on "tank" unless the same line is about water or coolant). The orders come from ORTHO, in orbit; A.E.G.I.S. is the terminal aboard that prints them. `M.O.T.H.E.R.` and `AEROS` are not used. Nothing in `lore/` or `prologue/` may mention the Stewards: both can be read before they are found.

## Hel (v0.30)
- **Missions** may carry `lure` (the id of an encounter of that mission: it is always the first thing met, and until it is met the hull still counts as the layer above), `threats` (the kinds of contact met there instead of the four of the surface; each needs a target in `scope/targets.json` and, if new, a class in `balance/gunnery.json`), `wear` (0.5 to 3, multiplies the wear of the ground) and in `upkeep` also `hull` and `stress` a watch, with `floor` (the hull below which `hull` is no longer taken).
- **Encounter and halt-event options** may carry `next`: a `scene` event opened as soon as the card is closed. If that scene has `requires` and they do not hold, it is left out (v0.35).
- **Orders** may carry `waits`, like `watch` events: once due they stay due until the tests hold.
- **`lore/hacklog.json`**: lines of the sheet and `reels`: `id`, `label`, `depth` (2 to 7), `text`, `claim` (what A.E.G.I.S. says), `note`, optional `requires` and `effects`. Pulling one sets `log_<id>`. Nothing above depth 7 may say what ORTHO is.
- **`lore/floorplan*.json`** (v0.31, key `B`): the hull's drawing. Any file in `data/lore/` may hold a `floorplan` list, so a new room or feature brings its own file. Entry: `id`, `deck` (1 to 3 real; any other number is a level that only the drawing claims, and then no `at`), `at` [x, y] (one entry a cell), `filed` + `filed_note` (what A.E.G.I.S. drew: wrong), `label` + `note` (the truth), `reveal` (tests, ANY one puts it right), optional `doubt` (ANY one adds a question mark; `listened_<door>` is set by listening at a sealed door) and `berths` [drawn, found] (all drawn ones add up to 40). Until `reveal` holds the sheet shows only what was filed. The sheet's own lines are `floorlog` in `floorplan.json`.
- **`lore/survivors*.json`** (v0.31): `{ "id", "name", "circle", "who", "met", "aboard", "left", "lost", "says" }`. Each state is a list of cases, a case is a list of tests; looked for in the order lost, aboard, left, met. `says` has a line for each state that can be reached. Test: `survivor:<id>=<state>` (also `unmet`).
- **`story/account.json`** (v0.31): THE ACCOUNT. One entry per circle; the first line of `says` that fits is used, so rarest first and the last one open; `also` adds at most one more sentence.
- **Tests for `requires`:** `layer>=n` (the layer she is in) and `reels>=n` (reels read).

