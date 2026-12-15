#!/usr/bin/env bash
# Intended only for a clean, temporary GitHub-hosted Linux runner.
set -euo pipefail
test "${GITHUB_ACTIONS:-}" = true && test "${RUNNER_ENVIRONMENT:-}" = github-hosted || exit 2
test -c /dev/kvm
if [[ ! -w /dev/kvm ]]; then
  sudo setfacl -m "u:$(id -un):rw" /dev/kvm
fi
export PATH="$ANDROID_HOME/cmdline-tools/latest/bin:$ANDROID_HOME/platform-tools:$ANDROID_HOME/emulator:$PATH"
export ANDROID_USER_HOME="$RUNNER_TEMP/cdz-user"
export ANDROID_EMULATOR_HOME="$ANDROID_USER_HOME"
export ANDROID_AVD_HOME="$ANDROID_USER_HOME/avd"
mkdir -p "$ANDROID_AVD_HOME"
image='system-images;android-35;default;x86_64'
apk='artifacts/android/CDZ-Test.apk'
sdkmanager 'emulator' "$image" > "$RUNNER_TEMP/cdz-sdk.log" || { tail -c 900 "$RUNNER_TEMP/cdz-sdk.log"; exit 1; }
device="$ANDROID_AVD_HOME/cdz_ci.avd"
printf 'no\n' | avdmanager create avd -n cdz_ci -k "$image" -p "$device" -d pixel_5
test -s "$device/config.ini"
# Some releases of avdmanager write the descriptor under the XDG config home.
if [[ ! -s "$ANDROID_AVD_HOME/cdz_ci.ini" ]]; then
  printf 'avd.ini.encoding=UTF-8\npath=%s\ntarget=android-35\n' "$device" > "$ANDROID_AVD_HOME/cdz_ci.ini"
fi
emulator -list-avds | grep -Fx cdz_ci
export ANDROID_SERIAL=emulator-5564
adb start-server
emulator @cdz_ci -port 5564 -accel on -gpu swiftshader_indirect -no-window -no-audio -no-snapshot -no-boot-anim -camera-back none -camera-front none -cores 2 -memory 3072 > "$RUNNER_TEMP/cdz-emulator.log" 2>&1 &
emu=$!
cleanup() {
  if [[ "${finished:-}" != yes ]]; then
    tail -n 25 "$RUNNER_TEMP/cdz-emulator.log"
    timeout 6 adb logcat -d -s CDZMock:I AndroidRuntime:E | tail -n 35 || true
    timeout 6 adb exec-out screencap -p > artifacts/android/device-error.png || true
  fi
  timeout 6 adb emu kill || true
}
trap cleanup EXIT
for i in {1..70}; do
  kill -0 "$emu"
  if adb devices | grep -q "^$ANDROID_SERIAL[[:space:]]"; then break; fi
  sleep 2
done
timeout 60 adb wait-for-device
for i in {1..100}; do
  kill -0 "$emu"
  boot=$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r') || true
  if [[ "$boot" == 1 ]]; then break; fi
  sleep 2
done
test "$boot" = 1
adb shell input keyevent KEYCODE_WAKEUP
adb shell wm dismiss-keyguard
adb shell dumpsys webviewupdate | sed -n '1,6p'
adb install -t "$apk"
javac -d "$RUNNER_TEMP" tests/AndroidFrame.java
for round in 1 2; do
  adb shell am start -W -n dev.malysh.cdz.mock/dev.malysh.cdz.MainActivity --ei runChecks "$round"
  passed=no
  for i in {1..60}; do
    result=$(adb logcat -d -s CDZMock:I)
    if grep -Eq 'Script error|Device checks failed|Offline desk ready' <<< "$result"; then echo "$result"; exit 1; fi
    if grep -Fq "Device checks passed $round " <<< "$result"; then passed=yes;break;fi
    sleep 1
  done
  echo "$result"
  test "$passed" = yes
  grep -Fq 'Diary assets ready' <<< "$result"
  frame="artifacts/android/device-$round.png"
  drawn=no
  for attempt in {1..10}; do
    sleep 1
    timeout 10 adb exec-out screencap -p > "$frame"
    if java -Djava.awt.headless=true -cp "$RUNNER_TEMP" AndroidFrame "$frame" "$round"; then
      drawn=yes
      break
    fi
    echo "Waiting for the WebView and system bars to agree, round $round, frame $attempt"
  done
  test "$drawn" = yes
  adb shell am force-stop dev.malysh.cdz.mock
done
finished=yes
