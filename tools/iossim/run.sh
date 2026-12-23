#!/bin/bash
# Tests the simulator build on one iPhone model (macOS only; .github/workflows/ios-sim-test.yml calls it).
#   run.sh <app bundle> <island|se> <output folder>
# 1. a normal first launch and a second one, with screenshots; 2. a UI test that plays with real touches; 3. the scripted
# smoke run. Everything is attempted; the exit code is 1 when any part failed. The verdicts are in <output>/verdict.txt.
set -u
APP=$1; KIND=$2; OUT=$3
HERE=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$OUT/normal" "$OUT/touch" "$OUT/smoke" "$OUT/crashes"
OUT=$(cd "$OUT" && pwd)
ID=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist")
EXE=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleExecutable' "$APP/Info.plist")
FAILED=0
verdict() { echo "$*" | tee -a "$OUT/verdict.txt"; case "$*" in FAIL*) FAILED=1 ;; esac; }
touch "$OUT/start.stamp"

xcrun simctl list runtimes > "$OUT/simulators.txt"; xcrun simctl list devicetypes >> "$OUT/simulators.txt"
system_profiler SPDisplaysDataType > "$OUT/mac_graphics.txt" 2>&1
PICK=$(xcrun simctl list runtimes -j | python3 -c '
import json, re, sys
kind = sys.argv[1]
rts = [r for r in json.load(sys.stdin)["runtimes"] if r.get("isAvailable") and r.get("platform", "iOS") == "iOS"]
rts.sort(key=lambda r: [int(x) for x in r["version"].split(".")], reverse=True)
for r in rts:
    names = [d for d in r["supportedDeviceTypes"] if d["name"].startswith("iPhone")]
    if kind == "se": hit = [d for d in names if "SE (3rd" in d["name"]]
    else: hit = sorted([d for d in names if re.fullmatch(r"iPhone 1[5-9]", d["name"])], key=lambda d: d["name"], reverse=True)
    if hit: print(hit[0]["identifier"], r["identifier"]); break
' "$KIND")
[ -n "$PICK" ] || { verdict "FAIL no simulator for $KIND"; exit 1; }
DEV=$(xcrun simctl create "sim-$KIND" $PICK) || { verdict "FAIL could not create $PICK"; exit 1; }
echo "device: $PICK $DEV" | tee "$OUT/device.txt"
xcrun simctl boot "$DEV"; xcrun simctl bootstatus "$DEV" -b | tail -n 2

running() { xcrun simctl spawn "$DEV" launchctl list | grep -q "UIKitApplication:$ID"; }
snap() { xcrun simctl io "$DEV" screenshot "$1" > /dev/null 2>&1 || echo "no screenshot $1"; }
fresh() { xcrun simctl terminate "$DEV" "$ID" > /dev/null 2>&1; xcrun simctl uninstall "$DEV" "$ID" > /dev/null 2>&1; xcrun simctl install "$DEV" "$APP"; }

# ---- 1. as a player starts it: no test variable set
fresh || verdict "FAIL install"
for RUN in first second; do
  xcrun simctl launch --stdout="$OUT/normal/$RUN.out.log" --stderr="$OUT/normal/$RUN.err.log" "$DEV" "$ID" || verdict "FAIL $RUN launch"
  T=0
  for AT in 2 5 10 20 35; do sleep $((AT - T)); T=$AT; snap "$OUT/normal/${RUN}_${AT}s.png"; done
  if running; then verdict "PASS $RUN normal launch still runs after 35 s"; else verdict "FAIL $RUN normal launch: the app is gone"; fi
  # to another app and back, with the same process
  if [ $RUN = first ]; then
    P1=$(xcrun simctl spawn "$DEV" launchctl list | grep "UIKitApplication:$ID" | awk '{print $1}')
    xcrun simctl launch "$DEV" com.apple.Preferences > /dev/null 2>&1; sleep 5; snap "$OUT/normal/away.png"
    xcrun simctl launch "$DEV" "$ID" > /dev/null 2>&1; sleep 3; snap "$OUT/normal/back_3s.png"; sleep 7; snap "$OUT/normal/back_10s.png"
    P2=$(xcrun simctl spawn "$DEV" launchctl list | grep "UIKitApplication:$ID" | awk '{print $1}')
    if [ -n "$P1" ] && [ "$P1" = "$P2" ]; then verdict "PASS back from another app, same process"; else verdict "FAIL back from another app: process '$P1' became '$P2'"; fi
  fi
  # as when the player leaves: to the background first, then ended
  xcrun simctl launch "$DEV" com.apple.Preferences > /dev/null 2>&1; sleep 3
  xcrun simctl terminate "$DEV" "$ID"; sleep 1
done
DATA=$(xcrun simctl get_app_container "$DEV" "$ID" data); ls -lR "$DATA/Documents" > "$OUT/normal/documents.txt" 2>&1

# ---- 2. real touches
fresh
DATA=$(xcrun simctl get_app_container "$DEV" "$ID" data)
(cd "$HERE" && xcodegen generate --quiet)
TEST_RUNNER_SIM_OUT="$OUT/touch" TEST_RUNNER_SIM_DATA="$DATA" perl -e 'alarm 1500; exec @ARGV' xcodebuild test -project "$HERE/SimTouch.xcodeproj" -scheme SimTouch \
  -destination "id=$DEV" -derivedDataPath "${RUNNER_TEMP:-/tmp}/simtouch" -resultBundlePath "$OUT/touch/result.xcresult" > "$OUT/touch/xcodebuild.log" 2>&1
CODE=$?
grep '\[Player\]' "$OUT/touch/xcodebuild.log"
if [ $CODE = 0 ]; then verdict "PASS real touches"; else verdict "FAIL real touches (xcodebuild $CODE)"; fi
xcrun simctl spawn "$DEV" log show --last 25m --style compact --predicate "process == \"$EXE\"" > "$OUT/touch/system.log" 2>&1
rm -rf "$OUT/touch/result.xcresult"

# ---- 3. the scripted run
if [ "${NO_SMOKE:-false}" != true ]; then
fresh
SIMCTL_CHILD_DEVICEFORGE_SMOKE=1 xcrun simctl launch --stdout="$OUT/smoke/out.log" --stderr="$OUT/smoke/err.log" "$DEV" "$ID"
DATA=$(xcrun simctl get_app_container "$DEV" "$ID" data)
for i in $(seq 1 150); do
  [ -f "$DATA/Documents/smoke/smoke_result.json" ] && break
  running || { sleep 3; break; }
  sleep 10
done
sleep 2; snap "$OUT/smoke/end.png"
[ -d "$DATA/Documents/smoke" ] && cp -R "$DATA/Documents/smoke/." "$OUT/smoke/"
if [ ! -f "$OUT/smoke/smoke_result.json" ]; then verdict "FAIL smoke: no result (crashed or over 25 minutes)"
elif python3 -c 'import json,sys; sys.exit(0 if json.load(open(sys.argv[1], encoding="utf-8")).get("passed") else 1)' "$OUT/smoke/smoke_result.json"; then verdict "PASS smoke"
else verdict "FAIL smoke: see smoke_result.json"; fi
fi

# ---- crashes and exceptions of any part
find "$HOME/Library/Logs/DiagnosticReports" "$HOME/Library/Logs/CoreSimulator/$DEV" -newer "$OUT/start.stamp" \( -name '*.ips' -o -name '*.crash' \) -exec cp {} "$OUT/crashes/" \; 2>/dev/null
N=$(ls "$OUT/crashes" | grep -c "^$EXE")
[ "$N" = 0 ] || verdict "FAIL $N crash report(s) of the app"
if grep -nE "[A-Za-z]Exception:|\[DeviceForge\].*(not found|failed)|Uncaught exception" "$OUT"/normal/*.log "$OUT/touch/system.log" "$OUT"/smoke/*.log > "$OUT/exceptions.txt"; then
  verdict "FAIL exceptions in the logs ($(wc -l < "$OUT/exceptions.txt" | tr -d ' ') lines)"
fi
rm -f "$OUT/start.stamp"
xcrun simctl shutdown "$DEV"; xcrun simctl delete "$DEV"
exit $FAILED
