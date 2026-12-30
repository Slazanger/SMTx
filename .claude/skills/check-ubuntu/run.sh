#!/usr/bin/env bash
# Runs test projects on Ubuntu in WSL, from a copy of the working tree. Usage: run.sh <copy> [Map App ...], all projects if none is named.
set -euo pipefail
copy=$1; shift
here=$(cd "$(dirname "$0")" && pwd)
bash "$here/../look-at-ui/copy.sh" "$copy"
copy=$(cd "$copy" && pwd)
if [ $# -eq 0 ]; then set -- Core Eve Map App Desktop DataGen Build; fi

cd "$copy"
# One after another, because they build the same projects of src.
for name in "$@"; do
  if ! dotnet build -c Release -r linux-x64 --self-contained -p:RestoreLockedMode=false "tests/SMTx.$name.Tests" > "build-$name.txt" 2>&1; then
    grep -E "error" "build-$name.txt" | sort -u | head -5
    exit 1
  fi
done

cp "$here/tests.sh" .
linux=$(MSYS_NO_PATHCONV=1 wsl.exe -e wslpath "$(cygpath -m "$copy")" | tr -d '\r\0')
MSYS_NO_PATHCONV=1 wsl.exe -e bash "$linux/tests.sh" "$@"
