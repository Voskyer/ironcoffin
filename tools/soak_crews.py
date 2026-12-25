#!/usr/bin/env python3
"""The other half of the soak report (v0.35): the same runs by head count, Hale, terminal and loaf, with stores per mouth, air and expeditions.
   Called by soak_report.py; alone: python3 tools/soak_crews.py runs.jsonl"""
import json, sys, statistics as st
from collections import Counter

DAYS = [2, 5, 10, 15, 20, 25, 30, 40, 50, 60]

def med(xs): return st.median(xs) if xs else float("nan")
def share(n, d): return f"{100*n/d:.0f}%" if d else "-"
def band(xs, f="{:.0f}"):
    xs = sorted(xs)
    if not xs: return "-"
    at = lambda p: f.format(xs[min(len(xs) - 1, int(p * len(xs)))])
    return f"{at(.1)} / {at(.5)} / {at(.9)}"
def table(head, rows):
    print("| " + " | ".join(head) + " |"); print("|" + "---|" * len(head))
    for r in rows: print("| " + " | ".join(str(c) for c in r) + " |")
    print()

def outcome(name, g):
    done = [r for r in g if r["ending"]]
    days = sum(len(r["daily"]) for r in g)
    # the days that count: before the ending, or all of them if there was none
    def road(r): return [d for d in r["daily"] if d["day"] <= r["reached"].get("ending", 999)]
    way = [d for r in g for d in road(r)]
    return [name, len(g), share(len(done), len(g)), band([r["reached"]["ending"] for r in done]), band([r["ending_hull"] for r in done]),
            share(sum(r["end"] == "lost" and not r["ending"] for r in g), len(g)), share(sum(r["end"] == "lost" and bool(r["ending"]) for r in g), len(g)), share(sum(bool(r["deaths"]) for r in g), len(g)),
            share(sum(r["count"].get("food_cut", 0) for r in g), days), share(sum(r["count"].get("food_cut", 0) >= 3 for r in g), len(g)), share(sum(r["count"].get("water_cut", 0) for r in g), days),
            share(sum(d["hunger"] >= 70 for d in way), len(way)), f"{med([d['morale'] for d in way]):.0f}"]
HEAD = ["runs with", "runs", "reached an ending", "day of it", "hull at it", "lost before it", "lost after it", "a death", "days plates cut", "runs with 3+ cut days", "days cups cut", "days somebody starves", "morale on the way"]

def crews(runs):
    runs = [r for r in runs if r.get("plan")]
    if not runs: return
    sizes = sorted({r["plan"]["crew"] for r in runs})
    print("## By head count\n\nHead count = crew aboard from the first day, the Commander included. Whoever is taken in on the way comes on top (`mouths`).\n")
    rows = [outcome(f"{n} crew", [r for r in runs if r["plan"]["crew"] == n]) for n in sizes]
    rows += [outcome(f"{n} crew, {t}", [r for r in runs if r["plan"]["crew"] == n and r["tier"] == t]) for n in sizes for t in ["Novice", "Typical", "Expert"]]
    table(HEAD, rows)
    print("## Male and female Hale, the terminal, the loaf, the surgeon\n")
    cut = lambda f: sorted({f(r) for r in runs})
    rows = [outcome("Hale " + h, [r for r in runs if r["plan"]["hale"] == h]) for h in "MF"]
    rows += [outcome("terminal " + (k or "alive"), [r for r in runs if r["plan"]["dark"] == k]) for k in cut(lambda r: r["plan"]["dark"])]
    rows += [outcome("loaf: " + k, [r for r in runs if r["plan"]["loaf"] == k]) for k in cut(lambda r: r["plan"]["loaf"])]
    rows += [outcome("surgeon: " + k, [r for r in runs if r["plan"]["ward"] == k]) for k in cut(lambda r: r["plan"]["ward"])]
    table(HEAD, rows)
    ends = Counter(r["ending"] or "(none)" for r in runs)
    table(["ending", "all"] + [f"{n} crew" for n in sizes] + ["terminal alive", "terminal dark"], [[k, n] + [sum(r["ending"] == k or k == "(none)" and not r["ending"] for r in runs if r["plan"]["crew"] == c) for c in sizes]
          + [sum((r["ending"] or "(none)") == k for r in runs if bool(r["plan"]["dark"]) == d) for d in (False, True)] for k, n in ends.most_common()])

    for key, name, f in [("food", "Days of food aboard (rations and two a puck, over what is issued a day)", lambda d: (d["rations"] + 2 * d["pucks"]) / max(1, d["issue"])),
                         ("water", "Days of water aboard", lambda d: d["water"] / max(1, d["mouths"])), ("mouths", "Mouths", lambda d: d["mouths"]), ("hull", "Hull", lambda d: d["hull"])]:
        print(f"### {name}\n")
        rows = []
        for n in sizes:
            rows.append([f"{n} crew"] + [band([f(d) for r in runs if r["plan"]["crew"] == n for d in r["daily"] if d["day"] == day], "{:.1f}" if key in ("food", "water") else "{:.0f}") for day in DAYS])
        table(["", *[f"day {d}" for d in DAYS]], rows)
    print("### Other stores, median, by head count\n")
    rows = []
    for k in ["pucks", "ammo", "shells", "fuel", "coolant", "medkits", "spares", "batteries"]:
        for n in sizes: rows.append([k, n] + [f"{med([d[k] for r in runs if r['plan']['crew'] == n for d in r['daily'] if d['day'] == day]):.0f}" for day in DAYS])
    table(["store", "crew", *[f"day {d}" for d in DAYS]], rows)

    print("### Food by what was done with the loaf (days aboard, 5 to 25 days after the Salt Cistern was given)\n")
    rows = []
    for k in cut(lambda r: r["plan"]["loaf"]):
        for n in sizes:
            g = [r for r in runs if r["plan"]["loaf"] == k and r["plan"]["crew"] == n]
            def since(r, x): return next(((d["rations"] + 2 * d["pucks"]) / max(1, d["issue"]) for d in r["daily"] if d["day"] == r["reached"].get("mission_5", 999) + x), None)
            rows.append([k, n] + [band([v for v in (since(r, x) for r in g) if v is not None], "{:.1f}") for x in (1, 5, 10, 15, 25)])
    table(["loaf", "crew", "+1 day", "+5", "+10", "+15", "+25"], rows)

    trips = [dict(t, tier=r["tier"]) for r in runs for t in r["trips"]]
    print(f"## Parties on foot: {len(trips)} in {len(runs)} runs\n\nBottles are filled again aboard, so there is no store of them to run out: what counts is how much of the air that was carried was breathed.\n")
    rows = []
    for t in ["Novice", "Typical", "Expert"]:
        for s in sorted({x["site"] for x in trips}):
            g = [x for x in trips if x["site"] == s and x["tier"] == t]
            if g: rows.append([t, s, len(g), f"{st.mean(x['bottles'] for x in g):.1f}", share(sum(x["air"] for x in g), sum(x["air_max"] for x in g)), band([x["least"] for x in g]), share(sum(x["choked"] > 0 for x in g), len(g)),
                               share(sum(x["torn"] > 0 for x in g), len(g)), f"{st.mean(x['fights'] for x in g):.1f}", share(sum(x["down"] > 0 for x in g), len(g)), f"{st.mean(x['hurt'] for x in g):.0f}", share(sum(x["machines"] > 0 for x in g), len(g)), f"{st.mean(x['ammo'] for x in g):.1f}", f"{st.mean(x['fuel'] for x in g):.1f}"])
    table(["players", "place", "trips", "bottles taken", "air breathed", "least left in a bottle, %", "somebody ran out", "a suit torn", "fights", "somebody put down", "health lost, all three", "a machine lost", "ammo", "fuel"], rows)
    print("## Bench and cage\n")
    table(["crew", "pucks from the bench a run", "strangers let in", "let in, never alone", "sent down", "aboard at the end"], [[n] + [f"{st.mean(r['count'].get(k, 0) for r in runs if r['plan']['crew'] == n):.1f}" for k in ["lab_pucks", "recruit_clear", "recruit_doubt", "recruit_away"]]
          + [f"{st.mean(r['plan']['recruits'] for r in runs if r['plan']['crew'] == n):.1f}"] for n in sizes])

if __name__ == "__main__": crews([json.loads(l) for l in open(sys.argv[1]) if l.strip()])
