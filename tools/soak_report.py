#!/usr/bin/env python3
"""Turns the lines written by the campaign soak (tools/soak.sh) into tables.
   python3 tools/soak_report.py runs.jsonl > report.md"""
import json, sys, statistics as st
from collections import Counter, defaultdict
from soak_crews import crews

runs = [json.loads(l) for l in open(sys.argv[1]) if l.strip()]
runs.sort(key=lambda r: r["seed"])
TIERS = ["Novice", "Typical", "Expert"]
STORES = ["rations", "water", "pucks", "coolant", "shells", "ammo", "medkits", "spares", "fuel"]
STATE = ["hull", "heat", "morale", "compliance", "alignment", "crew"]

def pct(xs, p):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(p / 100 * len(xs)))] if xs else float("nan")
def band(xs): return f"{pct(xs,10):.0f} / {st.median(xs):.0f} / {pct(xs,90):.0f}" if xs else "-"
def share(n, d): return f"{100*n/d:.0f}%" if d else "-"
def table(head, rows):
    print("| " + " | ".join(head) + " |"); print("|" + "---|" * len(head))
    for r in rows: print("| " + " | ".join(str(c) for c in r) + " |")
    print()

def groups():
    yield "ALL", runs
    for t in TIERS: yield t.upper(), [r for r in runs if r["tier"] == t]

print(f"# Campaign soak: {len(runs)} runs\n")
print("Bands are 10th percentile / median / 90th percentile.\n")

print("## How runs end\n")
print("A run that reaches one of the nine endings at Zero Point is a finished run, whatever happens after it. KEEP WALKING does not undo an ending.\n")
rows = []
for name, g in groups():
    if not g: continue
    done = [r for r in g if r.get("ending")]
    open_ = [r for r in g if not r.get("ending")]
    lost = [r for r in open_ if r["end"] == "lost"]
    why = Counter(r["why"] for r in g if r["end"] == "lost")
    rows.append([name, len(g), share(len(done), len(g)), band([r["reached"]["ending"] for r in done]) if done else "-", band([r.get("ending_hull", 0) for r in done]) if done else "-",
                 share(len(lost), len(g)), band([r["days"] for r in lost]) if lost else "-", share(sum(r["end"] != "lost" and r["end"] != "hung" for r in open_), len(g)),
                 share(sum(r["end"] == "hung" for r in g), len(g)), share(sum(r["end"] == "lost" for r in done), len(done)) if done else "-", "; ".join(f"{k} x{v}" for k, v in why.most_common(3)) or "-"])
table(["players", "runs", "reached an ending", "day of the ending", "hull at the ending", "lost before an ending", "day lost", "no ending at the day cap", "hung", "of the finished, lost afterwards", "lost to"], rows)
ends = Counter(r["ending"] for r in runs if r.get("ending"))
table(["ending", "runs", "by stance"], [[k, v, ", ".join(f"{s} {n}" for s, n in Counter(r["stance"] for r in runs if r.get("ending") == k).most_common())] for k, v in ends.most_common()])
rows = []
for name, g in groups():
    if not g: continue
    rows.append([name] + [share(sum(1 for r in g if f"layer_{n}" in r["reached"]), len(g)) for n in range(2, 10)])
table(["players", "reached Circle II", "III", "IV", "V", "VI", "VII", "VIII", "IX"], rows)
for s in ["Mixed", "Loyal", "Defiant"]:
    g = [r for r in runs if r["stance"] == s]
    if g: print(f"- {s}: lost before an ending {share(sum(r['end']=='lost' and not r.get('ending') for r in g), len(g))}, final compliance {band([r['daily'][-1]['compliance'] for r in g])}, final alignment {band([r['daily'][-1]['alignment'] for r in g])}")
print()

crews(runs)
print("## The day each thing is reached\n")
keys = ["mission_1", "door_3d", "lift", "mission_2", "rescue", "mission_3", "mission_4", "mission_5", "mission_6", "mission_7", "mission_8", "mission_9", "mission_10", "ending", "stewards", "interfering", "rogue"] + ["door_" + d for d in ["1c", "3c", "1a", "2b", "3a", "1b", "2a", "3b"]]
rows = []
for k in keys:
    row = [k]
    for name, g in groups():
        got = [r["reached"][k] for r in g if k in r["reached"]]
        row.append(f"{share(len(got), len(g))}: {band(got)}" if got else "0%")
    rows.append(row)
table(["reached (share of runs: day)"] + [n for n, _ in groups()], rows)

print("## Soft-locks\n")
stuck = [r for r in runs if r["stalled"] >= 5 or r["end"] == "hung" or r["count"].get("dead_card")]
never = [r for r in runs if "lift" not in r["reached"] and r["days"] >= 12]
print(f"- Runs where nothing moved for 5 days or more, the day would not end, or a card had no option open: **{len(stuck)}**")
for r in stuck[:12]: print(f"  - seed {r['seed']} {r['tier']}/{r['stance']}: {r['end']} {r['why']} stalled {r['stalled']} ({r['stalled_at']})")
print(f"- Runs that lasted 12 days and never got the cargo lift running: **{len(never)}** {[r['seed'] for r in never][:20]}")
print(f"- Longest stand-still, days: {band([r['stalled'] for r in runs])}\n")

print("## Starvation and deaths\n")
rows = []
for name, g in groups():
    if not g: continue
    days = sum(r["days"] for r in g)
    deaths = Counter(d.split()[-1] for r in g for d in r["deaths"])
    rows.append([name, share(sum(r["count"].get("food_cut", 0) for r in g), days), share(sum(r["count"].get("water_cut", 0) for r in g), days),
                 share(sum(1 for r in g if r["count"].get("food_cut", 0) >= 3), len(g)), share(sum(1 for r in g if r["count"].get("water_cut", 0) >= 3), len(g)),
                 share(sum(1 for r in g if r["deaths"]), len(g)), ", ".join(f"{k} {v}" for k, v in deaths.most_common()) or "none",
                 f"{sum(r['count'].get('theft', 0) for r in g) / len(g):.1f}"])
table(["players", "days plates were cut", "days cups were cut", "runs with 3+ hungry days", "runs with 3+ dry days", "runs with a death", "deaths by cause", "thefts a run"], rows)

def at(r, day):
    for d in r["daily"]:
        if d["day"] == day: return d
    return None
for name, g in groups():
    if not g: continue
    print(f"## Stores and state by day: {name}\n")
    rows = []
    for day in [1, 2, 4, 6, 8, 10, 13, 16, 20, 25, 30, 40, 50, 60]:
        snaps = [at(r, day) for r in g]; snaps = [s for s in snaps if s]
        if len(snaps) < max(3, len(g) // 10): continue
        rows.append([day, len(snaps), f"{st.median(s['done'] for s in snaps):.0f}"] + [band([s[k] for s in snaps]) for k in STORES + STATE] + [f"{st.median(s['hunger'] for s in snaps):.0f}/{st.median(s['thirst'] for s in snaps):.0f}"])
    table(["day", "runs", "missions"] + STORES + STATE + ["worst hunger/thirst"], rows)

print("## The 90 seconds\n")
rows = []
for name, g in groups():
    res = [r["rescue"] for r in g if r["rescue"]]
    if not res: rows.append([name, "0%"] + ["-"] * 6); continue
    rows.append([name, share(len(res), len(g)), share(sum(x["people_saved"] for x in res), sum(x["people_alive"] for x in res)), share(sum(x["saved"] == x["alive"] for x in res), len(res)),
                 f"{st.mean(x['loot'] for x in res):.1f}", share(sum(x["ledger"] for x in res), len(res)), share(sum(x["dragged"] for x in res), len(res)), band([x["left"] for x in res])])
table(["players", "runs that went in", "living people brought out", "everybody alive out", "items carried out", "ledger out", "dragged out", "seconds left"], rows)

print("## Pace\n")
rows = []
for name, g in groups():
    if not g: continue
    days = sum(r["days"] for r in g)
    kinds = Counter()
    for r in g:
        for k, v in r["count"].items():
            if k.startswith("card_"): kinds[k[5:]] += v
    story = sum(1 for r in g for d in r["daily"] if d["story"] > 0)
    rows.append([name, f"{sum(kinds.values())/days:.1f}", share(story, sum(len(r['daily']) for r in g)), ", ".join(f"{k} {v/days:.2f}" for k, v in kinds.most_common(8)),
                 f"{sum(r['count'].get('shots',0) for r in g)/len(g):.0f}", f"{sum(r['count'].get('impact',0) for r in g)/len(g):.1f}", f"{sum(r['count'].get('hid',0) for r in g)/len(g):.1f}"])
table(["players", "cards a day", "days with a story card", "cards a day by kind", "shots a run", "hull impacts a run", "times hidden a run"], rows)
