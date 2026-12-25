#!/bin/bash
# Campaign soak: plays many whole runs headless through the real game and writes a balance report.
#   tools/soak.sh [RUNS=108] [DAYS=60] [TOURS=9] [OUT=/tmp/ironcoffin_soak]
# Four games run side by side, each with its own user folder, so no real save or setting is touched.
# RUNS should be a multiple of 108 (v0.35): three skills of player x three ways of answering A.E.G.I.S. x 11, 15 or 20 aboard x both Hales x the terminal kept or taken out.
# The loaf and the surgeon are dealt evenly over those (Tests/Soak/SoakCase.cs). 216 runs take about five minutes and give steadier numbers.
set -e
RUNS=${1:-108}; DAYS=${2:-60}; TOURS=${3:-9}; OUT=${4:-/tmp/ironcoffin_soak}
cd "$(dirname "$0")/.."
mkdir -p "$OUT"; rm -f "$OUT"/part*.jsonl
PER=$(( (RUNS + 3) / 4 ))
for i in 0 1 2 3; do
  FROM=$(( i * PER )); TO=$(( FROM + PER - 1 )); [ $TO -ge $RUNS ] && TO=$(( RUNS - 1 ))
  [ $FROM -gt $TO ] && continue
  mkdir -p "$OUT/home$i"
  XDG_DATA_HOME="$OUT/home$i" godot --headless --path . -- --soak=$FROM-$TO --soak-days=$DAYS --soak-tours=$TOURS --soak-out="$OUT/part$i.jsonl" > "$OUT/log$i.txt" 2>&1 &
done
wait
cat "$OUT"/part*.jsonl > "$OUT/runs.jsonl"
python3 tools/soak_report.py "$OUT/runs.jsonl" > "$OUT/report.md"
echo "$(wc -l < "$OUT/runs.jsonl") runs -> $OUT/report.md"
