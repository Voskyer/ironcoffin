# Iron Coffin — CLAUDE.md

Godot **4.8 (C# / .NET 10)** project. Fresh repo: nothing here comes from the earlier flat-diorama RPG — do not import its files, scripts or art rules.

## NON-NEGOTIABLE LOCKS
1. **Perspective: 100% 2:1 isometric diamond grid in every scene** (Phase 1 ship deck AND Phase 2 tank).
   - Tiles are 64x32 diamonds (`scripts/Core/Iso.cs`). All props/stations are extruded iso blocks anchored to grid cells.
   - NO flat front-facing/orthographic props, NO side-scroller cutaways, NO floating unanchored furniture.
2. **Stacked floor toggle:** the tank renders **one deck at a time** (`1`/`2`/`3`, Up/Down, PageUp/PageDown, or the UI floor tabs). Lower decks are never drawn under/over the current deck.
3. **Greybox only — PixelLab spend = 0.** Crisp coloured diamond tiles, capsule/silhouette crew, glowing markers, CRT placeholder UI. Audio is synthesised in code (`scripts/Audio/Sfx.cs`). Do not call PixelLab until the user explicitly starts the art phase.
4. **Zero windows** in the Phase 2 tank. External threats exist ONLY as radar blips (when Radar is manned and powered), hull thuds (camera shake + sound) and log text.
5. **Stewards** (official name; crew slang "golems"): two synthetic units that start **docked in their own bolted bays on Deck 3**, need battery + oil upkeep, and obey the **M.O.T.H.E.R. Command Terminal above the Commander** (Compliance < 20 = ROGUE: they refuse the Commander and sabotage).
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
| Phase 2 | `Phase2/TankLayout.cs` (3 decks + stations), `TankScene.cs` (deck toggle, click-assign), `TankRenderer.cs`, `TankSim.cs` (power/noise/heat/hull/stores/stress/shift/stewards), `Threat.cs` (contacts, thuds, firing), `MotherTerminal.cs` (orders + abandoned-crew comms) |
| UI | `UI/UiKit.cs`, `UI/TankHud.cs`, `UI/CrewBar.cs` (U-boat crew strip), `UI/RadarDisplay.cs` |
| Tests | `Tests/SmokeTests.cs`, `Tests/ScreenshotTool.cs` |

## Station rules (Phase 2)
Radar unmanned/silent = blind · Scope unmanned = cannot fire (blind fire wastes shells + noise) · Replicator unmanned = pucks don't become rations · Reactor unmanned = heat climbs (+0.5/s, manned -0.5/s, coolant station -0.5/s more) · Silent Running = power 15%, noise 5, radar/guns dead, cold + stress climb · Shift = 90s, 3 shifts/day, rations + water issued per human at shift end.

## Build & verify (Linux container)
```bash
# one-time toolchain: Godot 4.8 mono at /opt/godot (symlink `godot`), dotnet-sdk-10.0, export templates in ~/.local/share/godot/export_templates/4.8.stable.mono
dotnet build                                            # compile C#
godot --headless --path . --import                      # first run only
godot --headless --path . -- --smoke                    # smoke tests, exit code 0 = pass
xvfb-run -s "-screen 0 1600x900x24" godot --path . --rendering-driver opengl3 -- --shots=/tmp/shots   # screenshots
godot --headless --path . --export-release "Windows Desktop" build/windows/IronCoffin.exe          # only when asked
```
The user tests via Windows `.exe` builds — only export/zip when explicitly requested. Ship the exe **with** its `data_IronCoffin_windows_x86_64` folder (C# needs it). `build/` is git-ignored.

## Controls
Phase 1: WASD/Arrows sprint · `E`/click grab or bark orders · step into DROP HATCH to bank · `Enter` in hatch seals early.
Phase 2: `1`/`2`/`3` or Up/Down decks · click crew/card, then click station (any deck, routes via lift) · `Space` Silent Running · `F` fire · WASD pan · wheel zoom · RMB/Esc deselect · `F11` fullscreen · `R` restart after game over.

## PixelLab log
| Date | Asset | Credits | Quota left |
|---|---|---|---|
| — | none (greybox phase) | 0 | n/a |

## Status
- 2026-12-21: greybox prototype v0.1 — both phases playable, 61/61 smoke checks pass, Windows x86_64 build exported.
