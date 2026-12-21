# Iron Coffin — CLAUDE.md

Godot **4.8 (C# / .NET 10)** project. Fresh repo: nothing here comes from the earlier flat-diorama RPG — do not import its files, scripts or art rules.

## NON-NEGOTIABLE LOCKS
1. **Perspective: 100% 2:1 isometric diamond grid in every scene** (Phase 1 ship deck AND Phase 2 tank).
   - Tiles are 64x32 diamonds (`scripts/Core/Iso.cs`). All props/stations are extruded iso blocks anchored to grid cells.
   - NO flat front-facing/orthographic props, NO side-scroller cutaways, NO floating unanchored furniture.
2. **Stacked floor toggle:** the tank renders **one deck at a time** (`1`/`2`/`3`, Up/Down, PageUp/PageDown, or the UI floor tabs). Lower decks are never drawn under/over the current deck.
3. **The approved art is in the game (anchors approved by the user 2026-12-21).** Floors, walls, stations, furniture, crew, Stewards and portraits are drawn from `assets/art/` through `Core/Art.cs`; never fall back to flat colour blocks for these. Still greybox on purpose: Phase 1 loot pickups (glowing coloured blocks), all UI panels (CRT placeholder) and audio (synthesised in `scripts/Audio/Sfx.cs`). New art must match the Art contract and be logged below. Sprites exist in ONE facing (lower right, mirrored for left); there are no back views or walk frames yet.
4. **Zero windows** in the Phase 2 tank. External threats exist ONLY as radar blips (when Radar is manned and powered), hull thuds (camera shake + sound) and log text.
5. **Stewards** (official name; crew slang "golems"): two synthetic units that start **docked in their own bolted bays on Deck 3**, need battery + oil upkeep, and obey the **A.E.G.I.S. Command Terminal above the Commander** (Compliance < 20 = ROGUE: they refuse the Commander and sabotage).
   - The Command AI is named **A.E.G.I.S.** everywhere (code, UI, logs, Steward lore). The old name "M.O.T.H.E.R." is retired — never reintroduce it.
8. **Phase 2 is turn-based, Phase 1 stays real-time.** Phase 1 keeps its live 60-second scramble. Phase 2 has NO live clock: Morning A.E.G.I.S. terminal -> Breakfast briefing in the galley -> paused Planning -> END DAY / EXECUTE SHIFT resolves 4 watches, pausing on every event with a decision modal.
9. **The tank is a home, not a row of posts.** People wake in bunks, eat at the table, wash, relax and sleep in real places on Deck 2. The Commander's daily choices are about people (plates, showers, rest, promises) as much as stations. Every perimeter wall carries built-in fixtures; only the war table, dining table and core are islands. Lit wall fixtures must never read as windows.
6. **Scripts stay modular, ~300–400 lines max.** Split by system (see map below) rather than growing a file.
7. Art follows the **Art contract** below, word for word.

## Script map
| Area | Files |
|---|---|
| Root / scene flow | `scripts/Main.cs` (Phase 1 -> Phase 2 swap, game-over/restart, `--smoke`, `--shots=`) |
| Iso + drawing | `Core/Iso.cs`, `Core/IsoDraw.cs` (shapes, labels, glows), `Core/Art.cs` (loads `assets/art/`, draws floor tiles, blocks, standing and lying people, portraits) |
| Grid + A* | `Core/DeckGrid.cs` (ASCII decks), `Core/Pathfinder.cs` (multi-deck A*, lift `L` cells link decks) |
| Items / carry | `Core/Items.cs` (Small 1 / Medium 2 / Large 3), `Core/CarryInventory.cs` (6 slots) |
| Crew | `Core/CrewMember.cs`, `Core/Needs.cs` (Share, CareKind, ShiftKind, Activity), `Core/CrewRoster.cs` (Commander + 5 crew + 2 Stewards), `Core/GameState.cs` (banked loot, ABANDONED flags) |
| Phase 1 | `Phase1/ShipLayout.cs`, `ShipScene.cs` (60s timer, movement, [E] wake/grab, hatch banking), `ShipRenderer.cs`, `ShipHud.cs` |
| Phase 2 | `Phase2/TankLayout.cs` (3 decks + stations, `BackWall`/`LeftWall` fixture letters), `TankScene.cs` (deck toggle, click-assign, END DAY), `TankRenderer.cs`, `DayCycle.cs` (Morning -> Planning -> Resolving/Event state machine), `TankSim.cs` (per-watch power/noise/heat/hull/stores/stewards), `DailyLife.cs` (shifts, needs, plates, care slots, quota audit, promises, theft), `TankRoutine.cs` (where people physically go each watch), `Briefing.cs` (who says what + replies), `BriefingVoices.cs` (all breakfast lines), `TankArt.cs` (which art tile goes on which floor, wall and station cell), `Threat.cs` (contacts, thuds, firing), `SimEvents.cs` (decision modals), `GameEvent.cs`, `AegisTerminal.cs` (daily directive Obey/Defy/Defer + abandoned-crew comms), `Directives.cs` (order deck) |
| UI | `UI/UiKit.cs`, `UI/TankHud.cs` (planning controls), `UI/TerminalOverlay.cs` (full-screen morning CRT), `UI/BriefingPanel.cs` (breakfast), `UI/CarePanel.cs` (crew care sheet), `UI/EventModal.cs`, `UI/CrewBar.cs` (U-boat crew strip), `UI/RadarDisplay.cs` |
| Tests | `Tests/SmokeTests.cs` (carry/layout/Phase 1), `Tests/TankSmokeTests.cs` (day loop), `Tests/DailyLifeTests.cs` (briefing, plates, care, shifts, promises), `Tests/BalanceProbe.cs` (plays a sensible week), `Tests/AnchorPreview.cs` (style reference room, `scenes/ArtAnchors.tscn`), `Tests/ScreenshotTool.cs` |

## Phase 2 day loop
1. **Morning terminal** (full-screen): status, overnight log, distorted abandoned-crew comms, today's directive -> OBEY / DEFY / DEFER (defer once: -4 compliance, re-transmitted). Must be answered.
2. **Breakfast briefing** (`DayPhase.Briefing`): crew wake in their bunks (day 1: under the hull hatch), pass the kitchen for coffee and gather at the Deck 2 dining table. Every surviving crewmate says one CONCERN / COMPLAINT / SUGGESTION / OPINION, picked by score from needs, resentment, belief, overnight events and today's directive answer; topics avoid repeating. Reply with `1`-`3` or click. Many replies are **promises**, checked at lights out (kept +8 trust, broken -12 trust +10 resentment). Leaving someone unanswered: -4 trust.
3. **Planning** (paused): the **Crew Care & Rations** sheet opens first (`C` toggles). Per person: food and water NONE / LOW (1/2) / NORM (1) / XTRA (1 1/2), shift DAY / NIGHT / DOUBLE. One SHOWER, one REST and one MED slot per day for the whole crew. Then click crew/Steward -> station, Silent Running, Steward upkeep, **END DAY** (`Enter`).
4. **Resolution**: 4 watches (0600/1200/1800/0000). On-shift crew stand at their post; off-shift crew eat, wash, relax, get treated and sleep on Deck 2. Events pause on a modal.
5. **Lights out**: plates issued, care applied, promises settled, quota audited, thefts happen, next morning.

### People rules
- Needs 0-100: Hunger, Thirst, Fatigue (high = bad), Hygiene (high = good). Per day: hunger +35 -40 x share, thirst +45 -50 x share. Hunger or thirst >= 70 costs health.
- **Everyone sees every plate.** Resentment grows with the gap to the best plate (x1.5 if the Commander's is best, x1.5 for Paranoid crew); the favoured gain trust. Equal hardship causes hunger but no resentment. Stores running short cut all plates equally.
- Resentment >= 70: rations go missing overnight. >= 85: refuses posts (will still rest).
- DAY = watches 1-2, NIGHT = 3-4, DOUBLE = all four (very tiring; loses the last watch if given a care slot). Stewards work all four, and never use living spaces.
- A.E.G.I.S. 7-ALPHA obeyed = food quota 75% for 3 days: the Commander chooses who goes short. Over quota -8 compliance per day, within +2.
- 0 health = dead: no plate, no post, no voice.

## Station rules (per watch)
Radar unmanned/silent = blind (blind contacts are just hull scrapes) · Scope unmanned = cannot fire · Kitchen/replicator manned = 1 puck -> 2 rations · Reactor unmanned = +12 heat (+5 silent), manned -12, coolant station -12 more (-5 coolant); crossing 85 raises REACTOR SPIKE · Hull hatch manned = +5 hull · Silent Running = power 15, noise 5, radar/guns dead, cold +25 · Medbay manned = worst-off person +15 health (0.25 medkit) · Bunks / washroom / dining / downtime corner can be assigned as a rest day · Contacts close in by noise; within 15 range = HULL IMPACT (-12 hull).

## Build & verify (Linux container)
```bash
# one-time toolchain: Godot 4.8 mono at /opt/godot (symlink `godot`), dotnet-sdk-10.0, export templates in ~/.local/share/godot/export_templates/4.8.stable.mono
dotnet build                                            # compile C#
godot --headless --path . --import                      # first run only
godot --headless --path . -- --smoke                    # smoke tests, exit code 0 = pass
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
3. Press **F5** (Play). Godot compiles the C# itself, then runs `res://scenes/Main.tscn` -> `res://scripts/Main.cs` -> Phase 1. Standing in the DROP HATCH at 00:00 (or pressing `Enter` there) leads to Phase 2.

| Error | Cause |
|---|---|
| `No loader found for resource: res://scripts/Main.cs` / `referenced non-existent resource` | Standard Godot opened; use the .NET edition. The file is NOT missing or miscased. |
| `Cannot instantiate C# script because the associated class could not be found` | C# not compiled: install the .NET 10 SDK, restart Godot, press F5, read the MSBuild tab. |

## Controls
Phase 1: WASD/Arrows sprint · `E`/click grab or bark orders · step into DROP HATCH to bank · `Enter` in hatch seals early.
Phase 2: breakfast `1`-`3` reply, `Enter` when all answered · `C` crew care sheet · `1`/`2`/`3` or Up/Down decks · click crew/card, then click station (any deck, routes via lift) · `Space` Silent Running (planning) · `Enter` close terminal / END DAY · `1`-`3` pick event options · WASD pan · wheel zoom · RMB/Esc deselect · `F11` fullscreen · `R` restart after game over. Firing happens through event choices.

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

Anchor batch 105 (approved 2026-12-21) + integration batch 130. Free, made by cropping or cutting existing art: `low.png` kerbs, `portrait_steward.png`.

## Status
- 2026-12-21: greybox prototype v0.1 — both phases playable, 61/61 smoke checks pass, Windows x86_64 build exported.
- 2026-12-21: v0.2 — Phase 2 pivoted to turn-based daily cycle (morning terminal, paused planning, watch resolution with event modals); M.O.T.H.E.R. renamed A.E.G.I.S.; Deck 3 framing fixed (right panel narrowed to 300px, zoom 1.12). 75/75 smoke checks. No exe built (editor testing).
- 2026-12-21: "missing `res://scripts/Main.cs`" report: repo paths/casing were correct; reproduced by opening the project in non-.NET Godot. Clean clone + .NET editor + F5 verified through Phase 1 -> Phase 2. Added editor launch steps; no code changes.
- 2026-12-21: v0.3 — living-tank loop: breakfast briefing, per-crew plates, shower/rest/med slots, shifts, promises, trust/resentment, quota audits; Deck 2 rebuilt as a home; stations moved into the bulkheads on all decks; art contract locked and first anchor batch generated (review scene `scenes/ArtAnchors.tscn`, F6). 112/112 smoke checks. No exe built.
- 2026-12-21: v0.4 — approved art integrated in both phases: art floors and fixture walls, station machines and furniture, six crew sprites and portraits, Stewards (eye turns amber then red as compliance falls), portraits in the crew strip and breakfast panel. `assets/anchors` moved to `assets/art`; greybox `WallFixtures.cs` removed. Loot pickups and UI panels still placeholder. 112/112 smoke checks. No exe built.
