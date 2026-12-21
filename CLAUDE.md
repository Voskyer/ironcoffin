# Iron Coffin — CLAUDE.md

Godot **4.8 (C# / .NET 10)** project. Fresh repo: nothing here comes from the earlier flat-diorama RPG — do not import its files, scripts or art rules.

## NON-NEGOTIABLE LOCKS
1. **Perspective: 100% 2:1 isometric diamond grid in every scene** (Phase 1 ship deck AND Phase 2 tank).
   - Tiles are 64x32 diamonds (`scripts/Core/Iso.cs`). All props/stations are extruded iso blocks anchored to grid cells.
   - NO flat front-facing/orthographic props, NO side-scroller cutaways, NO floating unanchored furniture.
2. **Stacked floor toggle:** the tank renders **one deck at a time** (`1`/`2`/`3`, Up/Down, PageUp/PageDown, or the UI floor tabs). Lower decks are never drawn under/over the current deck.
3. **The approved art is in the game (anchors approved by the user 2026-12-21).** Floors, walls, stations, furniture, crew, Stewards and portraits are drawn from `assets/art/` through `Core/Art.cs`; never fall back to flat colour blocks for these. Still greybox on purpose: Phase 1 loot pickups (glowing coloured blocks). UI is the code-drawn CRT hardware skin (`UI/CrtSkin.cs`, no image files) and all audio is synthesised (`Audio/Synth.cs`); neither uses PixelLab. New art must match the Art contract and be logged below. Cmdr. Hale is animated in four facings (**awaiting the user's visual approval, 2026-12-21**); the other five still have ONE sprite and use the fallback. **Do not generate their sheets until the user approves Hale's.**
4. **Zero windows** in the Phase 2 tank. The deck view never shows the outside: external threats there are radar blips (when Radar is manned and powered), hull thuds (camera shake + sound) and log text. The ONLY ways to see out are the two the player pays for: the **periscope** (a lens on a mast, shown as its own viewport modal, never as a window in a wall) and **cracking the hull hatch**.
5. **Stewards are a surprise.** CANTOR and WARDEN start **switched off and unlisted** in the two SEALED BAYS on Deck 3: not in the crew strip, not in the HUD, not mentioned by anyone (spare cells are just "S-CELLS") until the Commander opens a bay or A.E.G.I.S. order `S-0` discloses them. Once awake they need battery + oil upkeep and obey the **A.E.G.I.S. Command Terminal above the Commander**. Crew slang differs per person (golems, tin-heads, puppets, the units). Rules under "Story systems".
   - The Command AI is named **A.E.G.I.S.** everywhere (code, UI, logs, Steward lore). The old name "M.O.T.H.E.R." is retired — never reintroduce it.
8. **Phase 2 is turn-based, Phase 1 stays real-time.** Phase 1 keeps its live 60-second scramble. Phase 2 has NO live clock: Morning A.E.G.I.S. terminal -> Breakfast briefing in the galley -> paused Planning -> END DAY / EXECUTE SHIFT resolves 4 watches, pausing on every event with a decision modal.
9. **The tank is a home, not a row of posts.** People wake in bunks, eat at the table, wash, relax and sleep in real places on Deck 2. The Commander's daily choices are about people (plates, showers, rest, promises) as much as stations. Every perimeter wall carries built-in fixtures; only the war table, dining table and core are islands. Lit wall fixtures must never read as windows.
10. **One UI language.** Every panel, button, slider and label comes from `UI/UiKit.cs` + `UI/CrtSkin.cs` (riveted steel frames, phosphor green text, amber for the thing you act on, blood red for alarms). Every screen-space UI tree hangs under a `UiRoot` (it carries the theme and the UI Scale; themes do NOT inherit through a `CanvasLayer`). Side panels stay 286-300px so they never cover the deck.
11. **Radio content is data.** Transmissions live in `data/radio/*.json` (schema in `data/radio/README.md`); never hard-code a broadcast in C#.
12. **Station layout: no clone blocks.** Every station is ONE hero piece (the scope, the core, the war table) among DIFFERENT supporting fixtures. Never stamp the same sprite on neighbouring cells, and never use a tile twice inside one station; the same goes for the fixture blocks along the two back walls. `Phase2/TankArt.cs` lists station cells one by one so each is a choice, and `Tests/LayoutTests.cs` fails the build if two neighbours match. Exempt: floor tiles and the low camera-side kerbs (a rail, not fixtures). Need a new neighbour? Add one in `tools/make_fixtures.py` (free) before spending PixelLab.
13. **All writing is data.** Orders, events, radio, sightings, hatch scenes, crew lines, replies and endings live in `data/` (language in `data/README.md`). Never hard-code a line of story in C#; C# only decides when something is asked for.
14. **Both roads stay open.** Obeying A.E.G.I.S. and defying it are both playable to the end; no single order, hatch opening or reply ends the run. Consequences are costs, flags and follow-ups, never an instant game over.
6. **Scripts stay modular, ~300–400 lines max.** Split by system (see map below) rather than growing a file.
7. Art follows the **Art contract** below, word for word.

## Script map
| Area | Files |
|---|---|
| Root / scene flow | `scripts/App.cs` (autoload: settings, theme, audio, CRT overlay, `App.Launch` NewRun/Continue, `GoTo(scene)`, F11), `scenes/MainMenu.tscn` + `UI/MainMenu.cs` (**the main scene**), `scripts/Main.cs` (`scenes/Main.tscn`: Phase 1 -> Phase 2 swap, continue from save, autosave, pause menu, game-over/restart) |
| Settings / saves | `Core/Settings.cs` (`user://settings.cfg`, applies display/FPS/audio/CRT at once), `Core/SaveGame.cs` (`user://savegame.json`, versioned), `Phase2/TankSave.cs` (Capture/Restore for sim, terminal, day cycle, briefing, radio), `Phase2/TankPersist.cs` (whole-tank Capture/RestoreFrom) |
| Audio | `Audio/AudioBuses.cs` (Master > SFX / Ambience / UI, made at runtime), `Audio/Synth.cs` (every sound, generated), `Audio/Sfx.cs` (`Play`, `Loop`, bus per sound), `Audio/Ambience.cs` (reactor hum + random hull groans per mood) |
| Iso + drawing | `Core/Iso.cs`, `Core/IsoDraw.cs` (shapes, labels, glows), `Core/Art.cs` (loads `assets/art/`, draws floor tiles, blocks, lying people, portraits) |
| Crew animation | `Core/Anim/Facing.cs` (SE/SW/NW/NE maths), `Core/Anim/CrewSheets.cs` (`CrewAction` enum, clip table, sheet lookup, mirroring), `Core/Anim/CrewAnimator.cs` (state machine, one per person as `CrewMember.Anim`), `Core/Anim/CrewDraw.cs` (draws sheets or the single-sprite fallback), `Phase2/CrewPoses.cs` (which pose on which anchor: stools, bunks, shower tray, cot, consoles) |
| Grid + A* | `Core/DeckGrid.cs` (ASCII decks), `Core/Pathfinder.cs` (multi-deck A*, lift `L` cells link decks) |
| Items / carry | `Core/Items.cs` (Small 1 / Medium 2 / Large 3), `Core/CarryInventory.cs` (6 slots) |
| Crew | `Core/CrewMember.cs`, `Core/Needs.cs` (Share, CareKind, ShiftKind, Activity), `Core/CrewRoster.cs` (Commander + 5 crew + 2 Stewards), `Core/GameState.cs` (banked loot, ABANDONED flags) |
| Phase 1 | `Phase1/ShipLayout.cs`, `ShipScene.cs` (60s timer, movement, [E] wake/grab, hatch banking), `ShipRenderer.cs`, `ShipHud.cs` |
| Phase 2 | `Phase2/TankLayout.cs` (3 decks + stations, `BackWall`/`LeftWall` fixture letters), `TankScene.cs` (deck toggle, keys, drawing), `TankOrders.cs` (the other half of `TankScene`: select, assign, radio, periscope, hatch, bays), `TankRenderer.cs`, `DayCycle.cs` (Morning -> Planning -> Resolving/Event state machine; `Interrupt` opens a card during planning), `TankSim.cs` (per-watch power/noise/heat/hull/stores), `Stewards.cs` (dormant -> docile -> watchful -> interfering -> rogue), `DailyLife.cs` (shifts, needs, plates, care slots, quota audit, promises, theft), `TankRoutine.cs` (where people physically go each watch), `Briefing.cs` (who raises which topic), `TankArt.cs` (which art tile goes on which floor, wall and station cell), `Threat.cs` (contacts, thuds, firing), `RadioSet.cs` (tuning, lock-on, emission cost), `RadioData.cs` (loads `data/radio/*.json`), `Periscope.cs` (battery, bearing, focus, sightings), `HullHatch.cs` (listen, confirm, open, what is outside), `SimEvents.cs` (contact / impact / reactor cards), `GameEvent.cs`, `AegisTerminal.cs` (morning traffic, the day's order Obey/Defy/Defer, abandoned-crew comms, endings) |
| Story engine | `Phase2/Story/StoryState.cs` (flags, alignment, schedule, dossier, grudges, sealed stations; all saved), `Conditions.cs` (`requires`), `Effects.cs` (`effects`), `StoryLinks.cs` (tokens, alignment shifts, who is expendable or at odds), `StoryData.cs` (orders, events, Steward acts, endings -> decision cards), `CrewVoices.cs` (topics, lines, requests, abandoned scripts), `DataCheck.cs` (validates every data file), `Core/DataFile.cs` (JSON loading) |
| Story data | `data/aegis/` (47 orders, 73 events, 16 Steward acts), `data/radio/` (47 intercepts), `data/scope/` (30 sightings), `data/hatch/` (14 openings, 12 things to hear), `data/crew/` (27 topics, 6 voices), `data/story/` (10 endings). Guide: `data/README.md` |
| UI | `UI/CrtSkin.cs` (palette, fonts, procedural frames/keys, shared `Theme`), `UI/UiKit.cs` (Panel, Card, Label, Button, HardKey, Slider, Bar, `UiRoot`, `Lamp`), `UI/CrtOverlay.cs` + `shaders/crt_overlay.gdshader` (scanlines/flicker over everything), `UI/CrtBezel.cs` (terminal casing: rivets, LEDs, grille), `UI/MainMenu.cs`, `UI/OptionsPanel.cs` (Display / Audio / Controls), `UI/PauseMenu.cs` (Esc), `UI/DeckSchematic.cs`, `UI/TankHud.cs` (planning controls), `UI/TerminalOverlay.cs` (A.E.G.I.S. dot-matrix printout + OBEY/DEFY/DEFER hardware keys), `UI/RadioPanel.cs` + `UI/RadioDial.cs` (tuner and COMMS LOG / DOSSIER), `UI/PeriscopePanel.cs` + `UI/PeriscopeView.cs` (viewport modal: reticle, grain, silhouettes drawn in code), `UI/BriefingPanel.cs` (breakfast), `UI/CarePanel.cs` (crew care sheet), `UI/EventModal.cs`, `UI/CrewBar.cs` (U-boat crew strip), `UI/RadarDisplay.cs` |
| Tests | `Tests/SmokeTests.cs` (carry/layout/Phase 1), `Tests/DataTests.cs` (runs `DataCheck`), `Tests/LayoutTests.cs` (no clone blocks), `Tests/StoryRig.cs` + `Tests/StoryTests.cs` (scene-less runs: data language, discovery, Steward escalation, follow-ups, obey-all vs defy-all, hatch, voices over many days, endings), `Tests/SceneStoryTests.cs` (periscope and hatch through the real scene), `Tests/TankSmokeTests.cs` (day loop, Tab cycling, sealed bays), `Tests/DailyLifeTests.cs` (briefing, plates, care, shifts, promises), `Tests/MenuTests.cs` (settings, display, audio buses, menu -> Phase 1; runs on the real menu first), `Tests/InfraTests.cs` (pause, radio, save/load round trips), `Tests/BalanceProbe.cs` (plays a sensible week), `Tests/CrewAnimTests.cs` (facings, state machine, fallback, poses through real orders), `Tests/CrewAnimPreview.cs` (every action and facing side by side, `scenes/CrewAnimPreview.tscn`, F6), `Tests/LivingShots.cs` (staged crew-pose screenshots), `Tests/AnchorPreview.cs` (style reference room, `scenes/ArtAnchors.tscn`), `Tests/ScreenshotTool.cs` |

## Phase 2 day loop
1. **Morning terminal** (full-screen): status, overnight log, morning traffic (consequences that came due, what the Stewards did, end states reached), distorted abandoned-crew comms, today's order -> OBEY / DEFY / DEFER (defer once; each order writes its own cost). Must be answered. One order a morning: scheduled follow-ups first, then fixed days, then a weighted draw from what fits.
2. **Breakfast briefing** (`DayPhase.Briefing`): crew wake in their bunks (day 1: under the hull hatch), pass the kitchen for coffee and gather at the Deck 2 dining table. Every surviving crewmate says one CONCERN / COMPLAINT / SUGGESTION / OPINION / REQUEST / REACTION, picked by score from needs, resentment, belief, grudges, overnight events (radio, periscope, hatch, Steward acts, rescue), the alignment track and today's order answer; topics avoid repeating and each person has their own words for each topic. The morning after the Stewards are found, everyone reacts to that and nothing else. Reply with `1`-`4` or click. Many replies are **promises**, checked at lights out (kept +8 trust, broken -12 trust +10 resentment). Leaving someone unanswered: -4 trust.
3. **Planning** (paused): the **Crew Care & Rations** sheet opens first (`C` toggles). Per person: food and water NONE / LOW (1/2) / NORM (1) / XTRA (1 1/2), shift DAY / NIGHT / DOUBLE. One SHOWER, one REST and one MED slot per day for the whole crew. Then click crew/Steward -> station, Silent Running, Steward upkeep, radio (`T`), periscope (`V`), dossier (`L`), **END DAY** (`Enter`). With nobody selected, clicking the radio, scope, hull hatch or a bay uses it in person.
4. **Resolution**: 4 watches (0600/1200/1800/0000). On-shift crew stand at their post; off-shift crew eat, wash, relax, get treated and sleep on Deck 2. Events pause on a modal: contacts, impacts, reactor spikes, at most one story card a day (a scheduled one, else an ambient one on about 45% of days) and abandoned-crew broadcasts.
5. **Lights out**: plates issued, care applied, promises settled, quota audited, thefts happen, next morning.

### People rules
- Needs 0-100: Hunger, Thirst, Fatigue (high = bad), Hygiene (high = good). Per day: hunger +35 -40 x share, thirst +45 -50 x share. Hunger or thirst >= 70 costs health.
- **Everyone sees every plate.** Resentment grows with the gap to the best plate (x1.5 if the Commander's is best, x1.5 for Paranoid crew); the favoured gain trust. Equal hardship causes hunger but no resentment. Stores running short cut all plates equally.
- Resentment >= 70: rations go missing overnight. >= 85: refuses posts (will still rest).
- DAY = watches 1-2, NIGHT = 3-4, DOUBLE = all four (very tiring; loses the last watch if given a care slot). Stewards work all four, and never use living spaces.
- A.E.G.I.S. 7-ALPHA obeyed = food quota 75% for 3 days: the Commander chooses who goes short. Over quota -8 compliance per day, within +2.
- 0 health = dead: no plate, no post, no voice.

## Crew animation (v0.7)
- **Actions** (`CrewAction`, shared by everyone): IDLE, WALK, OPERATE_STATION, SIT, EAT_DRINK, SLEEP, SHOWER. `CrewPoses.For` reads where someone is, their `Activity` and their post, and returns a `CrewPose` (action, facing, anchor, lift). `CrewAnimator.Tick` plays it. Drawing only: the simulation never reads it and saves hold only the facing.
- **Facings** follow the grid: SE = +x and SW = +y (front views), NW = -x and NE = -y (back views). People at a station face the station block next to their access cell; that is worked out from the deck map, never typed in.
- **Walking** advances by distance covered (`TilesPerCycle` 1.6), never by time, so feet do not slide at any speed. Blocked = stands still.
- **Sheets:** `assets/art/people/<id>/<idle|walk|operate|sit>_<se|ne>.png`, one row of 96x96 frames, feet at (48,77), hips at (42,71) front / (43,72) back. `sit` = 9 frames: 0-2 sitting down, 3-8 mug loop, 8 at rest. `sleep.png` = 128x128 frames of the person IN their own bunk (it replaces that bunk's two blocks while they sleep). Optional `_sw` / `_nw` sheets win over mirroring, for anyone who is not symmetrical.
- **Fallback:** any missing sheet falls back, action by action, to the approved single sprite (bobbing walk, head and shoulders above a seat, laid flat to sleep). Adding a person = dropping their files in their folder and running `--import`; no code.
- **Anchors:** every seat cell has its own stool (`CrewPoses.Seats`, no two alike); the first six and the six bunks belong to a person. The shower is a low tray with a curtain and steam. Seated people behind the table sort behind it, people in front sort in front.
- **Pacing changed with it:** walk 3 tiles/s, shift change 7, each watch shown for 2.4 s (were 4, 12 and 1.6), so walks can be seen.
- **Recipe for the next person:** `rotate_image` from the approved sprite padded to 88x88 at offset (12,14), `direction: south-east` (use results 0 = SE, 2 = NE) -> `create_character` v3 import with all eight views -> `walking-8-frames`, `idle breathing`, then custom skeleton poses for operate and sit -> `edit_image` on their bunk for sleep, `animate_image` for breathing. About 35 generations. **Name no furniture in a motion prompt** ("console" and "seat" got a desk and a wooden chair drawn in): say "gestures with both empty hands held forward" and "squats low, drinks from a small mug".

## Story systems (v0.6)
- **Compliance vs Alignment.** Compliance (0-100) is what A.E.G.I.S. thinks of you: it drives supply drops and the Stewards. **Alignment** (-100 to +100, HUD "STANDING") is where the Commander's choices lead: +25 = WITH THE SYSTEM, -25 = DEFIANT. As it moves the crew take sides by belief (`StoryLinks.Lean`). Orders, radio, crew lines and endings test `track:system` / `track:defiant`.
- **Consequences** travel as flags and schedules: an answer sets `obeyed_<id>` / `defied_<id>` / `deferred_<id>`, its effects can schedule an order or event 1-3 days on, and anything can require those flags. `proof_*` flags count evidence that A.E.G.I.S. lies.
- **Stewards.** Offline in the sealed bays until found. Opening a bay (click it on Deck 3) gives WAKE THEM / LEAVE THEM DORMANT / CONFRONT A.E.G.I.S.; order `S-0` (day 4) discloses them otherwise. Flags: `stewards_discovered`, `stewards_activated`, `stewards_left_dormant`, `confronted_aegis`. Awake, their stage follows Compliance minus Pressure, **one step per morning** so the next stage is always visible coming: >= 40 DOCILE, < 40 WATCHFUL (log entries, reports on the crew), < 30 INTERFERING (stores, sabotage), < 20 ROGUE (refuse the Commander, seal one station a day: click it to deal with it). Left dormant, A.E.G.I.S. starts them itself from day 4 once it would have them interfering. Pulling the control cable (`stewards: cut`) makes them the Commander's for good.
- **Periscope** (`V`, or click the scope with nobody selected; planning only). Raising costs 8 battery and 4 noise; turning drains a little; resolving a shape costs 16 battery and 2 noise. Hold a shape in the reticle about 1.5 s (faster with someone posted at the scope) and it is filed in the dossier beside A.E.G.I.S.'s claim. Three new shapes a day; the radar contact and false returns can be looked at directly. Recharges 60 a night, 15 in Silent Running.
- **Hull hatch** (click it with nobody selected). LISTEN is free. CRACK THE HATCH asks for confirmation and lists the price: cold +40, hull -3 (-7 if welded), noise +20, compliance -12, alignment -8, Steward pressure +6, and order `44-BREACH` next morning. Once a day, needs hull > 15, never ends the run. What is outside comes from `data/hatch/` by priority: a rescue while someone is out there, then proof, salvage, traders.
- **COMMS LOG / DOSSIER** (`L`): every order, intercept, sighting, hatch opening and end state as a page, with what A.E.G.I.S. says set against what was seen.
- **Abandoned crew** plead, then rage, then turn paranoid with the days outside: on the morning terminal, breaking into a watch, and on their own suit frequency (94.2-98.2 MHz). They name the people aboard and can paint false radar contacts. They can be brought in through the hatch.
- **End states** (`data/story/endings.json`) are reached, flagged `end_<id>` and filed, but never stop the game; the last one reached is the epilogue when the run is finally lost.

## Menu, options, saves
- **Flow:** `MainMenu` (NEW RUN / CONTINUE / OPTIONS / QUIT) -> `App.Launch` -> `Main.tscn`. NEW RUN goes straight to Phase 1. CONTINUE is lit only when `SaveGame.HasValidSave` (right version, parses, has a tank).
- **Options** (same panel from the menu and from Pause): resolution, window mode (Fullscreen / Borderless / Windowed), VSync, FPS lock (30/60/120/144/Uncapped), CRT on/off + scanline and flicker sliders, Master/SFX/Ambience/UI volumes, key list, camera pan and zoom speed, UI Scale, RESET TO DEFAULTS. Every change applies and writes `user://settings.cfg` at once. Fullscreen modes use the monitor's own resolution; the resolution list sizes the window.
- **Saves are Phase 2 only.** Autosave at the start of every day; SAVE GAME in the Pause menu during morning, breakfast or planning (refused while a watch is resolving). The file (version 2) holds day, phase, deck shown, crew and Steward stats and posts, stores, A.E.G.I.S. flags and compliance, the whole story state (alignment, flags, schedule, dossier, grudges, Steward stage and pressure, sealed stations, used orders and events), periscope battery and the day's shapes, the day's hatch use, promises, abandoned crew, contacts and the RNG seed, so a loaded run rolls the same dice as an uninterrupted one. Game over deletes nothing; NEW RUN overwrites at the first morning.
- **Adding state?** Put it in the matching `Capture`/`Restore` in `TankSave.cs` and extend the round-trip check in `InfraTests.SaveLoad`. Promises are stored as rule strings (`food`, `water`, `care:<Kind>`, `station:<id>`, `docked`, `lights`), never closures. Bump `SaveGame.Version` when the shape changes.
- **Sounds:** add to `Synth.cs` with a bus; UI clicks/printer/radio -> UI, world events -> SFX, hum/groans -> Ambience.

## Radio / comms console (Deck 1, right of the radar)
Open with `T` or the RADIO button during planning, or click the console with nobody selected. Dial 88.0-148.0 MHz (A/D or arrows, Shift = fine, wheel, drag). Static fades into the carrier as the signal meter rises; holding a signal >= 0.7 for about a second **locks** it, prints the message and files it in the dossier (`L`), which persists across days. Weak signals (< 0.7) only lock with someone posted at the radio (x1.25 gain). Each lock adds noise +3 / heat +1 and sweeping adds a little (capped at +15 noise per day): heat lands at once, the noise carries into that day's watches. Dead in Silent Running. Transmissions are gated by day and by any `requires` test, and apply their effects once; locking one sets `heard_<id>`. 47 are written: A.E.G.I.S. beacons and number codes that cross-reference orders, six other hulls, strangers, and the abandoned-crew scripts (`"cast": "abandoned"`, suit band 94.0-98.4 MHz kept free).

## Station rules (per watch)
Radar unmanned/silent = blind (blind contacts are just hull scrapes) · Scope unmanned = cannot fire · Kitchen/replicator manned = 1 puck -> 2 rations · Reactor unmanned = +12 heat (+5 silent), manned -12, coolant station -12 more (-5 coolant); crossing 85 raises REACTOR SPIKE · Hull hatch manned = +5 hull · Silent Running = power 15, noise 5, radar/guns dead, cold +25 · Medbay manned = worst-off person +15 health (0.25 medkit) · Bunks / washroom / dining / downtime corner can be assigned as a rest day · Steward bays read SEALED BAY / NO RECORD until opened · Hull hatch reads FORBIDDEN · A station a rogue Steward sealed takes no post that day · Contacts close in by noise; within 15 range = HULL IMPACT (-12 hull).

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
Phase 2: breakfast `1`-`4` reply, `Enter` when all answered · `C` crew care sheet · `T` radio (A/D tune, Shift fine) · `L` comms log / dossier · `V` periscope (A/D turn, Shift slow, drag the glass) · `1`/`2`/`3`, Up/Down or `Tab` / `Shift+Tab` (next / previous deck, wraps) · click crew/card, then click station (any deck, routes via lift) · with nobody selected, click the radio, scope, hull hatch or a bay to use it · `Space` Silent Running (planning) · `Enter` close terminal / END DAY · `1`-`3` pick event options · WASD pan · wheel zoom · RMB deselect · `R` restart after game over. Firing happens through event choices.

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

**Asset layout (`assets/art/`):** `ship_floor/`, `tank_floor/` (64x64, diamond centred), `ship_wall/`, `tank_wall/` (64x96 blocks; `low.png` is the 12px kerb used on the two camera-side walls so rooms stay open), `props/` (64x64 full-height machines, 64x52 low furniture cut down from 64x64 blocks), `people/<id>.png` (64x64) and `people/portrait_<id>.png` (128x128, shown at 64). Multi-cell furniture is one block per cell (`bunk_head`/`bunk_foot`, `pod_head`/`pod_foot`).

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

Hale animation batch 58.25 (balance checked against the account). Anchor batch 105 (approved 2026-12-21) + integration batch 130. Free, made by cropping or cutting existing art: `low.png` kerbs, `portrait_steward.png`, and everything `tools/make_fixtures.py` writes into `props/`.

## Status
- 2026-12-21: greybox prototype v0.1 — both phases playable, 61/61 smoke checks pass, Windows x86_64 build exported.
- 2026-12-21: v0.2 — Phase 2 pivoted to turn-based daily cycle (morning terminal, paused planning, watch resolution with event modals); M.O.T.H.E.R. renamed A.E.G.I.S.; Deck 3 framing fixed (right panel narrowed to 300px, zoom 1.12). 75/75 smoke checks. No exe built (editor testing).
- 2026-12-21: "missing `res://scripts/Main.cs`" report: repo paths/casing were correct; reproduced by opening the project in non-.NET Godot. Clean clone + .NET editor + F5 verified through Phase 1 -> Phase 2. Added editor launch steps; no code changes.
- 2026-12-21: v0.3 — living-tank loop: breakfast briefing, per-crew plates, shower/rest/med slots, shifts, promises, trust/resentment, quota audits; Deck 2 rebuilt as a home; stations moved into the bulkheads on all decks; art contract locked and first anchor batch generated (review scene `scenes/ArtAnchors.tscn`, F6). 112/112 smoke checks. No exe built.
- 2026-12-21: v0.4 — approved art integrated in both phases: art floors and fixture walls, station machines and furniture, six crew sprites and portraits, Stewards (eye turns amber then red as compliance falls), portraits in the crew strip and breakfast panel. `assets/anchors` moved to `assets/art`; greybox `WallFixtures.cs` removed. Loot pickups and UI panels still placeholder. 112/112 smoke checks. No exe built.
- 2026-12-21: v0.5 — main menu is the entry scene; Options (display, audio buses, CRT, controls, UI scale) saved to `user://settings.cfg`; Esc pause menu; one CRT hardware skin across every panel, A.E.G.I.S. terminal in a bezel with printout and hardware keys; Deck 1 radio console driven by `data/radio/*.json` (10 starter transmissions); all sound synthesised and routed through SFX / Ambience / UI buses; Phase 2 save / CONTINUE with daily autosave. Station tags are plates with separate name and status lines; crew-strip cards show the post on its own full-width line. 175/175 smoke checks. PixelLab spend 0 (still 4,114 left). No exe built.
- 2026-12-21: v0.6 — narrative flood and branching trust paths. Story engine (flags, alignment, scheduled consequences, dossier) with every line in `data/`: 47 orders in seven categories, 73 events, 47 radio intercepts, 30 periscope sightings, 14 hatch openings, six crew voices with requests, 10 end states. Stewards start switched off and hidden; periscope viewport; forbidden hull hatch; Trust/Alignment beside Compliance; `Tab` / `Shift+Tab` deck cycling; station layout rule (no clone blocks) with 34 free supporting fixtures. `Directives.cs` and `BriefingVoices.cs` replaced by data. Save version 2. 281/281 checks. PixelLab spend 0 (still 4,114 left). No exe built.
- 2026-12-21: v0.7 — crew animation system: four facings, seven actions, distance-synced walk, poses anchored to stools, bunks, shower and consoles, own bunk and stool per person. Cmdr. Hale fully animated as the anchor; the other five use the fallback **until the user approves Hale**. 302/302 checks. PixelLab spend 58.25 (4,055.75 left). No exe built.
