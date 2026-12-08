#!/bin/sh
# T1-T10 tables from the Tas outputs of run-pr234-tas.ps1. Writes into out/.
cd "$(dirname "$0")"
mkdir -p out
IDS="M0-R M1-F M1-R M2-F M2-R"

# Per model: areas by (zone, linked zone, type, BE, BEType, ghost), summed over surfaces, from tbd-surfaces.
for id in $IDS; do
  f=runs/$id/$id-surfaces.txt; [ -f "$f" ] || continue
  awk -v OFS='\t' '
    /^zone \x27/ { z = $0; sub(/^zone \x27/, "", z); sub(/\x27$/, "", z); next }
    /^  tbd/ {
      type = $1; area = $2
      be = $0; sub(/.*BE=\x27/, "", be); sub(/\x27 BEType=.*/, "", be)
      bt = $0; sub(/.*BEType=/, "", bt); sub(/ .*/, "", bt)
      gh = $0; sub(/.*ghost=/, "", gh); sub(/ .*/, "", gh)
      lk = $0; sub(/.*-> \x27/, "", lk); sub(/\x27$/, "", lk)
      k = z OFS lk OFS type OFS be OFS bt OFS gh; s[k] += area; n[k]++
    }
    END { for (k in s) printf "%s\t%.2f\t%d\n", k, s[k], n[k] }' "$f" | sort > out/tas-areas-$id.tsv
  # T3: every link has a reciprocal link of equal area (same BE), counted per surface
  awk '
    /^zone \x27/ { z = $0; sub(/^zone \x27/, "", z); sub(/\x27$/, "", z); next }
    /^  tbdLink/ { area = $2; be = $0; sub(/.*BE=\x27/, "", be); sub(/\x27 BEType=.*/, "", be); lk = $0; sub(/.*-> \x27/, "", lk); sub(/\x27$/, "", lk)
                   a[z "|" lk "|" be "|" area]++; total++ }
    END { bad = 0; for (k in a) { split(k, p, "|"); r = p[2] "|" p[1] "|" p[3] "|" p[4]; if (a[r] != a[k]) { bad++; print "UNPAIRED " k " x" a[k] " reciprocal x" (a[r] + 0) } }
          print "links " total ", unpaired keys " bad }' "$f" > out/t3-links-$id.txt
done

# T2/T4/T5: M1 vs M2 per order, keyed as above
for o in F R; do
  join -t "$(printf '\t')" -a1 -a2 -e MISSING -o 0,1.2,2.2 \
    <(awk -F'\t' -v OFS='\t' '{print $1"|"$2"|"$3"|"$4"|"$5"|"$6, $7}' out/tas-areas-M1-$o.tsv | sort) \
    <(awk -F'\t' -v OFS='\t' '{print $1"|"$2"|"$3"|"$4"|"$5"|"$6, $7}' out/tas-areas-M2-$o.tsv | sort) \
    | awk -F'\t' '$2 != $3' > out/t2-M1-vs-M2-$o.txt
done

# T1/T9: zone volumes and loads, M1 vs M2 per order
for o in F R; do
  join -t, -a1 -a2 -e MISSING -o 0,1.3,2.3,1.4,2.4,1.5,2.5,1.6,2.6 \
    <(tail -n +2 runs/M1-$o/M1-$o-zones.csv | cut -d, -f1,3- | sort -t, -k1,1) \
    <(tail -n +2 runs/M2-$o/M2-$o-zones.csv | cut -d, -f1,3- | sort -t, -k1,1) > out/t9-M1-vs-M2-$o.csv
done
