#!/usr/bin/env bash
# The part of run.sh that runs in Ubuntu: all projects at the same time, and SMTx.App.Tests in eight parts.
set -uo pipefail
cd "$(dirname "$0")"
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT

one() { # <name of the part> <project> [arguments]
  local part=$1 program=$PWD/tests/SMTx.$2.Tests/bin/Release/net10.0/linux-x64/SMTx.$2.Tests; shift 2
  mkdir "$out/$part"
  # A network and a temporary folder of its own, because tests listen on a fixed port.
  TMPDIR=$out/$part timeout 300 unshare -rn sh -c 'ip link set lo up && exec "$@"' sh "$program" "$@" > "$out/$part.txt" 2>&1
  echo $? > "$out/$part.code"
}

for name in "$@"; do
  if [ "$name" != App ]; then one "$name" "$name" & continue; fi
  ./tests/SMTx.App.Tests/bin/Release/net10.0/linux-x64/SMTx.App.Tests -list classes | tr -d '\r' | grep -oE 'SMTx\.App\.Tests\.[A-Za-z0-9_.]+' | sort -u > "$out/classes"
  if [ ! -s "$out/classes" ]; then echo "No App tests found"; exit 1; fi
  for part in 0 1 2 3 4 5 6 7; do
    mapfile -t classes < <(awk -v part=$part 'NR % 8 == part { print "-class"; print }' "$out/classes")
    one "App-$part" App "${classes[@]}" &
  done
done
wait

failed=0
for code in "$out"/*.code; do
  part=$(basename "$code" .code)
  echo "$part: exit $(cat "$code"), $(grep -a 'Total:' "$out/$part.txt" | tail -1 | grep -o 'Total.*')"
  if [ "$(cat "$code")" != 0 ]; then failed=1; grep -a -A6 '\[FAIL\]' "$out/$part.txt" | head -40 || tail -5 "$out/$part.txt"; fi
done
exit $failed
