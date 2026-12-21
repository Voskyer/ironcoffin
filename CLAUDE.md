# Iron Coffin — CLAUDE.md

Godot **4.8 (C# / .NET 10)** project. Fresh repo: nothing here comes from the earlier flat-diorama RPG — do not import its files, scripts or art rules.

## NON-NEGOTIABLE LOCKS
1. **Perspective: 100% 2:1 isometric diamond grid in every scene** (Phase 1 ship deck AND Phase 2 tank).
   - Tiles are 64x32 diamonds (`scripts/Core/Iso.cs`). All props/stations are extruded iso blocks anchored to grid cells.
   - NO flat front-facing/orthographic props, NO side-scroller cutaways, NO floating unanchored furniture.
2. **Stacked floor toggle:** the tank renders **one deck at a time** (`1`/`2`/`3`, Up/Down, PageUp/PageDown, or the UI floor tabs). Lower decks are never drawn under/over the current deck.
3. **Greybox only — PixelLab spend = 0.** Crisp coloured diamond tiles, capsule/silhouette crew, glowing markers, CRT placeholder UI. Audio is synthesised in code (`scripts/Audio/Sfx.cs`). Do not call PixelLab until the user explicitly starts the art phase.
4. **Zero windows** in the Phase 2 tank. External threats exist ONLY as radar blips (when Radar is manned and powered), hull thuds (camera shake + sound) and log text.
5. **Stewards** (official name; crew slang "golems"): two synthetic units that start **docked in their own bolted bays on Deck 3**, need battery + oil upkeep, and obey the **A.E.G.I.S. Command Terminal above the Commander** (Compliance < 20 = ROGUE: they refuse the Commander and sabotage).
   - The Command AI is named **A.E.G.I.S.** everywhere (code, UI, logs, Steward lore). The old name "M.O.T.H.E.R." is retired — never reintroduce it.
8. **Phase 2 is turn-based, Phase 1 stays real-time.** Phase 1 keeps its live 60-second scramble. Phase 2 has NO live clock: Morning A.E.G.I.S. terminal -> paused Planning -> END DAY / EXECUTE SHIFT resolves 4 watches, pausing on every event with a decision modal.
6. **Scripts stay modular, ~300–400 lines max.** Split by system (see map below) rather than growing a file.
7. Art direction for later (not now): grimdark cartoon, thick black ink outlines, bolted industrial bulkheads (Nostromo + Event Horizon + Warhammer tank interiors), soot/rust/olive/amber/CRT-green palette.

## Script map
| Area | Files |
|---|---|
| Root / scene flow | `scripts/Main.cs` (Phase 1 -> Phase 2 swap, game-over/restart, `--smoke`, `--shots=`) |
| Iso + drawing | `Core/Iso.cs`, `Core/IsoDraw.cs` |
| Grid + A* | `Core/DeckGrid.cs` (ASCII decks), `Core/Pathfinder.cs` (multi-deck A*, lift `L` cells link decks) |
| Items / carry | `Core/Items.cs` (Small 1 / Medium 2 / Large 3), `Core/CarryInventory.cs` (6 slots) |
| Crew | `Core/CrewMember.cs`, `Core/CrewRoster.cs` (Commander + 5 crew + 2 Stewards), `Core/GameState.cs` (banked loot, ABANDONED flags) |
| Phase 1 | `Phase1/ShipLayout.cs`, `ShipScene.cs` (60s timer, movement, [E] wake/grab, hatch banking), `ShipRenderer.cs`, `ShipHud.cs` |
| Phase 2 | `Phase2/TankLayout.cs` (3 decks + stations), `TankScene.cs` (deck toggle, click-assign, END DAY), `TankRenderer.cs`, `DayCycle.cs` (Morning -> Planning -> Resolving/Event state machine), `TankSim.cs` (per-watch power/noise/heat/hull/stores/stress/stewards, rations at day end), `Threat.cs` (contacts, thuds, firing), `SimEvents.cs` (decision modals), `GameEvent.cs`, `AegisTerminal.cs` (daily directive Obey/Defy/Defer + abandoned-crew comms), `Directives.cs` (order deck) |
| UI | `UI/UiKit.cs`, `UI/TankHud.cs` (planning controls), `UI/TerminalOverlay.cs` (full-screen morning CRT), `UI/EventModal.cs`, `UI/CrewBar.cs` (U-boat crew strip), `UI/RadarDisplay.cs` |
| Tests | `Tests/SmokeTests.cs` (carry/layout/Phase 1), `Tests/TankSmokeTests.cs` (day loop), `Tests/ScreenshotTool.cs` |

## Phase 2 day loop
1. **Morning terminal** (full-screen, world paused): status summary, overnight log, distorted abandoned-crew comms, today's directive -> OBEY / DEFY / DEFER (defer once: -4 compliance, re-transmitted next morning). Must be answered before planning.
2. **Planning** (paused): click crew/Steward -> station (crew walk there; still-walking crew snap to post at END DAY), set rations NONE/HALF/FULL, toggle Silent Running, maintain Stewards, then **END DAY / EXECUTE SHIFT** (`Enter`).
3. **Resolution**: 4 watches (0600/1200/1800/0000). Each watch applies station outputs; any event (radar contact, hull impact, reactor spike, abandoned broadcast, Steward anomaly/sabotage) pauses on a modal (`1`-`3` or click). Rations/water issued at day end, then next morning.

## Station rules (per watch)
Radar unmanned/silent = blind (blind contacts are just hull scrapes) · Scope unmanned = cannot fire · Replicator manned = 1 puck -> 2 rations · Reactor unmanned = +12 heat (+5 silent), manned -12, coolant station -12 more (-5 coolant); crossing 85 raises REACTOR SPIKE · Hull hatch manned = +5 hull · Silent Running = power 15, noise 5, radar/guns dead, cold +25 · Contacts close in by noise; within 15 range = HULL IMPACT (-12 hull).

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
Phase 2: `1`/`2`/`3` or Up/Down decks · click crew/card, then click station (any deck, routes via lift) · `Space` Silent Running (planning) · `Enter` close terminal / END DAY · `1`-`3` pick event options · WASD pan · wheel zoom · RMB/Esc deselect · `F11` fullscreen · `R` restart after game over. Firing happens through event choices.

## PixelLab log
| Date | Asset | Credits | Quota left |
|---|---|---|---|
| — | none (greybox phase) | 0 | n/a |

## Status
- 2026-12-21: greybox prototype v0.1 — both phases playable, 61/61 smoke checks pass, Windows x86_64 build exported.
- 2026-12-21: v0.2 — Phase 2 pivoted to turn-based daily cycle (morning terminal, paused planning, watch resolution with event modals); M.O.T.H.E.R. renamed A.E.G.I.S.; Deck 3 framing fixed (right panel narrowed to 300px, zoom 1.12). 75/75 smoke checks. No exe built (editor testing).
- 2026-12-21: "missing `res://scripts/Main.cs`" report: repo paths/casing were correct; reproduced by opening the project in non-.NET Godot. Clean clone + .NET editor + F5 verified through Phase 1 -> Phase 2. Added editor launch steps; no code changes.
