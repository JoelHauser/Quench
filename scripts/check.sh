#!/bin/bash
# Every offline check, at the same time: physics tests, build with SPT's analyzer, and the IL2CPP checkers on the built DLL.
#   scripts/check.sh <scratch folder> [drink motion file] [the Aquamari's] [the canister's]
root=$(cd "$(dirname "$0")/.." && pwd -W); out=$1; motion=$2; aquamari=$3; canister=$4; mkdir -p "$out"
dll="$root/src/Quench/bin/Release/Quench.dll"; export SPT5_PATH=H:/5PT
dotnet build "$root/src/Quench/Quench.csproj" -c Release -p:SPTPath=H:/5PT --nologo --no-incremental 2>&1 | grep -E "error|warn|Elapsed" | sort -u
rm -rf "$out/an"; mkdir -p "$out/an/src"; tar -C "$root/src" --exclude=bin --exclude=obj -cf - Quench | tar -C "$out/an/src" -xf -
cp /h/SPTMods/_spt5-study/tools/modulepatch/{Directory.Build.targets,nuget.config} "$out/an/"
(cd "$out/an" && timeout 100 dotnet build src/Quench/Quench.csproj -c Release -p:SPTPath=H:/5PT --nologo 2>&1 | grep -oE "[A-Za-z]+\.cs\([0-9,]+\): (error|warning) [^[]*|[0-9]+ (Warning|Error)\(s\)" | sort -u > "$out/c1.txt") &
(cd /h/SPTMods/SPTStudy && timeout 110 dotnet run --project tools/jitcheck -c Release -- H:/5PT --refs "$dll" 2>&1 | grep -v NU19 | tail -6 > "$out/c2.txt") &
(cd /h/SPTMods/SPTStudy/tools && timeout 100 dotnet run icallcheck.cs -- "$dll" 2>&1 | grep -v warning | tail -30 > "$out/c3.txt") &
(cd /h/SPTMods/SPTStudy/tools && timeout 100 dotnet run ptrtrap.cs -- "$dll" 2>&1 | grep -v warning | tail -8 > "$out/c4.txt") &
(dotnet build -c Release "$root/tests/Harness" --nologo -v q 2>&1 | grep -E "error" ; for k in water aquamari canister; do m=$motion; [ $k = aquamari ] && m=$aquamari; [ $k = canister ] && m=$canister
  (echo "-- $k"; timeout 100 dotnet run --no-build -c Release --project "$root/tests/Harness" -- $k $m ${m:+$out/sim_$k.txt} 2>&1 | grep -E "^ok|FAIL|PASS|error" | cut -c1-170) > "$out/p_$k.txt" & done; wait; cat "$out"/p_{water,aquamari,canister}.txt > "$out/c5.txt") &
wait; for i in 1 2 3 4 5; do echo "== $(sed -n ${i}p <<< $'analyzer\njitcheck\nicallcheck\nptrtrap\nphysics')"; cut -c1-260 "$out/c$i.txt"; done
