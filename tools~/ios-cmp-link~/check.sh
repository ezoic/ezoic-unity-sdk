#!/usr/bin/env bash
# Builds a stand-in for Unity's UnityFramework target (project.yml) once for each combination of
# the "Include Ezoic CMP" and "Include Meta Audience Network" settings, and checks the Xcode edit
# (tools~/cmp-transform~) end to end, without a Unity Editor:
#   CMP on,  Meta on  -> EzoicAdsSDK (as EDM's iOS Resolver leaves it; the edit is a no-op)
#   CMP off, Meta on  -> EzoicAdsSDKWithoutCMP
#   CMP on,  Meta off -> EzoicAdsSDKNoMeta
#   CMP off, Meta off -> EzoicAdsSDKWithoutCMPNoMeta (edit applied twice: idempotent)
# and finally back to EzoicAdsSDK. In each build:
#   * the CMP's provider class (EZBuiltInCmpProvider) is linked exactly when the CMP is on, and
#     no EzoicCmpSDKBinary symbol is linked without it (a missing link fails silently at runtime);
#   * Google's Meta adapter (GADMediationAdapterFacebook) and the Meta Audience Network SDK
#     (FBAdSettings, any FB* class) are linked exactly when Meta is on;
#   * the com.ezoic.ads bridge is always linked.
# Needs Xcode, XcodeGen and the .NET SDK. Usage: tools~/ios-cmp-link~/check.sh [work dir]
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
work="${1:-$here/.work}"
dotnet="${DOTNET:-dotnet}"

version="$(python3 -c "import sys, xml.etree.ElementTree as ET; print(ET.parse(sys.argv[1]).find('.//remoteSwiftPackage').get('version'))" "$repo/Editor/EzoicDependencies.xml")"
echo "ezoic-swift-sdk-dist $version"

rm -rf "$work"
mkdir -p "$work/Bridge"
cp "$repo"/Runtime/Plugins/iOS/*.swift "$work/Bridge/"
sed "s/EZOIC_DIST_VERSION/$version/" "$here/project.yml" > "$work/project.yml"
(cd "$work" && xcodegen generate --quiet)
pbxproj="$work/Unity-iPhone.xcodeproj/project.pbxproj"
cp "$pbxproj" "$work/original.pbxproj"
binary="$work/DerivedData/Build/Products/Debug-iphonesimulator/UnityFramework.framework/UnityFramework"

transform() { # transform <cmp: include|exclude> <meta: include|exclude>
  "$dotnet" run --project "$repo/tools~/cmp-transform~" -- pbxproj "$pbxproj" "$1" "$2"
}

build() {
  xcodebuild build \
    -project "$work/Unity-iPhone.xcodeproj" \
    -scheme UnityFramework \
    -destination 'generic/platform=iOS Simulator' \
    -derivedDataPath "$work/DerivedData" \
    -skipPackagePluginValidation \
    CODE_SIGNING_ALLOWED=NO \
    COMPILER_INDEX_STORE_ENABLE=NO \
    -quiet
}

count() { # count <string>: matching lines of the last build's symbol table
  grep -c -F -- "$1" "$work/symbols.txt" || true
}

previous=""

# check <cmp: include|exclude> <meta: include|exclude> <product> <switched> [idempotent]
check() {
  local cmp_on=0 meta_on=0 out
  [ "$1" = include ] && cmp_on=1
  [ "$2" = include ] && meta_on=1
  echo "::group::CMP $([ "$cmp_on" = 1 ] && echo on || echo off), Meta $([ "$meta_on" = 1 ] && echo on || echo off) ($3)"
  out="$(transform "$1" "$2")"; echo "$out"
  grep -q "product=$3 switched=$4 alreadyWanted=$((1 - $4)) " <<<"$out" || { echo "::error::expected the edit to give $3 with switched=$4"; exit 1; }
  if [ "${5:-}" = idempotent ]; then
    out="$(transform "$1" "$2")"; echo "$out"
    grep -q "product=$3 switched=0 alreadyWanted=1 " <<<"$out" || { echo "::error::the edit to $3 is not idempotent"; exit 1; }
  fi
  grep -q "productName = $3;" "$pbxproj" || { echo "::error::the project does not link $3"; exit 1; }

  build
  test -f "$binary" || { echo "::error::no $binary"; exit 1; }
  nm "$binary" > "$work/symbols.txt"
  local hash; hash="$(shasum < "$binary")"
  if [ -n "$previous" ] && [ "$hash" = "$previous" ]; then
    echo "::error::UnityFramework was not relinked after the product switch"
    exit 1
  fi
  previous="$hash"

  local provider cmp_binary adapter fb_settings fb_classes
  provider="$(count 'OBJC_CLASS_$_EZBuiltInCmpProvider')"
  cmp_binary="$(count 'EzoicCmpSDKBinary')"
  adapter="$(count 'OBJC_CLASS_$_GADMediationAdapterFacebook')"
  fb_settings="$(count 'OBJC_CLASS_$_FBAdSettings')"
  fb_classes="$(count 'OBJC_CLASS_$_FB')"
  echo "size $(wc -c < "$binary" | tr -d ' ') bytes; EZBuiltInCmpProvider: $provider; EzoicCmpSDKBinary: $cmp_binary; GADMediationAdapterFacebook: $adapter; FBAdSettings: $fb_settings; FB* classes: $fb_classes"

  if [ "$cmp_on" = 1 ] && [ "$provider" -eq 0 ]; then
    echo "::error::$3 does not link the built-in CMP (no EZBuiltInCmpProvider class)"; exit 1
  fi
  if [ "$cmp_on" = 0 ] && { [ "$provider" -ne 0 ] || [ "$cmp_binary" -ne 0 ]; }; then
    echo "::error::$3 still links CMP code"; exit 1
  fi
  if [ "$meta_on" = 1 ] && { [ "$adapter" -eq 0 ] || [ "$fb_settings" -eq 0 ]; }; then
    echo "::error::$3 does not link Meta Audience Network (GADMediationAdapterFacebook and FBAdSettings)"; exit 1
  fi
  if [ "$meta_on" = 0 ] && { [ "$adapter" -ne 0 ] || [ "$fb_classes" -ne 0 ]; }; then
    echo "::error::$3 still links Meta code (the adapter or FB* classes)"; exit 1
  fi
  if [ "$(count '_ezoic_unity_is_built_in_cmp_included')" -eq 0 ]; then
    echo "::error::the com.ezoic.ads bridge is missing from the $3 build"; exit 1
  fi
  echo "::endgroup::"
}

check include include EzoicAdsSDK 0
check exclude include EzoicAdsSDKWithoutCMP 1
check include exclude EzoicAdsSDKNoMeta 1
check exclude exclude EzoicAdsSDKWithoutCMPNoMeta 1 idempotent

echo "::group::Back to CMP on, Meta on (EzoicAdsSDK)"
out="$(transform include include)"; echo "$out"
grep -q 'product=EzoicAdsSDK switched=1 alreadyWanted=0 ' <<<"$out" || { echo "::error::the all-on edit did not switch back"; exit 1; }
cmp -s "$pbxproj" "$work/original.pbxproj" || { echo "::error::switching back did not restore the project EDM wrote"; diff "$work/original.pbxproj" "$pbxproj" || true; exit 1; }
echo "::endgroup::"
echo "LINK CHECK PASS: the CMP and Meta Audience Network are linked exactly when their setting is on, in all four products."
