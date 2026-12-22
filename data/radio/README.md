# Radio transmissions

Every `.json` file in this folder is loaded by `scripts/Phase2/RadioData.cs` when the hull starts. Add files freely; ids must be unique. `requires`, `effects` and `{tokens}` work exactly as described in `data/README.md`.

| File | What it holds |
|---|---|
| `command.json` | A.E.G.I.S. beacons, the numbers station, encrypted pings that cross-reference orders |
| `hulls.json` | Other hulls (LAZARUS, MERCY OF KANE, VESPER, RAMPART, ANVIL-6, HALCYON) |
| `strangers.json` | Scavengers, the Congregation of the Quiet, the town, things that should not be on the air |
| `alone.json` | The only things on the air during Mission 1: machines, recordings, noise |
| `abandoned.json` | Scripts spoken by whoever was left at the hatch, on their own suit radio |

```json
{ "transmissions": [ {
  "id": "unique_id",
  "freq": 104.7,
  "source": "NUMBERS STATION",
  "kind": "voice",
  "title": "Short dossier title",
  "text": "What is heard once the carrier locks.",
  "clue": "What you make of it. Shown as the NOTE on the dossier page.",
  "claim": "What A.E.G.I.S. says about it. Shown beside the text in the dossier.",
  "strength": 0.8,
  "width": 0.5,
  "day_from": 1, "day_to": 9999,
  "requires": ["defied_44_hatch", "!lazarus_dead"],
  "stress": 0, "compliance": 0,
  "effects": { "flags": ["proof_numbers"], "schedule": [ { "id": "44-ECHO", "days": 1 } ] }
} ] }
```

- `id`, `source`, `kind`, `title`, `text`, `clue` are required. `freq` is required unless `cast` is set.
- `freq`: MHz, 88.0 to 148.0. `width`: MHz either side where it can be heard.
- `kind` picks the sound: `voice numbers beacon command distress music tone`.
- `sound` (optional): another loop than the kind's own, one of `voice voices music choir numbers beacon command distress tone burst knock open` (`Audio/RadioVoices.cs` says what each is like). Pick the one the text describes.
- `alone: true`: on the air only while the crew is alone, when nothing else is. No living voice.
- `strength`: 0 to 1. Below 0.7 it only locks with someone posted at the radio (x1.25).
- `stress`, `compliance`, `effects`: applied once, the first time it is intercepted. Locking a signal sets the flag `heard_<id>`, so orders, crew lines and other signals can react to it.
- Two signals may share a frequency only if they can never be on the air together (different days, or opposite `requires`).

## Abandoned crew (`"cast": "abandoned"`)

Leave out `freq`. The script is copied once per crewmate and only plays for someone who really was abandoned, on that person's suit frequency: Okafor 94.2, Brandt 95.2, Reyes 96.2, Tanaka 97.2, Volkova 98.2, Pereira 93.3, Novak 99.2, Kessler 100.2. **Keep 92.8 to 100.8 MHz free for these.** Use `{abandoned}` / `{abandoned_last}` for their name and `{survivor}` for someone still aboard. Stage the scripts with `day_from` / `day_to` (pleading, then rage, then paranoia). Their effects can lie to the hull: `"ghost": true` paints a false radar contact for the day.
