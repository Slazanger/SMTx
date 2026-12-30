#!/usr/bin/env bash
# Copies the working tree, with changes that are not committed, to a folder outside it. Usage: copy.sh <folder>. Again on the same folder brings it up to date and keeps its builds.
set -euo pipefail
target=$1
root=$(cd "$(dirname "$0")" && git rev-parse --show-toplevel)
if [ -d "$target" ] && [ -n "$(ls -A "$target")" ] && [ ! -f "$target/.smtx-copy" ]; then
  echo "$target is not empty and is not such a copy." >&2
  exit 1
fi
mkdir -p "$target"
touch "$target/.smtx-copy"
target=$(cd "$target" && pwd)
find "$target" -type f -not -name .smtx-copy -not -path '*/bin/*' -not -path '*/obj/*' -delete
cd "$root"
git ls-files -z --cached --others --exclude-standard | while IFS= read -r -d '' file; do
  if [ -f "$file" ]; then printf '%s\0' "$file"; fi
done | tar --null -T - -cf - | tar -xf - -C "$target"
