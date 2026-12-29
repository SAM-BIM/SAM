# map-cells.awk REF=staged-spaces.csv new-spaces.csv : match each new cell to the reference cell by volume and bounding box
BEGIN { FPAT = "([^,]*)|(\"[^\"]*\")" }
function bb(s, a,   t) { gsub(/"/, "", s); split(s, t, /[ ]+|\.\./); a[1]=t[2];a[2]=t[3];a[3]=t[5];a[4]=t[6];a[5]=t[8];a[6]=t[9] }
FNR == 1 { next }
FILENAME == REF { n++; rn[n] = $1; gsub(/"/, "", rn[n]); rv[n] = $5; bb($17, b); for (i = 1; i <= 6; i++) rb[n, i] = b[i]; next }
{ name = $1; gsub(/"/, "", name); v = $5; bb($17, b); best = 0; bs = 1e99
  for (j = 1; j <= n; j++) { s = 0; for (i = 1; i <= 6; i++) s += (b[i] - rb[j, i]) < 0 ? rb[j, i] - b[i] : b[i] - rb[j, i]; s += (v - rv[j] < 0 ? rv[j] - v : v - rv[j]) / 10; if (s < bs) { bs = s; best = j } }
  printf "%s\t%s\t%.3f\t%.3f\t%.4f\n", name, rn[best], v, rv[best], bs }
