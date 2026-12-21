# Radio transmissions

Every `.json` file in this folder is loaded by `scripts/Phase2/RadioData.cs` when the tank starts. Add files freely; ids must be unique.

```json
{ "transmissions": [ {
  "id": "unique_id",            // required
  "freq": 104.7,                // required, MHz, 88.0 - 148.0
  "source": "NUMBERS STATION",  // who appears to be sending
  "kind": "voice",              // voice | numbers | beacon | command | distress | music | tone (picks the sound)
  "title": "Short dossier title",
  "text": "What is heard once the carrier locks.",
  "clue": "One-line summary kept in the dossier.",
  "strength": 0.8,              // 0-1. Below 0.7 it only locks with someone posted at the radio (x1.25)
  "width": 0.5,                 // MHz either side of freq where it can be heard
  "day_from": 1, "day_to": 9999,// days it is on the air
  "requires": ["abandoned"],    // abandoned | no_abandoned | rogue | quota
  "stress": 0, "compliance": 0  // one-off effect on the crew the first time it is intercepted
} ] }
```

Placeholders in `title`, `text` and `clue`: `{abandoned}` (name of a crewmate left at the hatch), `{compliance}`, `{day}`.
