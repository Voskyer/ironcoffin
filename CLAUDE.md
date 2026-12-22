# Iron Coffin — CLAUDE.md

Godot **4.8 (C# / .NET 10)** project. Fresh repo: nothing here comes from the earlier flat-diorama RPG — do not import its files, scripts or art rules.

## NON-NEGOTIABLE LOCKS
1. **Perspective: 100% 2:1 isometric diamond grid in every scene** (Phase 1 ship deck AND Phase 2 tank).
   - Tiles are 64x32 diamonds (`scripts/Core/Iso.cs`). All props/stations are extruded iso blocks anchored to grid cells.
   - NO flat front-facing/orthographic props, NO side-scroller cutaways, NO floating unanchored furniture.
2. **Stacked floor toggle:** the tank renders **one deck at a time** (`1`/`2`/`3`, Up/Down, PageUp/PageDown, or the UI floor tabs). Lower decks are never drawn under/over the current deck.
3. **The approved art is in the game (anchors approved by the user 2026-12-21).** Floors, walls, stations, furniture, crew, Stewards and portraits are drawn from `assets/art/` through `Core/Art.cs`; never fall back to flat colour blocks for these. Phase 1 loot is drawn from `assets/art/items/`. Nothing is greybox any more. UI is the code-drawn CRT hardware skin (`UI/CrtSkin.cs`, no image files) and all audio is synthesised (`Audio/Synth.cs`); neither uses PixelLab. New art must match the Art contract and be logged below. All nine people are animated in four facings (Hale approved by the user 2026-12-21, five more generated to the same recipe that day, Pereira, Novak and Kessler in v0.10, awaiting the user's review); both Stewards have their own sheets in four native facings (v0.9, awaiting the user's review).
4. **Zero windows** in the Phase 2 tank. The deck view never shows the outside: external threats there are radar blips (when Radar is manned and powered), hull thuds (camera shake + sound) and log text. The ONLY ways to see out are the two the player pays for: the **periscope** (a lens on a mast, shown as its own viewport modal, never as a window in a wall) and **cracking the hull hatch**.
5. **Stewards are a surprise.** CANTOR and WARDEN start **switched off and unlisted** in the two SEALED BAYS on Deck 3: not in the crew strip, not in the HUD, not mentioned by anyone (spare cells are just "S-CELLS", and the bays are drawn with shut doors, nobody visible) until the Commander opens a bay or A.E.G.I.S. order `S-0` discloses them. Once awake they need battery + oil upkeep and obey the **A.E.G.I.S. Command Terminal above the Commander**. Crew slang differs per person (golems, tin-heads, puppets, the units). Rules under "Story systems" and "The two Stewards". **They are two different minds and must never sound or act alike.**
   - The Command AI is named **A.E.G.I.S.** everywhere (code, UI, logs, Steward lore). The old name "M.O.T.H.E.R." is retired — never reintroduce it.
8. **Phase 2 is turn-based, Phase 1 stays real-time.** Phase 1 keeps its live 90-second scramble. Phase 2 has NO live clock: Morning A.E.G.I.S. terminal -> Breakfast briefing in the galley -> paused Planning -> END DAY / EXECUTE SHIFT resolves 4 watches, pausing on every event with a decision modal.
9. **The tank is a home, not a row of posts.** People wake in bunks, eat at the table, wash, relax and sleep in real places on Deck 2. The Commander's daily choices are about people (plates, showers, rest, promises) as much as stations. Tall walls carry built-in fixtures, but stations are NOT lined up against them: every deck is a non-rectangular plan with L, U and staggered clusters pulled into the room and loose gear in the foreground (v0.11). Lit wall fixtures must never read as windows.
10. **One UI language.** Every panel, button, slider and label comes from `UI/UiKit.cs` + `UI/CrtSkin.cs` (riveted steel frames, phosphor green text, amber for the thing you act on, blood red for alarms). Every screen-space UI tree hangs under a `UiRoot` (it carries the theme and the UI Scale; themes do NOT inherit through a `CanvasLayer`). Side panels stay 286-300px so they never cover the deck.
11. **Radio content is data.** Transmissions live in `data/radio/*.json` (schema in `data/radio/README.md`); never hard-code a broadcast in C#.
12. **Station layout: no clone blocks.** Every station is ONE hero piece (the scope, the core, the war table) among DIFFERENT supporting fixtures. Never stamp the same sprite on neighbouring cells, and never use a tile twice inside one station; the same goes for the fixture blocks along the two back walls. `Phase2/TankArt.cs` lists station cells one by one so each is a choice, and `Tests/LayoutTests.cs` fails the build if two neighbours match. A hero may be 2x2 cells (reactor core, cannon, torpedo rack: drawn once from the front cell, the other three are `TankArt.Covered`). Exempt: floor tiles and the low kerbs (a rail, not fixtures). Need a new neighbour? Add one in `tools/make_fixtures.py` (free) before spending PixelLab.
13. **All writing is data.** Orders, events, radio, sightings, hatch scenes, crew lines, replies and endings live in `data/` (language in `data/README.md`). Never hard-code a line of story in C#; C# only decides when something is asked for.
14. **Both roads stay open.** Obeying A.E.G.I.S. and defying it are both playable to the end; no single order, hatch opening or reply ends the run. Consequences are costs, flags and follow-ups, never an instant game over.
15. **People are posted to zones, not stations (v0.10).** The Commander picks a zone for each person (1-2 clicks); `AutoDuty` decides what they do there. Naming a station is an optional EMERGENCY ORDER for one day. Nobody goes to the hull hatch without one. Never bring back per-station assignment as the normal way to play.
17. **People before posts (v0.11).** Clicking a portrait opens that person's dossier; each talk subject works once a day per person. Nobody mentions the Stewards in talk, bios or flaws until `StewardsKnown` (DataCheck fails the build on it).
18. **Idle behaviour is only for show.** `Phase2/Patrol.cs` never rolls the simulation's dice, changes a stat or gets saved.
16. **Camera:** default zoom 1.5, hard zoom-out cap 1.25 (the tank must never shrink to an island in black space), and only the mouse wheel changes the zoom: switching decks keeps it exactly.
6. **Scripts stay modular, ~300–400 lines max.** Split by system (see map below) rather than growing a file.
7. Art follows the **Art contract** below, word for word.

## Script map
| Area | Files |
|---|---|
| Root / scene flow | `scripts/App.cs` (autoload: settings, theme, audio, CRT overlay, `App.Launch` NewRun/Continue, `GoTo(scene)`, F11), `scenes/MainMenu.tscn` + `UI/MainMenu.cs` (**the main scene**), `scripts/Main.cs` (`scenes/Main.tscn`: Phase 1 -> Phase 2 swap, continue from save, autosave, pause menu, game-over/restart) |
| Settings / saves | `Core/Settings.cs` (`user://settings.cfg`, applies display/FPS/audio/CRT at once), `Core/SaveGame.cs` (`user://savegame.json`, versioned), `Phase2/TankSave.cs` (Capture/Restore for sim, terminal, day cycle, briefing, radio), `Phase2/TankPersist.cs` (whole-tank Capture/RestoreFrom) |
| Audio | `Audio/AudioBuses.cs` (Master > SFX / Ambience / UI, made at runtime), `Audio/Synth.cs` (every sound, generated), `Audio/Sfx.cs` (`Play`, `Loop`, bus per sound), `Audio/Ambience.cs` (reactor hum + random hull groans per mood) |
| Iso + drawing | `Core/Iso.cs`, `Core/IsoDraw.cs` (shapes, labels, glows), `Core/Art.cs` (loads `assets/art/`, draws floor tiles, blocks, lying people, portraits) |
| Crew animation | `Core/Anim/Facing.cs` (SE/SW/NW/NE maths), `Core/Anim/CrewSheets.cs` (`CrewAction` enum, clip table, sheet lookup, mirroring), `Core/Anim/CrewAnimator.cs` (state machine, one per person as `CrewMember.Anim`), `Core/Anim/CrewDraw.cs` (draws sheets or the single-sprite fallback), `Phase2/CrewPoses.cs` (which pose on which anchor: stools, bunks, shower tray, cot, consoles), `Phase2/StewardLook.cs` (the Stewards' poses, eye colour, cold tint, dust and steam) |
| Grid + A* | `Core/DeckGrid.cs` (ASCII decks), `Core/Pathfinder.cs` (multi-deck A*, lift `L` cells link decks) |
| Items / carry | `Core/Items.cs` (Small 1 / Medium 2 / Large 3), `Core/CarryInventory.cs` (6 slots) |
| Crew | `Core/CrewMember.cs`, `Core/Needs.cs` (Share, CareKind, ShiftKind, Activity), `Core/CrewRoster.cs` (Commander + 5 crew + 2 Stewards), `Core/GameState.cs` (banked loot, ABANDONED flags) |
| Phase 1 | `Phase1/ShipLayout.cs`, `ShipScene.cs` (90s timer, movement, [E] wake/grab, hatch banking), `ShipRenderer.cs`, `ShipHud.cs` |
| Phase 2 | `Phase2/TankLayout.cs` (3 deck plans, `BackWall`/`LeftWall` fixture letters, `TallWall`), `TankScene.cs` (deck toggle, keys, drawing), `TankStations.cs` (every station: access cells, hero, effect), `TankDressing.cs` (cables, coamings, core light, stools, chairs, shower curtains), `TankTags.cs` (station tags that never overlap, full text on hover), `Gunnery.cs` (cannon, bolters, torpedo, magazine, suits), `CareBook.cs` (shower / rest / med slots), `Patrol.cs` (rounds and idle inspection), `CrewFile.cs` (whose dossier is open, talking), `TankOrders.cs` (the other half of `TankScene`: select, emergency orders, radio, periscope, hatch, bays), `TankDuty.cs` (zones on the deck: SetZone, SwapZones, StandDown, Replan, rounds), `AutoDuty.cs` (who holds which post each watch), `DeckCamera.cs` (zoom limits, pan, framing), `StewardMinds.cs` (how CANTOR and WARDEN differ), `TankRenderer.cs`, `DayCycle.cs` (Morning -> Planning -> Resolving/Event state machine; `Interrupt` opens a card during planning), `TankSim.cs` (per-watch power/noise/heat/hull/stores), `Stewards.cs` (dormant -> docile -> watchful -> interfering -> rogue), `DailyLife.cs` (shifts, needs, plates, care slots, quota audit, promises, theft), `TankRoutine.cs` (where people physically go each watch), `Briefing.cs` (who raises which topic), `TankArt.cs` (which art tile goes on which floor, wall and station cell), `Threat.cs` (contacts, thuds, firing), `RadioSet.cs` (tuning, lock-on, emission cost), `RadioData.cs` (loads `data/radio/*.json`), `Periscope.cs` (battery, bearing, focus, sightings), `HullHatch.cs` (listen, confirm, open, what is outside), `SimEvents.cs` (contact / impact / reactor cards), `GameEvent.cs`, `AegisTerminal.cs` (morning traffic, the day's order Obey/Defy/Defer, abandoned-crew comms, endings) |
| Story engine | `Phase2/Story/StoryState.cs` (flags, alignment, schedule, dossier, grudges, sealed stations; all saved), `Conditions.cs` (`requires`), `Effects.cs` (`effects`), `StoryLinks.cs` (tokens, alignment shifts, who is expendable or at odds), `StoryData.cs` (orders, events, Steward acts, endings -> decision cards), `StewardData.cs` (loads `data/stewards/`), `CrewVoices.cs` (topics, lines, requests, abandoned scripts, bios), `CrewTalk.cs` (dossier talk subjects, `TalkBook` with the daily cooldowns), `DataCheck.cs` (validates every data file), `Core/DataFile.cs` (JSON loading) |
| Story data | `data/aegis/` (50 orders, 80 events, 16 Steward acts), `data/stewards/` (two personalities, 18 zone acts, 13 overheard conversations), `data/radio/` (51 intercepts), `data/scope/` (30 sightings), `data/hatch/` (14 openings, 12 things to hear), `data/crew/` (30 topics, 9 voices with bios and talk lines, 11 talk subjects in `talk.json`), `data/story/` (11 endings). Guide: `data/README.md` |
| UI | `UI/CrtSkin.cs` (palette, fonts, procedural frames/keys, shared `Theme`), `UI/UiKit.cs` (Panel, Card, Label, Button, HardKey, Slider, Bar, `UiRoot`, `Lamp`), `UI/CrtOverlay.cs` + `shaders/crt_overlay.gdshader` (scanlines/flicker over everything), `UI/CrtBezel.cs` (terminal casing: rivets, LEDs, grille), `UI/MainMenu.cs`, `UI/OptionsPanel.cs` (Display / Audio / Controls), `UI/PauseMenu.cs` (Esc), `UI/DeckSchematic.cs`, `UI/TankHud.cs` (planning controls), `UI/TerminalOverlay.cs` (A.E.G.I.S. dot-matrix printout + OBEY/DEFY/DEFER hardware keys), `UI/RadioPanel.cs` + `UI/RadioDial.cs` (tuner and COMMS LOG / DOSSIER), `UI/PeriscopePanel.cs` + `UI/PeriscopeView.cs` (viewport modal: reticle, grain, silhouettes drawn in code), `UI/BriefingPanel.cs` (breakfast), `UI/CarePanel.cs` (crew care sheet), `UI/DutyPanel.cs` (Duty Board: zones, swaps, emergency orders), `UI/DossierPanel.cs` (personnel dossier and talk), `UI/EventModal.cs`, `UI/CrewBar.cs` (U-boat crew strip with one-click zone keys), `UI/RadarDisplay.cs` |
| Tests | `Tests/SmokeTests.cs` (carry/layout/Phase 1), `Tests/DataTests.cs` (runs `DataCheck`), `Tests/LayoutTests.cs` (no clone blocks), `Tests/OverhaulTests.cs` (deck shapes, guns, talk), `Tests/DossierTests.cs` (portrait clicks, tags, card widths, rounds, through the real scene), `Tests/StoryRig.cs` + `Tests/StoryTests.cs` (scene-less runs: data language, discovery, Steward escalation, follow-ups, obey-all vs defy-all, hatch, voices over many days, endings), `Tests/DutyTests.cs` (zones, reactor crisis, emergency orders, camera), `Tests/StewardMindTests.cs` (CANTOR against WARDEN), `Tests/SceneStoryTests.cs` (periscope and hatch through the real scene), `Tests/TankSmokeTests.cs` (day loop, Tab cycling, sealed bays), `Tests/DailyLifeTests.cs` (briefing, plates, care, shifts, promises), `Tests/MenuTests.cs` (settings, display, audio buses, menu -> Phase 1; runs on the real menu first), `Tests/InfraTests.cs` (pause, radio, save/load round trips), `Tests/BalanceProbe.cs` (plays a sensible week), `Tests/CrewAnimTests.cs` (facings, state machine, fallback, poses through real orders), `Tests/CrewAnimPreview.cs` (every action and facing side by side, `scenes/CrewAnimPreview.tscn`, F6), `Tests/LivingShots.cs` (staged crew-pose screenshots), `Tests/StewardAnimTests.cs` (sheets, dormant -> boot -> idle, eye per stage, sealed bays through the real scene), `Tests/StewardShots.cs` (Steward screenshots, `--shots=DIR --stewards-only`; `--zones-only` stops after the Duty Board, `--all-aboard` boards all nine), `Tests/AnchorPreview.cs` (style reference room, `scenes/ArtAnchors.tscn`), `Tests/ScreenshotTool.cs` |

## Phase 2 day loop
1. **Morning terminal** (full-screen): status, overnight log, morning traffic (consequences that came due, what the Stewards did, end states reached), distorted abandoned-crew comms, today's order -> OBEY / DEFY / DEFER (defer once; each order writes its own cost). Must be answered. One order a morning: scheduled follow-ups first, then fixed days, then a weighted draw from what fits.
2. **Breakfast briefing** (`DayPhase.Briefing`): crew wake in their bunks (day 1: under the hull hatch), pass the kitchen for coffee and gather at the Deck 2 dining table. Every surviving crewmate says one CONCERN / COMPLAINT / SUGGESTION / OPINION / REQUEST / REACTION, picked by score from needs, resentment, belief, grudges, overnight events (radio, periscope, hatch, Steward acts, rescue), the alignment track and today's order answer; topics avoid repeating and each person has their own words for each topic. The morning after the Stewards are found, everyone reacts to that and nothing else. Reply with `1`-`4` or click. Many replies are **promises**, checked at lights out (kept +8 trust, broken -12 trust +10 resentment). Leaving someone unanswered: -4 trust.
3. **Planning** (paused): the **Crew Care & Rations** sheet opens first (`C` toggles). Per person: food and water NONE / LOW (1/2) / NORM (1) / XTRA (1 1/2), shift DAY / NIGHT / DOUBLE. THREE SHOWER, two REST and one MED slots per day for the whole crew. Then zones if you want them changed (Duty Board `Z`, or the keys on each card), Silent Running, Steward upkeep, talking to people (click a portrait, or `F`), radio (`T`), periscope (`V`), comms log (`L`), **END DAY** (`Enter`). With nobody selected, clicking the radio, scope, hull hatch or a bay uses it in person.
4. **Resolution**: 4 watches (0600/1200/1800/0000). `AutoDuty` re-plans every watch; on-shift crew stand at their post or walk their rounds; off-shift crew eat, wash, relax, get treated and sleep on Deck 2. Events pause on a modal: contacts, impacts, reactor spikes, at most one story card a day (a scheduled one, else an ambient one on about 45% of days) and abandoned-crew broadcasts.
5. **Lights out**: plates issued, care applied, promises settled, quota audited, thefts happen, next morning.

### Zones and auto-duty (v0.10)
| Zone | What people do there by themselves |
|---|---|
| Deck 1 COMMAND & WATCH | radar, scope, radio, terminal, war table, by urgency (a close contact puts the scope first). With a contact out there: cannon, magazine and the bolter on its side. On a quiet day the loader packs shells |
| Deck 2 HABITAT & CARE | kitchen when stores run short, medbay when somebody is hurt, otherwise rounds (a tidy deck: -1 stress a watch for everyone) |
| Deck 3 ENGINEERING & HULL | rounds while the core is cool (halves the heat drift), core from heat 45, coolant from 65. **Heat 80 = crisis: every engineer goes, off shift or not, at a run** ("called out"). Torpedoes and belly gun when something is close, suit filters when they are spent |
| OFF DUTY / REST | bunk, food, wash, tapes, in the order the body needs them |
- `AutoDuty.Need` scores each post 0-100 and `Skill` picks the person (3 = their trade). 90+ wakes somebody resting. Resentment >= 85 will not work. A `station:` promise raises that post to 80.
- Three ways to post someone: the 1 / 2 / 3 / OFF keys on their card (1 click), person then deck (2 clicks), or the Duty Board (`Z`), where SWAP trades two people and their shifts in one click. Zones stay as set from day to day.
- **Emergency order:** Shift+click a station, or the row at the bottom of the Duty Board. Beats the zone, shown in red, lapses at lights out (`CrewMember.Forced`). The only way to the hull hatch (hull repair).

### Rounds and idle inspection (v0.11)
People on rounds, and in planning also those holding a post or resting (three posted people away at once at most), walk to a nearby gauge, locker, rack or pipe, work at it, stop to read it, sometimes look over their shoulder (more when stressed), then move on. `InspectSpots` finds the places from the deck plan. They keep to their own zone's deck; an emergency order, a core crisis or a contact outside sends them straight back. From WATCHFUL up a Steward would rather stand two tiles away and stare at somebody.

### Dossier and talk (v0.11)
Click a portrait (or `F` with somebody selected). Open in planning and while a watch resolves; talking is for planning. Subjects: how are you, the Stewards (once found), this morning's order, what is outside, and reassurance OR a stern order (one shared turn). Each once a day per person (`TalkBook`, saved). Lines come from `talk` in the person's own file and turn on their strain, trust, resentment, belief, today's answer and what has been heard or seen. Effects stay small (1-7 points). Stewards have four subjects of their own that change from INTERFERING up.

### Gunnery and CBRN (v0.11)
| Station | Rule |
|---|---|
| MAIN CANNON (Deck 1) | the gun fires with the scope OR the breech manned. Hit chance: scope 55%, breech alone 40%, both 75%, war table +25, magazine +10, cap 95 |
| MAGAZINE | on a quiet watch packs 4 AMMO into 1 SHELL, once a day |
| PORT / STARBOARD BOLTER | bearing 180-359 / 0-179. Manned with ammo: pushes a contact inside range 60 back each watch, hull impacts 6 instead of 12 |
| BELLY GUN (Deck 3) | halves impacts from any side |
| TORPEDO RACK | impact card only: 2 shells, 85%, no scope or radar needed, very loud, hull -3 |
| MASKS & SUITS | filters last 3 days and halve radiation; servicing them takes a watch |

An impact card also offers RAKE IT WITH THE BOLTERS (1 ammo, 60%).

### People rules
- Needs 0-100: Hunger, Thirst, Fatigue (high = bad), Hygiene (high = good). Per day: hunger +35 -40 x share, thirst +45 -50 x share. Hunger or thirst >= 70 costs health.
- **Everyone sees every plate.** Resentment grows with the gap to the best plate (x1.5 if the Commander's is best, x1.5 for Paranoid crew); the favoured gain trust. Equal hardship causes hunger but no resentment. Stores running short cut all plates equally.
- Resentment >= 70: rations go missing overnight. >= 85: refuses posts (will still rest).
- DAY = watches 1-2, NIGHT = 3-4, DOUBLE = all four (very tiring; loses the last watch if given a care slot). Stewards work all four, and never use living spaces.
- A.E.G.I.S. 7-ALPHA obeyed = food quota 75% for 3 days: the Commander chooses who goes short. Over quota -8 compliance per day, within +2.
- 0 health = dead: no plate, no post, no voice.

## Crew animation (v0.7, all nine people since v0.10)
- **Actions** (`CrewAction`, shared by everyone): IDLE, WALK, OPERATE_STATION, SIT, EAT_DRINK, SLEEP, SHOWER. `CrewPoses.For` reads where someone is, their `Activity` and their post, and returns a `CrewPose` (action, facing, anchor, lift). `CrewAnimator.Tick` plays it. Drawing only: the simulation never reads it and saves hold only the facing.
- **Facings** follow the grid: SE = +x and SW = +y (front views), NW = -x and NE = -y (back views). People at a station face the station block next to their access cell; that is worked out from the deck map, never typed in.
- **Walking** advances by distance covered (`TilesPerCycle` 1.6), never by time, so feet do not slide at any speed. Blocked = stands still.
- **Sheets:** `assets/art/people/<id>/<idle|walk|operate|sit>_<se|ne>.png`, one row of 96x96 frames, feet at (48,77), hips at (42,71) front / (43,72) back. `sit` = 9 frames: 0-2 sitting down, 3-8 mug loop, 8 at rest. `sleep.png` = 128x128 frames of the person IN their own bunk (it replaces that bunk's two blocks while they sleep). Optional `_sw` / `_nw` sheets win over mirroring, for anyone who is not symmetrical: **Brandt** (shoulder plate, chest strap) and **Tanaka** (satchel) have them; pivots are measured on the right-hand sheets and `CrewDraw` flips the X for a native left-hand sheet.
- **Fallback:** any missing sheet falls back, action by action, to the approved single sprite (bobbing walk, head and shoulders above a seat, laid flat to sleep). Adding a person = dropping their files in their folder and running `--import`; no code.
- **Anchors:** every seat cell has its own stool (`CrewPoses.Seats`, no two alike); the first nine and the nine bunks belong to a person. The shower is a low tray with a curtain and steam. Seated people behind the table sort behind it, people in front sort in front.
- **Pacing changed with it:** walk 3 tiles/s, shift change 7, each watch shown for 2.4 s (were 4, 12 and 1.6), so walks can be seen.
- **Character ids (PixelLab):** Hale `3954a7c4`, Okafor `c7b080db`, Brandt `3e7f2b06`, Reyes `c41b2f6e`, Tanaka `56a2c1bd`, Volkova `a37346ac`, Pereira `773a4791`, Novak `9bed3d25`, Kessler `e482d9cd`.
- **Packing:** `tools/pack_crew.py` turns the unzipped characters into sheets. **Sleep sheets:** edit an EXISTING sleeper (with the blanket recoloured) into the new face; editing an empty bunk cut the body off.
- **Recipe for the next person:** `rotate_image` from the approved sprite padded to 88x88 at offset (12,14), `direction: south-east` (use results 0 = SE, 2 = NE) -> `create_character` v3 import with all eight views -> `walking-8-frames`, `idle breathing`, then custom skeleton poses for operate and sit -> `edit_image` on their bunk for sleep, `animate_image` for breathing. About 30 generations (44 with native left views). Bunk edits can be batched four to a call. A sheet that comes back smaller than 96 (Okafor's idle NE was 92) is padded to 96, centred. **Name no furniture in a motion prompt** ("console" and "seat" got a desk and a wooden chair drawn in): say "gestures with both empty hands held forward" and "squats low, drinks from a small mug".

## Steward animation (v0.9)
- **States** (`StewardLook.Pose`): DORMANT (switched off or flat battery: folded in the bay, eye dark, cold tint, dust), BOOT (about 3 s, amber eye stutters, dust falls, vents), IDLE (hydraulic sway, steam puff), WALK, OPERATE_STATION (stiff arm work), MENACE (looming, red eye; replaces idle from INTERFERING up). Any change out of DORMANT except straight to WALK plays BOOT first.
- **Eye:** body sheets are packed with the eye OFF; `<sheet>_eye.png` is the lens and halo in white, tinted by `CrewMember.Anim.Eye`: clear = off, amber stutter = booting, green = DOCILE, amber = WATCHFUL, red = INTERFERING / ROGUE, flicker = battery under 15. The HUD portraits (`portrait_<id>_eye.png`) use the same colour. Never bake a lit eye into a sheet.
- **Sheets:** `people/steward1/` (CANTOR) and `people/steward2/` (WARDEN): `idle walk operate menace` x `se sw ne nw`, 8 frames of 96x96, nothing mirrored; `slump.png` (SW only) is one clip used both ways: forwards = powering down, backwards = boot, frame 7 = dormant. `dust.png` lies over the dormant frame.
- **Tell them apart:** CANTOR = flat cylinder head, tall chimney and tanks. WARDEN = domed diver's helmet, olive plate, red shoulder bands, coiled hoses.
- **Pace:** 2 tiles/s, 1.3 tiles per walk cycle (people: 3 and 1.6), so the stomp is slow and heavy.
- **Bays:** `props/steward_bay_a|b.png` open, `_sealed` until `StewardsKnown`; two different doors, no clones. A docked Steward stands 0.44 tile back into its bay, facing out.
- **Rebuild:** `tools/pack_stewards.py <cantor folder> <warden folder>` turns the unzipped PixelLab characters into sheets, eye layers and portraits. CANTOR `5b6c4595`, WARDEN `889b1aa9`.

## The two Stewards (v0.10)
Somebody above A.E.G.I.S. put two units in each of twelve hulls to compare two ways of controlling a crew, and told nobody, A.E.G.I.S. included. Both are flagged `COMPARATIVE TRIAL`. Clues: bay nameplates, order `T-1` ("there is no trial"), `T-2`, the chart (`trial_chart`), four intercepts in `data/radio/trial.json`, overnight talk on the terminal, Kessler, ending `failed_trial`.
| | CANTOR (`steward1`, Model C) | WARDEN (`steward2`, Model W) |
|---|---|---|
| Control | by the letter: "I AM A MACHINE. I EXECUTE DIRECTIVES." | by intention: decides what you meant |
| Voice | CAPITALS, flat, always true | ordinary case, kind, edits the record |
| Work | takes its zone's posts in list order, whatever is happening | the most urgent post; from INTERFERING the least useful one |
| Stage | exactly the Steward stage | some mornings one stage further on (`StoryState.WardenDrift`) |
| Danger | carries out harmful orders exactly | hides 15 heat on the core gauge in ENGINEERING (`TankSim.GaugeHeat`: HUD and engineers read the lie) unless CANTOR is posted there too; sets people against each other |
| People near it | +stress from day one, never worse than itself | calming at first, then not |
`StewardMinds.cs` holds the rules, `data/stewards/` the words. Under 25 battery an obedient unit docks itself.

## Story systems (v0.6)
- **Compliance vs Alignment.** Compliance (0-100) is what A.E.G.I.S. thinks of you: it drives supply drops and the Stewards. **Alignment** (-100 to +100, HUD "STANDING") is where the Commander's choices lead: +25 = WITH THE SYSTEM, -25 = DEFIANT. As it moves the crew take sides by belief (`StoryLinks.Lean`). Orders, radio, crew lines and endings test `track:system` / `track:defiant`.
- **Consequences** travel as flags and schedules: an answer sets `obeyed_<id>` / `defied_<id>` / `deferred_<id>`, its effects can schedule an order or event 1-3 days on, and anything can require those flags. `proof_*` flags count evidence that A.E.G.I.S. lies.
- **Stewards.** Offline in the sealed bays until found. Opening a bay (click it on Deck 3) gives WAKE THEM / LEAVE THEM DORMANT / CONFRONT A.E.G.I.S.; order `S-0` (day 4) discloses them otherwise. Flags: `stewards_discovered`, `stewards_activated`, `stewards_left_dormant`, `confronted_aegis`. Awake, their stage follows Compliance minus Pressure, **one step per morning** so the next stage is always visible coming: >= 40 DOCILE, < 40 WATCHFUL (log entries, reports on the crew), < 30 INTERFERING (stores, sabotage), < 20 ROGUE (refuse the Commander, seal one station a day: click it to deal with it). Left dormant, A.E.G.I.S. starts them itself from day 4 once it would have them interfering. Pulling the control cable (`stewards: cut`) makes them the Commander's for good.
- **Periscope** (`V`, or click the scope with nobody selected; planning only). Raising costs 8 battery and 4 noise; turning drains a little; resolving a shape costs 16 battery and 2 noise. Hold a shape in the reticle about 1.5 s (faster with someone posted at the scope) and it is filed in the dossier beside A.E.G.I.S.'s claim. Three new shapes a day; the radar contact and false returns can be looked at directly. Recharges 60 a night, 15 in Silent Running.
- **Hull hatch** (click it with nobody selected). LISTEN is free. CRACK THE HATCH asks for confirmation and lists the price: cold +40, hull -3 (-7 if welded), noise +20, compliance -12, alignment -8, Steward pressure +6, and order `44-BREACH` next morning. Once a day, needs hull > 15, never ends the run. What is outside comes from `data/hatch/` by priority: a rescue while someone is out there, then proof, salvage, traders.
- **COMMS LOG / DOSSIER** (`L`): every order, intercept, sighting, hatch opening and end state as a page, with what A.E.G.I.S. says set against what was seen.
- **Abandoned crew** plead, then rage, then turn paranoid with the days outside: on the morning terminal, breaking into a watch, and on their own suit frequency (93.3-100.2 MHz). They name the people aboard and can paint false radar contacts. They can be brought in through the hatch.
- **End states** (`data/story/endings.json`) are reached, flagged `end_<id>` and filed, but never stop the game; the last one reached is the epilogue when the run is finally lost.

## Menu, options, saves
- **Flow:** `MainMenu` (NEW RUN / CONTINUE / OPTIONS / QUIT) -> `App.Launch` -> `Main.tscn`. NEW RUN goes straight to Phase 1. CONTINUE is lit only when `SaveGame.HasValidSave` (right version, parses, has a tank).
- **Options** (same panel from the menu and from Pause): resolution, window mode (Fullscreen / Borderless / Windowed), VSync, FPS lock (30/60/120/144/Uncapped), CRT on/off + scanline and flicker sliders, Master/SFX/Ambience/UI volumes, key list, camera pan and zoom speed, UI Scale, RESET TO DEFAULTS. Every change applies and writes `user://settings.cfg` at once. Fullscreen modes use the monitor's own resolution; the resolution list sizes the window.
- **Saves are Phase 2 only.** Autosave at the start of every day; SAVE GAME in the Pause menu during morning, breakfast or planning (refused while a watch is resolving). The file (version 4; older saves are refused) holds suit filters, the packed shell, who was talked to today, zones and emergency orders, day, phase, deck shown, crew and Steward stats and posts, stores, A.E.G.I.S. flags and compliance, the whole story state (alignment, flags, schedule, dossier, grudges, Steward stage and pressure, sealed stations, used orders and events), periscope battery and the day's shapes, the day's hatch use, promises, abandoned crew, contacts and the RNG seed, so a loaded run rolls the same dice as an uninterrupted one. Game over deletes nothing; NEW RUN overwrites at the first morning.
- **Adding state?** Put it in the matching `Capture`/`Restore` in `TankSave.cs` and extend the round-trip check in `InfraTests.SaveLoad`. Promises are stored as rule strings (`food`, `water`, `care:<Kind>`, `station:<id>`, `docked`, `lights`), never closures. Bump `SaveGame.Version` when the shape changes.
- **Sounds:** add to `Synth.cs` with a bus; UI clicks/printer/radio -> UI, world events -> SFX, hum/groans -> Ambience.

## Radio / comms console (Deck 1, right of the radar)
Open with `T` or the RADIO button during planning, or click the console with nobody selected. Dial 88.0-148.0 MHz (A/D or arrows, Shift = fine, wheel, drag). Static fades into the carrier as the signal meter rises; holding a signal >= 0.7 for about a second **locks** it, prints the message and files it in the dossier (`L`), which persists across days. Weak signals (< 0.7) only lock with someone posted at the radio (x1.25 gain). Each lock adds noise +3 / heat +1 and sweeping adds a little (capped at +15 noise per day): heat lands at once, the noise carries into that day's watches. Dead in Silent Running. Transmissions are gated by day and by any `requires` test, and apply their effects once; locking one sets `heard_<id>`. 51 are written: A.E.G.I.S. beacons and number codes that cross-reference orders, six other hulls, strangers, and the abandoned-crew scripts (`"cast": "abandoned"`, suit band 92.8-100.8 MHz kept free).

## Station rules (per watch)
Radar unmanned/silent = blind (blind contacts are just hull scrapes) · Scope AND cannon unmanned = cannot fire · Kitchen/replicator manned = 1 puck -> 2 rations · Reactor unmanned = +12 heat (+5 silent), manned -12, coolant station -12 more (-5 coolant); crossing 85 raises REACTOR SPIKE · Hull hatch manned = +5 hull · Silent Running = power 15, noise 5, radar/guns dead, cold +25 · Medbay manned = worst-off person +15 health (0.25 medkit) · Bunks / washroom / dining / downtime corner can be assigned as a rest day · Steward bays read SEALED BAY / NO RECORD until opened · Hull hatch reads FORBIDDEN · A station a rogue Steward sealed takes no post that day · Contacts close in by noise; within 15 range = HULL IMPACT (-12 hull).

## Build & verify (Linux container)
```bash
# one-time toolchain: Godot 4.8 mono at /opt/godot (symlink `godot`), dotnet-sdk-10.0, export templates in ~/.local/share/godot/export_templates/4.8.stable.mono
dotnet build                                            # compile C#
godot --headless --path . --import                      # first run only
godot --headless --path . -- --smoke                    # all checks (data validation, layout, story runs, then the menu, NEW RUN and the scene checks), exit code 0 = pass; uses user://smoke_* files, never the real settings or save
python3 tools/make_fixtures.py                          # only when adding supporting fixtures: rebuilds the free props from art already owned (needs Pillow), then re-run --import
xvfb-run -s "-screen 0 1600x900x24" godot --path . --rendering-driver opengl3 -- --shots=/tmp/shots   # screenshots
godot --headless --path . --export-release "Windows Desktop" build/windows/IronCoffin.exe          # only when asked
```
**Testing workflow (updated 2026-12-21): the user tests directly in the Godot editor from `main`. Do NOT compile or package Windows `.exe` / `.zip` builds unless explicitly requested.** If one is requested, ship the exe with its `data_IronCoffin_windows_x86_64` folder (C# needs it). `build/` is git-ignored.

### Play from the Godot editor (Windows)
Needs **both**, or C# scripts cannot load:
- **Godot 4.8 .NET edition**: `Godot_v4.8-stable_mono_win64.zip` (https://github.com/godotengine/godot/releases/tag/4.8-stable). Extract the whole zip and keep the `GodotSharp` folder beside the exe. The standard `Godot_v4.8-stable_win64.exe` cannot run C#.
- **.NET 10 SDK x64** (https://dotnet.microsoft.com/download/dotnet/10.0). The *Runtime* alone cannot compile. Check: `dotnet --list-sdks` prints a `10.0.x` line. Restart Godot after installing.

Launch:
1. Get the latest `main` (GitHub > Code > Download ZIP, then extract; or `git pull`).
2. Run `Godot_v4.8-stable_mono_win64.exe` > Import > pick the `project.godot` that sits beside `IronCoffin.csproj` > Import & Edit.
3. Press **F5** (Play). Godot compiles the C# itself, then opens the main menu (`res://scenes/MainMenu.tscn`); NEW RUN -> Phase 1. Standing in the DROP HATCH at 00:00 (or pressing `Enter` there) leads to Phase 2.

| Error | Cause |
|---|---|
| `No loader found for resource: res://scripts/Main.cs` / `referenced non-existent resource` | Standard Godot opened; use the .NET edition. The file is NOT missing or miscased. |
| `Cannot instantiate C# script because the associated class could not be found` | C# not compiled: install the .NET 10 SDK, restart Godot, press F5, read the MSBuild tab. |

## Controls
Everywhere: `Esc` pause menu (resume, save, options, quit to menu) · `F11` fullscreen.
Phase 1: WASD/Arrows sprint · `E`/click grab or bark orders · step into DROP HATCH to bank · `Enter` in hatch seals early.
Phase 2: breakfast `1`-`4` reply, `Enter` when all answered · `C` crew care sheet · click a portrait or `F` dossier (`1`-`6` talk, left / right next person, `Enter` closes) · `T` radio (A/D tune, Shift fine) · `L` comms log / dossier · `V` periscope (A/D turn, Shift slow, drag the glass) · `1`/`2`/`3`, Up/Down or `Tab` / `Shift+Tab` (next / previous deck, wraps) · `Z` duty board · click crew/card, then click a deck = post to its zone · Shift+click a station = emergency order for today · with nobody selected, click the radio, scope, hull hatch or a bay to use it · `Space` Silent Running (planning) · `Enter` close terminal / END DAY · `1`-`3` pick event options · WASD pan · wheel zoom · RMB deselect · `R` restart after game over. Firing happens through event choices.

## Art contract (LOCKED)
References: Ron Cobb / *Alien* Nostromo (padded roll corridors, octagonal pressure doors, concentric relief panels, dense switch and cassette boards, louvred light strips, amber MOTHER room, cluttered mess table), hypersleep pods, reactor piping, Fallout-style riveted HUD frames. Take shapes and mood, never copy logos or film props one to one.

**Projection:** everything on the 64x32 diamond. Floors: `create_tiles_pro` isometric, `tile_size 64`, `tile_view_angle 30`, `tile_depth_ratio 0`. Walls: same plus `tile_height 96`, `tile_depth_ratio 1` (block 64x96: cap y 0-32, footprint centre at 32,80). Characters: `create_image_pro` 64x64, facing lower right, feet near (32,58). Always pass the palette for tiles.

**Palette "Iron Coffin":** `#0a0a0b #16181a #24282a #363b3d #4b5152 #666c6a #858a84 #a9aca0 | rust #3a1d14 #5e2f1c #8a4726 #b0653a | amber #6b4414 #a86a1c #d9952e #f2c45a | CRT #0f2a18 #1f5a30 #3fa356 #8be08a | blood #3a0d0e #6e1718 #a52522 | olive #2f3423 #4b5235 #6f7750 | brass #5a4a2c #8a7443 | bone #cdbf9c | cold steel #2b3a48 #46586a`

Paste the blocks verbatim, then add the subject.
- **[STYLE]** Grimdark cartoon pixel art, thick black ink outlines, 2:1 isometric, heavy industrial detail, desaturated Nostromo greys, oxidized rust, oil-slick black, bruised amber lamps, CRT phosphor green, dried-blood red strobes.
- **[FLOOR]** 2:1 isometric diamond floor tiles seen from above, flush and flat, no raised objects.
- **[WALL]** 2:1 isometric tall wall blocks, flat top cap and two visible side faces, everything built flush INTO the wall faces, both faces show the same fixture.
- **[SHIP]** Lived-in 1979 Nostromo spaceship bulkhead, ten years idle, chunky moulded off-grey panels gone dirty: padded rolls, octagon relief, open lockers with discarded gear, taped photos and notes, tangled cables, stacked crates, shelves of mugs, trays, tapes and manuals.
- **[TANK]** Windowless war-tank interior bulkhead, dark soot steel and olive drab, heavy vertical ribs and bolts, thick riveted steel wall cap, oil streaks: recessed lockers, coolant pipes and valve wheels, fuse panels, gauges, CRT sub-monitors, bolted bunks, vents. No windows.
- **[CREW]** Full-body game sprite of ONE person, adult realistic proportions, small head, long legs, 2:1 isometric game view from above at 30 degrees, body turned three-quarters toward the lower right, thick black ink outline around the whole silhouette, weathered boiler jumpsuit, oil stains, tired hard face, clear readable silhouette.
- **[STEWARD]** Hulking industrial synthetic worker, bolted heavy frame of muted brass and dull steel, boxy riveted torso, clamp hands, oil leaking at the joints, small cylinder head that is one round glowing CRT phosphor green eye, battery pack and cables on its back, standing too still.
- **[NEGATIVES]** Not front-facing, not orthographic, no side view, no side-scroller cutaway, no perspective distortion, no clean white sci-fi minimalism, no floating or ungrounded props, no bare perimeter walls, no windows, not chibi, not cute, no text, no logo.

**Asset layout (`assets/art/`):** `ship_floor/`, `tank_floor/` (64x64, diamond centred), `ship_wall/`, `tank_wall/` (64x96 blocks; `low.png` is the 12px kerb used on the two camera-side walls so rooms stay open), `props/` (64x64 full-height machines, 64x52 low furniture cut down from 64x64 blocks), `items/<item id>.png` (Phase 1 loot: small 32px, medium 48px, large 64px sources), `people/<id>.png` (64x64) and `people/portrait_<id>.png` (128x128, shown at 64). Multi-cell furniture is one block per cell (`bunk_head`/`bunk_foot`, `pod_head`/`pod_foot`); 2x2 heroes are one 128px-wide file. `chair_*.png` + `chair_*_back.png` are 32x48, ground at (16,38), the back drawn over whoever sits.

**Fonts (free, SIL OFL, licences beside them in `assets/fonts/`):** Share Tech Mono for all text, Michroma for big titles. UI frames, keys, rivets and LEDs are painted in code from the palette above.

Rejection rules learned so far: for a new portrait pass the Reyes portrait as the style image and the person's sprite as the reference image; stencil/warning-sign prompts come back as garbled lettering (ask for icons only); crew without "adult realistic proportions, not chibi" come back big-headed; pass an approved sprite as `style_image_url` (outline, detail, shading) for every new character.

## PixelLab log
Plan: 5,000 generations per month, resets 2027-01-20. Tools charge per call, not per candidate.
| Date | Asset | Tool / id | Gens | Left | Verdict |
|---|---|---|---|---|---|
| 2026-12-21 | Ship floor, 16 tiles | tiles_pro `3c2a8bf3` seed 4101 | 10 | 4339 | Anchor, all kept |
| 2026-12-21 | Ship wall v1, 16 blocks (before references arrived) | tiles_pro `dff0f21f` seed 4102 | 15 | 4324 | Anchor, 13 kept |
| 2026-12-21 | Crew sprite v1, 16 options | image_pro `610f8350` seed 4103 | 10 | 4314 | Rejected: chibi heads |
| 2026-12-21 | Steward sprite, 16 options | image_pro `d646cbab` seed 4104 | 10 | 4304 | Anchor, option 11 |
| 2026-12-21 | Ship wall v2, 16 blocks (from references) | tiles_pro `920405d3` seed 4112 | 15 | 4289 | 3 kept (padded rolls, octagon panel, cassette drawers), caps replaced with v1's |
| 2026-12-21 | Tank floor, 16 tiles | tiles_pro `be286f27` seed 4105 | 10 | 4279 | Anchor, all kept |
| 2026-12-21 | Tank wall, 16 blocks | tiles_pro `ebee546b` seed 4106 | 15 | 4264 | Anchor, 15 kept (garbled stencil dropped) |
| 2026-12-21 | Crew sprite v2, 16 options | image_pro `d8ba24c9` seed 4113 | 10 | 4254 | Anchor, option 15 (Lupe Reyes) |
| 2026-12-21 | Crew portrait 128px, 4 options | image_pro `b205c838` seed 4107 | 10 | **4244** | Anchor, option 2 (Lupe Reyes) |
| 2026-12-21 | Station machines, 16 blocks 64x64 | tiles_pro `c3f7505b` seed 4201 | 15 | 4229 | All kept (`props/`) |
| 2026-12-21 | Furniture, 16 blocks 64x64 | tiles_pro `b7c51996` seed 4202 | 15 | 4214 | All kept, 14 cut down to low height |
| 2026-12-21 | Crew sprites: Hale, Okafor, Brandt, Tanaka, Volkova (16 options each) | image_pro `f206de9b` `845b477c` `971ef15d` `5d4dc9d2` `4ebfdc98` seeds 4211-4215 | 50 | 4164 | Options 0, 3, 8, 1, 9 |
| 2026-12-21 | Crew portraits 128px, same five (4 options each) | image_pro `6f511269` `cfba82fe` `e66c7cee` `5605d6df` `0b9cb222` seeds 4221-4225 | 50 | **4114** | Options 0, 2, 2, 1, 1 |
| 2026-12-21 | v0.6 supporting fixtures: 12 half-height cabinets, 12 personal bunk blocks, table tops, periscope, reactor tower (34 files) | `tools/make_fixtures.py`, cut and painted from owned art | 0 | **4114** | All kept |
| 2026-12-21 | Hale: 8 views from her approved sprite | rotate_image `82edc4f4` seed 4301 | 1 | 4113 | SE and NE kept, left side mirrored |
| 2026-12-21 | Hale: character import `3954a7c4` | create_character v3 | 0.25 | 4112.75 | Used for all skeleton clips |
| 2026-12-21 | Hale: operate loop, SE and NE, first try | animate_image `d3b7f96f` `34f357ab` seeds 4311-4312 | 2 | 4110.75 | Rejected: arms flail |
| 2026-12-21 | Hale: seated still, SE and NE | edit_image `54dbb893` seed 4321 | 10 | 4100.75 | Rejected: half-squat, too tall |
| 2026-12-21 | Hale: asleep in her bunk, 128px | edit_image `a7f9547c` seed 4331 | 10 | 4090.75 | Kept, lines up with the bunk blocks |
| 2026-12-21 | Hale: walk, 8 frames, SE and NE | animate_character `walking-8-frames` group `593ef461` | 6 | 4084.75 | Kept |
| 2026-12-21 | Hale: idle breathing, 8 frames, SE and NE | animate_character group `01b9a867` | 2 | 4082.75 | Kept |
| 2026-12-21 | Hale: operate NE, two more tries | animate_image `87ef9c70` `c0310c1e` seeds 4313-4314 | 2 | 4080.75 | Not used, skeleton version is better |
| 2026-12-21 | Hale: sleep breathing, 4 frames | animate_image `d6fe5257` seed 4332 | 1 | 4079.75 | Kept |
| 2026-12-21 | Hale: sit and drink, SE and NE | skeleton-v3 group `4627cffe` | 6 | 4073.75 | Rejected: drew its own wooden chair |
| 2026-12-21 | Hale: operate, SE and NE | skeleton-v3 group `dbbbfd69` | 6 | 4067.75 | Rejected: drew its own console |
| 2026-12-21 | Hale: sit and drink v2, 9 frames | skeleton-v3 group `9eca73e3` | 6 | 4061.75 | Kept |
| 2026-12-21 | Hale: operate v2, 8 frames | skeleton-v3 group `f0997bbc` | 6 | **4055.75** | Kept |
| 2026-12-21 | v0.7 stools (11), shower tray and curtain | `tools/make_fixtures.py` | 0 | **4055.75** | Kept |
| 2026-12-21 | Okafor, Brandt, Reyes, Tanaka, Volkova: 8 views each | rotate_image `8c28e224` `e7785e20` `b2803398` `a01af8d5` `80d065db` seeds 4401-4405 | 5 | 4050.75 | Kept |
| 2026-12-21 | Asleep in their bunks, 128px: Okafor, Brandt, Reyes, Tanaka in one call, Volkova alone | edit_image `602e27ab` seed 4431, `2434414c` seed 4432 | 20 | 4030.75 | Kept, all line up with the bunk blocks |
| 2026-12-21 | Character imports, same five | create_character v3 `c7b080db` `3e7f2b06` `c41b2f6e` `56a2c1bd` `a37346ac` | 1.25 | 4029.5 | Used for all clips |
| 2026-12-21 | Walk, 8 frames, SE and NE, same five | `walking-8-frames` groups `7635bdf5` `f4c47cf3` `a1532b43` `a71d4623` `869b5b84` | 30 | 3999.5 | Kept |
| 2026-12-21 | Operate, 8 frames, SE and NE, same five | skeleton-v3 groups `e0022a92` `b57eadab` `e02f5fb3` `de3be3ff` `4ebdfa93` | 30 | 3969.5 | Kept |
| 2026-12-21 | Sit and drink, 9 frames, SE and NE, same five | skeleton-v3 groups `a4daac73` `542d1263` `f66bddf3` `b3a1cab7` `a2703bc6` | 30 | 3939.5 | Kept |
| 2026-12-21 | Idle breathing, 8 frames, SE and NE, same five | pixminimax template groups `bfc75764` `89b93577` `80d8958b` `424e2a41` `6b8aa969` | 10 | 3929.5 | Kept (Okafor NE padded 92 -> 96) |
| 2026-12-21 | Brandt and Tanaka: walk, native SW and NW | added to groups `f4c47cf3` `a71d4623` | 12 | 3917.5 | Kept |
| 2026-12-21 | Brandt and Tanaka: operate, sit, idle, native SW and NW | added to groups `b57eadab` `542d1263` `89b93577` / `de3be3ff` `b3a1cab7` `424e2a41` | 28 | 3889.5 | Kept |
| 2026-12-21 | Sleep breathing, 4 frames, same five | animate_image `c20984dd` `f48bdb1d` `38b8fe19` `395c8439` `bb220628` seeds 4441-4445 | 5 | **3884.5** | Kept |
| 2026-12-21 | Steward bays, 16 blocks 64x96 | tiles_pro `4d1d0757` seed 4501 | 15 | 3869.5 | 4 used (2 sealed, 2 open) |
| 2026-12-21 | Pickups, large, 16 at 64px | 1_direction_object `032c5fcf` | 10 | 3859.5 | 4 used (puck crate, shells, trauma kit, radar coil) |
| 2026-12-21 | WARDEN sprite, 16 options | image_pro `049d427d` seed 4502 | 10 | 3849.5 | Option 3 |
| 2026-12-21 | CANTOR and WARDEN: 8 views each | rotate_image `020ca963` `99a79d0a` seeds 4503-4504 | 2 | 3847.5 | Kept, WARDEN's shoulder bands repainted by hand |
| 2026-12-21 | Pickups, small, 64 at 32px | 1_direction_object `b3eab4d9` | 10 | 3837.5 | 5 used (ration, water, med strip, ammo, tape) |
| 2026-12-21 | Pickups, medium, 16 at 48px | 1_direction_object `0caf7638` | 10 | 3827.5 | 4 used (rifle, coolant, pucks, battery) |
| 2026-12-21 | Steward character imports | create_character v3 `5b6c4595` `889b1aa9` | 0.5 | 3827 | Used for all clips |
| 2026-12-21 | Stewards: walk, 8 frames, 4 facings | `walking-8-frames` groups `de41b37b` `b5e43d15` | 24 | 3803 | Kept |
| 2026-12-21 | Stewards: operate, 8 frames, 4 facings | skeleton-v3 groups `83a57992` `eeecc3f6` | 24 | 3779 | Kept |
| 2026-12-21 | Stewards: menace, 8 frames, 4 facings | skeleton-v3 groups `b4357e55` `869cb73c` | 24 | 3755 | Kept |
| 2026-12-21 | Stewards: idle sway, 8 frames, 4 facings | pixminimax groups `8051440f` `8ae7efd9` | 8 | 3747 | Kept |
| 2026-12-21 | WARDEN shield edit, SW | edit_image `775ab8ad` seed 4505 | 10 | 3737 | Rejected: looked detached |
| 2026-12-21 | Dormant pose edit, both | edit_image `7a09ba64` seed 4506 | 10 | 3727 | Rejected: barely slumped |
| 2026-12-21 | Stewards: slump, 8 frames, SW | skeleton-v3 groups `41634b42` `09e3be94` | 6 | 3721 | Kept (dormant and boot) |
| 2026-12-21 | NOT from this project's work: other jobs on the same account during the batch | unknown, e.g. `7da2d463` `584c5c15` | 40 | **3681** | Balance read from the account at the end |

| 2026-12-21 | Pereira, Novak, Kessler sprites, 16 options each | image_pro `67789621` `aeefa193` `373ec2a8` seeds 4601-4603 | 30 | 3651 | Options 7, 0, 0 |
| 2026-12-21 | Portraits 128px, same three (4 options each) | image_pro `2fb4aeb5` `67f83969` `1991f05b` seeds 4621-4623 | 30 | 3621 | Options 0, 0, 1 |
| 2026-12-21 | Same three: 8 views each | rotate_image `c9b65d82` `6d5f60bb` `42b46b75` seeds 4611-4613 | 3 | 3618 | Kept |
| 2026-12-21 | Character imports, same three | create_character v3 `773a4791` `9bed3d25` `e482d9cd` | 0.75 | 3617.25 | Used for all clips |
| 2026-12-21 | Walk, 8 frames, SE and NE, same three | `walking-8-frames` groups `e46b0cf2` `12059cee` `51112ffc` | 18 | 3599.25 | Kept |
| 2026-12-21 | Idle breathing, 8 frames, same three | groups `cda9c3b2` `64271444` `4994abc1` | 6 | 3593.25 | Kept |
| 2026-12-21 | Operate, 8 frames, same three | skeleton-v3 groups `de83090e` `4a34daf0` `8802056d` | 18 | 3575.25 | Kept |
| 2026-12-21 | Sit and drink, 9 frames, same three | skeleton-v3 groups `e2f49e1f` `3c5bd863` `e490cebe` | 18 | 3557.25 | Kept |
| 2026-12-21 | Asleep in their bunks, first try | edit_image `5bc671a0` seed 4631 | 10 | 3547.25 | Rejected: body cut off in the blanket |
| 2026-12-21 | Asleep, from existing sleepers | edit_image `231928b0` seed 4632 | 10 | 3537.25 | Kept |
| 2026-12-21 | Sleep breathing, 4 frames, same three | animate_image `4c9789d1` `97a97f88` `af2299fc` seeds 4641-4643 | 3 | 3534.25 | Kept |
| 2026-12-21 | Three bunks (6 blocks), three stools | `tools/make_fixtures.py` | 0 | 3534.25 | Kept |
| 2026-12-21 | NOT from this project's work: other jobs on the same account during the batch | e.g. `9e5893f0` `d19364b7` `b9d68581` `51c2472f` | 73 | **3461.25** | Balance read from the account at the end |
| 2026-12-22 | NOT from this project's work: spent between v0.10 and v0.11 | unknown | 98 | 3363.25 | Balance found at the start of v0.11 |
| 2026-12-22 | Guns, racks and gear, 16 blocks 64x64 | tiles_pro `5ca71f2d` seed 4701 | 15 | 3348.25 | All kept |
| 2026-12-22 | Reactor core and main cannon, 4 blocks 128x160 | tiles_pro `b10a02f7` seed 4702 | 15 | 3333.25 | 2 used (core, cannon), 2 spare cores |
| 2026-12-22 | Tank wall fixtures, 16 blocks 64x96 | tiles_pro `63655890` seed 4703 | 15 | 3318.25 | All kept |
| 2026-12-22 | Torpedo rack, 6 options 128x128 | tiles_pro `5d3dca28` seed 4704 | 15 | 3303.25 | Option 0 |
| 2026-12-22 | v0.11 cabinets (7), two more shower stalls, six console chairs with back layers | `tools/make_fixtures.py` | 0 | 3303.25 | Kept |
| 2026-12-22 | NOT from this project's work: other jobs on the same account during the batch (three still running at the end) | unknown | 52 | **3251.25** | Balance read from the account at the end |

v0.11 tank batch 60 (no rejects). Three-crew batch 146.75 (10 of it rejected). Steward and pickup batch 163.5 (20 of it rejected). The "Left" column is worked out from the prices; the account itself reads **3,681** because 40 more were spent by something else on the account. Hale animation batch 58.25; five-crew animation batch 171.25 with no rejects (both checked against the account balance). Anchor batch 105 (approved 2026-12-21) + integration batch 130. Free, made by cropping or cutting existing art: `low.png` kerbs, `portrait_steward.png`, and everything `tools/make_fixtures.py` writes into `props/`.

## Status
- 2026-12-21: greybox prototype v0.1 — both phases playable, 61/61 smoke checks pass, Windows x86_64 build exported.
- 2026-12-21: v0.2 — Phase 2 pivoted to turn-based daily cycle (morning terminal, paused planning, watch resolution with event modals); M.O.T.H.E.R. renamed A.E.G.I.S.; Deck 3 framing fixed (right panel narrowed to 300px, zoom 1.12). 75/75 smoke checks. No exe built (editor testing).
- 2026-12-21: "missing `res://scripts/Main.cs`" report: repo paths/casing were correct; reproduced by opening the project in non-.NET Godot. Clean clone + .NET editor + F5 verified through Phase 1 -> Phase 2. Added editor launch steps; no code changes.
- 2026-12-21: v0.3 — living-tank loop: breakfast briefing, per-crew plates, shower/rest/med slots, shifts, promises, trust/resentment, quota audits; Deck 2 rebuilt as a home; stations moved into the bulkheads on all decks; art contract locked and first anchor batch generated (review scene `scenes/ArtAnchors.tscn`, F6). 112/112 smoke checks. No exe built.
- 2026-12-21: v0.4 — approved art integrated in both phases: art floors and fixture walls, station machines and furniture, six crew sprites and portraits, Stewards (eye turns amber then red as compliance falls), portraits in the crew strip and breakfast panel. `assets/anchors` moved to `assets/art`; greybox `WallFixtures.cs` removed. Loot pickups and UI panels still placeholder. 112/112 smoke checks. No exe built.
- 2026-12-21: v0.5 — main menu is the entry scene; Options (display, audio buses, CRT, controls, UI scale) saved to `user://settings.cfg`; Esc pause menu; one CRT hardware skin across every panel, A.E.G.I.S. terminal in a bezel with printout and hardware keys; Deck 1 radio console driven by `data/radio/*.json` (10 starter transmissions); all sound synthesised and routed through SFX / Ambience / UI buses; Phase 2 save / CONTINUE with daily autosave. Station tags are plates with separate name and status lines; crew-strip cards show the post on its own full-width line. 175/175 smoke checks. PixelLab spend 0 (still 4,114 left). No exe built.
- 2026-12-21: v0.6 — narrative flood and branching trust paths. Story engine (flags, alignment, scheduled consequences, dossier) with every line in `data/`: 47 orders in seven categories, 73 events, 47 radio intercepts, 30 periscope sightings, 14 hatch openings, six crew voices with requests, 10 end states. Stewards start switched off and hidden; periscope viewport; forbidden hull hatch; Trust/Alignment beside Compliance; `Tab` / `Shift+Tab` deck cycling; station layout rule (no clone blocks) with 34 free supporting fixtures. `Directives.cs` and `BriefingVoices.cs` replaced by data. Save version 2. 281/281 checks. PixelLab spend 0 (still 4,114 left). No exe built.
- 2026-12-21: v0.7 — crew animation system: four facings, seven actions, distance-synced walk, poses anchored to stools, bunks, shower and consoles, own bunk and stool per person. Cmdr. Hale fully animated as the anchor; the other five use the fallback **until the user approves Hale**. 302/302 checks. PixelLab spend 58.25 (4,055.75 left). No exe built.
- 2026-12-21: v0.8 — the user approved Hale; Okafor, Brandt, Reyes, Tanaka and Volkova now have the full set (idle, walk, operate, sit and drink, asleep in their own bunk). Brandt and Tanaka have their own left-facing sheets instead of mirrors. 303/303 checks. PixelLab spend 171.25 (3,884.5 left). No exe built.
- 2026-12-21: v0.9 — CANTOR and WARDEN fully animated (dormant, boot, idle, walk, operate, menace) in four native facings, WARDEN given its own body, eye colour follows the Steward stage on deck and in the HUD, bays have shut doors until found. Phase 1 loot is 13 sprites instead of coloured blocks. 320/320 checks. PixelLab spend 163.5 (account reads 3,681 left). No exe built. **Awaiting the user's review.**
- 2026-12-22: v0.10 — closer camera (default 1.5, zoom-out cap 1.25, same zoom on every deck); zone-based auto-duty with a Duty Board, one-click zone keys, swaps and emergency orders in place of station clicking; crew of nine (Gus Pereira the cook, Eli Novak the junior stoker, Ruth Kessler the signals scout) with full art and dialogue; CANTOR and WARDEN split into two opposite minds with their own backstories, logs, readouts and sabotage, and the unauthorised trial behind them. Deck 2 widened to nine bunks and ten stools. Save version 3 (older saves are refused). 373/373 checks. PixelLab spend 146.75 (account reads 3,461.25). No exe built. **Awaiting the user's review.**
- 2026-12-22: v0.11 — tank overhaul. Three non-rectangular decks with clustered stations and loose foreground gear, 2x2 reactor core, cannon and torpedo rack; seven new crewed stations (cannon, magazine, three bolters, torpedoes, suit rack) with their own rules; U-shaped galley, three shower stalls, two spare bunk towers, console chairs; Phase 1 is 90 seconds; portraits open a personnel dossier with once-a-day talk (data in `data/crew/`, `data/stewards/`); rounds and idle inspection; station tags never overlap; Steward cards no longer clip. Save version 4 (older saves are refused). 431/431 checks. PixelLab spend 60 (account reads 3,251.25; 150 went to other jobs on the account). No exe built. **Awaiting the user's review.**
