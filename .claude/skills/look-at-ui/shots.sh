#!/usr/bin/env bash
# Draws the views that a changed Shots.cs names, from a copy of the working tree. Usage: shots.sh <copy> <Shots.cs>. The pictures go to <copy>/shots.
set -euo pipefail
copy=$1
shots=$(cd "$(dirname "$2")" && pwd)/$(basename "$2")
here=$(cd "$(dirname "$0")" && pwd)
bash "$here/copy.sh" "$copy"
cd "$copy"
cp "$shots" tests/SMTx.App.Tests/Shots.cs
setup=tests/SMTx.App.Tests/TestSetup.cs
sed -i 's/UseHeadless(new AvaloniaHeadlessPlatformOptions())/UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })/' $setup
if ! grep -q UseSkia $setup; then echo "TestSetup.cs has changed: adapt shots.sh" >&2; exit 1; fi
if ! dotnet build -c Release -p:EnforceCodeStyleInBuild=false -p:TreatWarningsAsErrors=false tests/SMTx.App.Tests > build.txt 2>&1; then
  grep -E "error" build.txt | sort -u | head
  exit 1
fi
mkdir -p shots
rm -f shots/*.png
SHOTS=$(cygpath -m "$PWD/shots") dotnet tests/SMTx.App.Tests/bin/Release/net10.0/SMTx.App.Tests.dll -class SMTx.App.Tests.Shots | tail -12
ls shots
