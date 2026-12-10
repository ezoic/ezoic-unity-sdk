#!/usr/bin/env bash
# Checks the "Include Ezoic CMP" and "Include Meta Audience Network" Gradle edits end to end,
# without a Unity Editor. For each of the four combinations of the two settings it applies the
# edit (tools~/cmp-transform~) to unityLibrary/build.gradle and launcher/build.gradle of a
# stand-in for Unity's generated Gradle project (project/), then
#   * resolves both modules' runtime classpath:
#       ezoic-ads-sdk and ezoic-consent-core always resolve;
#       ezoic-cmp-sdk only with the CMP on;
#       com.google.ads.mediation:facebook (Google's Meta adapter) and
#       com.facebook.android:audience-network-sdk only with Meta on;
#   * downloads the launcher's runtime libraries and looks inside them: classes of
#     com.facebook.ads (the Meta SDK) and com.google.ads.mediation.facebook (the adapter) must be
#     there with Meta on and nowhere with Meta off.
# With both off the edit is applied twice to prove it is idempotent, and switching both back on
# must restore the build files Unity wrote.
# Needs Gradle, Python 3 and the .NET SDK. Usage: tools~/android-cmp-exclude~/check.sh [work dir]
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
work="${1:-$here/.work}"
dotnet="${DOTNET:-dotnet}"
gradle="${GRADLE:-gradle}"

version="$(python3 -c "import sys, xml.etree.ElementTree as ET; print(ET.parse(sys.argv[1]).find('.//androidPackage').get('spec').split(':')[2])" "$repo/Editor/EzoicDependencies.xml")"
echo "com.ezoic.sdk:ezoic-ads-sdk:$version"

rm -rf "$work"
cp -R "$here/project" "$work"
sed -i.bak "s/EZOIC_ANDROID_VERSION/$version/" "$work/unityLibrary/build.gradle"
rm "$work/unityLibrary/build.gradle.bak"
mkdir -p "$work/original"
for module in unityLibrary launcher; do cp "$work/$module/build.gradle" "$work/original/$module.gradle"; done

transform() { # transform <cmp: include|exclude> <meta: include|exclude>
  for module in unityLibrary launcher; do
    "$dotnet" run --project "$repo/tools~/cmp-transform~" -- gradle "$work/$module/build.gradle" "$1" "$2"
  done
}

classpath() {
  "$gradle" --quiet --project-dir "$work" ":$1:dependencies" --configuration runtimeClasspath
}

expect() { # expect <module> <present|absent> <group:artifact>
  if classpath "$1" | grep -q -- "--- $3:"; then found=present; else found=absent; fi
  echo "  :$1 runtimeClasspath: $3 $found"
  if [ "$found" != "$2" ]; then
    echo "::error:::$1 runtimeClasspath: $3 is $found, expected $2"
    exit 1
  fi
}

# Prints "<prefix> <count>" for each class-name prefix, counted over the .class entries of every
# .jar and .aar (classes.jar and libs/*.jar) the launcher's runtime classpath downloads.
count_classes() {
  rm -rf "$work/launcher/build/runtime"
  "$gradle" --quiet --project-dir "$work" :launcher:copyRuntimeLibraries
  python3 -I - "$work/launcher/build/runtime" "$@" <<'PY'
import io, os, sys, zipfile
root, prefixes = sys.argv[1], sys.argv[2:]
counts = dict.fromkeys(prefixes, 0)
def scan(archive):
    for name in archive.namelist():
        if name.endswith(".class"):
            for prefix in prefixes:
                if name.startswith(prefix):
                    counts[prefix] += 1
        elif name == "classes.jar" or (name.startswith("libs/") and name.endswith(".jar")):
            scan(zipfile.ZipFile(io.BytesIO(archive.read(name))))
files = sorted(os.listdir(root))
for f in files:
    if f.endswith((".jar", ".aar")):
        scan(zipfile.ZipFile(os.path.join(root, f)))
print("libraries %d" % len(files))
for prefix in prefixes:
    print("%s %d" % (prefix, counts[prefix]))
PY
}

check_state() { # check_state <cmp: include|exclude> <meta: include|exclude>
  local cmp meta
  if [ "$1" = include ]; then cmp=present; else cmp=absent; fi
  if [ "$2" = include ]; then meta=present; else meta=absent; fi
  for module in unityLibrary launcher; do
    expect "$module" present com.ezoic.sdk:ezoic-ads-sdk
    expect "$module" present com.ezoic.sdk:ezoic-consent-core
    expect "$module" "$cmp" com.ezoic.sdk:ezoic-cmp-sdk
    expect "$module" "$meta" com.google.ads.mediation:facebook
    expect "$module" "$meta" com.facebook.android:audience-network-sdk
  done

  count_classes com/facebook/ads/ com/google/ads/mediation/facebook/ com/ezoic/ | tee "$work/classes.txt"
  grep -q '^libraries [1-9]' "$work/classes.txt" || { echo "::error::no runtime libraries were downloaded"; exit 1; }
  for prefix in com/facebook/ads/ com/google/ads/mediation/facebook/; do
    n="$(awk -v p="$prefix" '$1 == p { print $2 }' "$work/classes.txt")"
    if { [ "$meta" = present ] && [ "$n" -eq 0 ]; } || { [ "$meta" = absent ] && [ "$n" -ne 0 ]; }; then
      echo "::error::$n $prefix classes in the runtime libraries, expected Meta $meta"
      exit 1
    fi
  done
  n="$(awk '$1 == "com/ezoic/" { print $2 }' "$work/classes.txt")"
  if [ "$n" -eq 0 ]; then echo "::error::no Ezoic classes in the runtime libraries"; exit 1; fi
}

echo "::group::CMP on, Meta on (the default)"
transform include include | tee "$work/on.log"
if grep -q 'changed=True' "$work/on.log"; then echo "::error::the all-on edit changed a build file"; exit 1; fi
check_state include include
echo "::endgroup::"

echo "::group::CMP off, Meta on"
transform exclude include | tee "$work/cmp-off.log"
if [ "$(grep -c 'changed=True cmpExcluded=True metaExcluded=False' "$work/cmp-off.log")" -ne 2 ]; then echo "::error::the CMP-off edit did not add the CMP exclude (only) to both modules"; exit 1; fi
check_state exclude include
echo "::endgroup::"

echo "::group::CMP on, Meta off"
transform include exclude | tee "$work/meta-off.log"
if [ "$(grep -c 'changed=True cmpExcluded=False metaExcluded=True' "$work/meta-off.log")" -ne 2 ]; then echo "::error::the Meta-off edit did not add the Meta exclude (only) to both modules"; exit 1; fi
cat "$work/launcher/build.gradle"
check_state include exclude
echo "::endgroup::"

echo "::group::CMP off, Meta off"
transform exclude exclude | tee "$work/off.log"
transform exclude exclude | tee "$work/off-again.log"
if [ "$(grep -c 'changed=True cmpExcluded=True metaExcluded=True' "$work/off.log")" -ne 2 ]; then echo "::error::the all-off edit did not add both excludes to both modules"; exit 1; fi
if grep -q 'changed=True' "$work/off-again.log"; then echo "::error::the all-off edit is not idempotent"; exit 1; fi
cat "$work/launcher/build.gradle"
check_state exclude exclude
echo "::endgroup::"

echo "::group::Back to CMP on, Meta on"
transform include include
for module in unityLibrary launcher; do
  if ! cmp -s "$work/$module/build.gradle" "$work/original/$module.gradle"; then
    echo "::error::switching both settings back on did not restore $module/build.gradle"
    diff "$work/original/$module.gradle" "$work/$module/build.gradle" || true
    exit 1
  fi
done
echo "::endgroup::"
echo "GRADLE EXCLUDE CHECK PASS: ezoic-cmp-sdk and Meta Audience Network (com.google.ads.mediation:facebook, com.facebook.android:audience-network-sdk, com.facebook.ads classes) are in the build only while their setting is on."
