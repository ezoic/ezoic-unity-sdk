#!/usr/bin/env bash
# Builds a stand-in for Unity's Xcode project (project.yml: UnityFramework linking the dist ads
# product, and the Unity-iPhone app embedding UnityFramework) once for each combination of the
# "Include Ezoic CMP" and "Include Meta Audience Network" settings, and checks the Xcode edits
# (tools~/cmp-transform~) end to end, without a Unity Editor:
#   CMP on,  Meta on  -> EzoicAdsSDK (as EDM's iOS Resolver leaves it; no product switch)
#   CMP off, Meta on  -> EzoicAdsSDKWithoutCMP
#   CMP on,  Meta off -> EzoicAdsSDKNoMeta
#   CMP off, Meta off -> EzoicAdsSDKWithoutCMPNoMeta (edit applied twice: idempotent)
# and finally back to EzoicAdsSDK. The first edit also embeds the package's dynamic frameworks
# (InMobiSDK, DTBiOSSDK, OMSDK_Prebidorg) in Unity-iPhone; later edits find them embedded.
# In each build:
#   * the CMP's provider class (EZBuiltInCmpProvider) is linked exactly when the CMP is on, and
#     no EzoicCmpSDKBinary symbol is linked without it (a missing link fails silently at runtime);
#   * Google's Meta adapter (GADMediationAdapterFacebook) and the Meta Audience Network SDK
#     (FBAdSettings, any FB* class) are linked exactly when Meta is on;
#   * Google's InMobi adapter (GADMediationAdapterInMobi) is always linked, and UnityFramework
#     loads InMobiSDK.framework;
#   * the app embeds every @rpath framework UnityFramework loads;
#   * the com.ezoic.ads bridge is always linked.
# Last, it archives the app for devices (where Xcode adds no rpath to the build folder) and checks
# the archived app embeds every @rpath framework UnityFramework loads.
# Needs Xcode, XcodeGen and the .NET SDK. Usage: tools~/ios-cmp-link~/check.sh [work dir]
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
repo="$(cd "$here/../.." && pwd)"
work="${1:-$here/.work}"
dotnet="${DOTNET:-dotnet}"

version="$(python3 -c "import sys, xml.etree.ElementTree as ET; print(ET.parse(sys.argv[1]).find('.//remoteSwiftPackage').get('version'))" "$repo/Editor/EzoicDependencies.xml")"
echo "ezoic-swift-sdk-dist $version"

rm -rf "$work"
mkdir -p "$work/Bridge" "$work/App"
cp "$repo"/Runtime/Plugins/iOS/*.swift "$work/Bridge/"
cat > "$work/App/main.m" <<'EOF'
#import <UIKit/UIKit.h>
int main(int argc, char *argv[]) { return UIApplicationMain(argc, argv, nil, nil); }
EOF
sed "s/EZOIC_DIST_VERSION/$version/" "$here/project.yml" > "$work/project.yml"
(cd "$work" && xcodegen generate --quiet)
pbxproj="$work/Unity-iPhone.xcodeproj/project.pbxproj"
products="$work/DerivedData/Build/Products/Debug-iphonesimulator"
binary="$products/UnityFramework.framework/UnityFramework"
app="$products/Unity-iPhone.app"
dynamic_frameworks="InMobiSDK.framework,DTBiOSSDK.framework,OMSDK_Prebidorg.framework"

transform() { # transform <cmp: include|exclude> <meta: include|exclude>
  "$dotnet" run --project "$repo/tools~/cmp-transform~" -- pbxproj "$pbxproj" "$1" "$2"
}

xcode() { # xcode <action> <destination> [args...]
  local action="$1" destination="$2"
  shift 2
  xcodebuild "$action" \
    -project "$work/Unity-iPhone.xcodeproj" \
    -scheme Unity-iPhone \
    -destination "$destination" \
    -derivedDataPath "$work/DerivedData" \
    -skipPackagePluginValidation \
    CODE_SIGNING_ALLOWED=NO \
    COMPILER_INDEX_STORE_ENABLE=NO \
    -quiet "$@"
}

count() { # count <string>: matching lines of the last build's symbol table
  grep -c -F -- "$1" "$work/symbols.txt" || true
}

# check_embedded <app> <UnityFramework binary>: every @rpath framework the binary loads is in the
# app's Frameworks folder, and InMobiSDK is one of them.
check_embedded() {
  local deps fw missing=0
  deps="$(otool -L "$2" | awk '$1 ~ /^@rpath\/[^\/]+\.framework\// { split($1, p, "/"); print p[2] }' | sort -u | grep -v -x UnityFramework.framework || true)"
  grep -q -x InMobiSDK.framework <<<"$deps" || { echo "::error::UnityFramework does not load InMobiSDK.framework"; exit 1; }
  for fw in $deps; do
    if [ -f "$1/Frameworks/$fw/${fw%.framework}" ]; then
      echo "embedded in the app: $fw"
    else
      echo "::error::UnityFramework loads @rpath/$fw, but $(basename "$1") does not embed it (the app would stop at launch)"
      missing=1
    fi
  done
  [ "$missing" = 0 ] || exit 1
}

previous=""
first_edit=""

# check <cmp: include|exclude> <meta: include|exclude> <product> <switched> [idempotent]
check() {
  local cmp_on=0 meta_on=0 out embed_expected
  [ "$1" = include ] && cmp_on=1
  [ "$2" = include ] && meta_on=1
  echo "::group::CMP $([ "$cmp_on" = 1 ] && echo on || echo off), Meta $([ "$meta_on" = 1 ] && echo on || echo off) ($3)"
  out="$(transform "$1" "$2")"; echo "$out"
  grep -q "product=$3 switched=$4 alreadyWanted=$((1 - $4)) " <<<"$out" || { echo "::error::expected the edit to give $3 with switched=$4"; exit 1; }
  if [ -z "$first_edit" ]; then
    embed_expected="embedded=$dynamic_frameworks alreadyEmbedded=0 "
  else
    embed_expected="embedded=none alreadyEmbedded=3 "
  fi
  grep -q "$embed_expected" <<<"$out" || { echo "::error::expected the edit to report $embed_expected"; exit 1; }
  if [ -z "$first_edit" ]; then
    first_edit="$work/first-edit.pbxproj"
    cp "$pbxproj" "$first_edit"
  fi
  if [ "${5:-}" = idempotent ]; then
    out="$(transform "$1" "$2")"; echo "$out"
    grep -q "product=$3 switched=0 alreadyWanted=1 distPackageFound=True embedded=none alreadyEmbedded=3 " <<<"$out" || { echo "::error::the edit to $3 is not idempotent"; exit 1; }
  fi
  grep -q "productName = $3;" "$pbxproj" || { echo "::error::the project does not link $3"; exit 1; }

  xcode build 'generic/platform=iOS Simulator'
  test -f "$binary" || { echo "::error::no $binary"; exit 1; }
  nm "$binary" > "$work/symbols.txt"
  local hash; hash="$(shasum < "$binary")"
  if [ -n "$previous" ] && [ "$hash" = "$previous" ]; then
    echo "::error::UnityFramework was not relinked after the product switch"
    exit 1
  fi
  previous="$hash"

  local provider cmp_binary adapter fb_settings fb_classes inmobi_adapter
  provider="$(count 'OBJC_CLASS_$_EZBuiltInCmpProvider')"
  cmp_binary="$(count 'EzoicCmpSDKBinary')"
  adapter="$(count 'OBJC_CLASS_$_GADMediationAdapterFacebook')"
  fb_settings="$(count 'OBJC_CLASS_$_FBAdSettings')"
  fb_classes="$(count 'OBJC_CLASS_$_FB')"
  inmobi_adapter="$(count 'OBJC_CLASS_$_GADMediationAdapterInMobi')"
  echo "size $(wc -c < "$binary" | tr -d ' ') bytes; EZBuiltInCmpProvider: $provider; EzoicCmpSDKBinary: $cmp_binary; GADMediationAdapterFacebook: $adapter; FBAdSettings: $fb_settings; FB* classes: $fb_classes; GADMediationAdapterInMobi: $inmobi_adapter"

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
  if [ "$inmobi_adapter" -eq 0 ]; then
    echo "::error::$3 does not link Google's InMobi adapter (GADMediationAdapterInMobi)"; exit 1
  fi
  if [ "$(count '_ezoic_unity_is_built_in_cmp_included')" -eq 0 ]; then
    echo "::error::the com.ezoic.ads bridge is missing from the $3 build"; exit 1
  fi
  check_embedded "$app" "$binary"
  echo "::endgroup::"
}

check include include EzoicAdsSDK 0
check exclude include EzoicAdsSDKWithoutCMP 1
check include exclude EzoicAdsSDKNoMeta 1
check exclude exclude EzoicAdsSDKWithoutCMPNoMeta 1 idempotent

echo "::group::Back to CMP on, Meta on (EzoicAdsSDK)"
out="$(transform include include)"; echo "$out"
grep -q 'product=EzoicAdsSDK switched=1 alreadyWanted=0 .* embedded=none alreadyEmbedded=3 ' <<<"$out" || { echo "::error::the all-on edit did not switch back"; exit 1; }
cmp -s "$pbxproj" "$first_edit" || { echo "::error::switching back did not restore the project of the first edit"; diff "$first_edit" "$pbxproj" || true; exit 1; }
echo "::endgroup::"

echo "::group::Device archive (no build-folder rpath): the app embeds every framework UnityFramework loads"
xcode archive 'generic/platform=iOS' -archivePath "$work/Unity-iPhone.xcarchive"
archived="$work/Unity-iPhone.xcarchive/Products/Applications/Unity-iPhone.app"
check_embedded "$archived" "$archived/Frameworks/UnityFramework.framework/UnityFramework"
# Only the LC_RPATH entries: otool's first line is the binary's own path, which is in the work dir.
rpaths="$(otool -l "$archived/Frameworks/UnityFramework.framework/UnityFramework" | awk '$1 == "cmd" { rpath = ($2 == "LC_RPATH") } rpath && $1 == "path" { print $2 }')"
echo "UnityFramework rpaths: $(tr '\n' ' ' <<<"$rpaths")"
grep -q -x '@executable_path/Frameworks' <<<"$rpaths" || { echo "::error::the archived UnityFramework has no @executable_path/Frameworks rpath"; exit 1; }
# Anything else absolute (a build folder) would let a framework load on this machine only.
stray="$(grep -v -e '^@' -e '^/usr/lib/' <<<"$rpaths" || true)"
if [ -n "$stray" ]; then
  echo "::error::the archived UnityFramework has an rpath outside the app: $stray"; exit 1
fi
echo "::endgroup::"
echo "LINK CHECK PASS: the CMP and Meta Audience Network are linked exactly when their setting is on, InMobi always, in all four products; the app embeds InMobiSDK and every other framework UnityFramework loads."
