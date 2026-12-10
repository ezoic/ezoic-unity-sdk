#!/usr/bin/env python3
"""Validate the repository's two UPM packages and keep their pins in agreement.

  * com.ezoic.ads      at the repository root
  * com.ezoic.cmp-sdk  in com.ezoic.cmp-sdk~/, published on its own by the release workflow as
                       the `git subtree split` tag cmp-sdk/vX.Y.Z (and branch upm/cmp-sdk)

Checks:
  * package.json and the asmdef of each package parse; the names are right and both packages
    carry the same version (they are released from one vX.Y.Z tag).
  * Each EDM manifest pins its own Maven artifact (ezoic-ads-sdk / ezoic-cmp-sdk), both at the
    same Android native version, and declares exactly one remoteSwiftPackage: the
    ezoic-swift-sdk-dist URL, pinned to an exact version (no upToNextMajor / range, so
    iOS resolves the native release this package was tested with, as Android does), both
    at the same iOS native version, with its product (EzoicAdsSDK / EzoicCmpSDK). EDM merges the two entries for one URL into a single
    package reference. The Android and iOS native SDKs can be versioned separately (Android
    1.22.3 went with iOS 1.23.2; 1.24.0 is one version again), so the two platforms' versions
    are not compared.
  * No iosPod: from 1.22.0 there is no CocoaPod to fall back to.
  * tools~/swift-typecheck/Package.swift pins the same URL and iOS native version, exactly.
  * The Xcode edit behind the "Include Ezoic CMP" and "Include Meta Audience Network" settings
    (Editor/EzoicCmpProjectTransforms.cs) names exactly the dist package's four ads products, and
    the one it starts from is the one com.ezoic.ads' EDM manifest adds (EzoicAdsSDK).
  * The repository tooling stays in tools~/ (a folder Unity does not import), so none of it
    ships inside the installed package.
  * Both READMEs give the CMP install URL ...ezoic-unity-sdk.git#cmp-sdk/v<version>.
  * Every tracked asset Unity imports from either package has a .meta file. Packages
    installed from git are immutable, and Unity ignores an asset without one.

Options:
  --standalone-cmp DIR  validate DIR, a checkout of the split tree, as a package on its own:
                        package.json at the root, the CMP checks above, a .meta per asset.
  --expect-version V    also require the package version(s) to be V (the release tag minus v).

Exit code 0 with a summary when everything agrees; 1 with every problem otherwise.
Standard library only.
"""

import argparse
import json
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

DIST_URL = "https://github.com/ezoic/ezoic-swift-sdk-dist.git"
CMP_DIR = "com.ezoic.cmp-sdk~"
# The release workflow splits CMP_DIR into this tag prefix (and the branch upm/cmp-sdk).
CMP_TAG_PREFIX = "cmp-sdk/v"

# The ads products of ezoic-swift-sdk-dist that the two settings choose between, by the constant
# that names each in Editor/EzoicCmpProjectTransforms.cs (class XcodeCmpProduct).
TRANSFORMS = "Editor/EzoicCmpProjectTransforms.cs"
ADS_PRODUCTS = {
    "WithCmp": "EzoicAdsSDK",                       # CMP on,  Meta on (what EDM adds)
    "WithoutCmp": "EzoicAdsSDKWithoutCMP",          # CMP off, Meta on
    "WithCmpNoMeta": "EzoicAdsSDKNoMeta",           # CMP on,  Meta off
    "WithoutCmpNoMeta": "EzoicAdsSDKWithoutCMPNoMeta",  # CMP off, Meta off
}

PACKAGES = [
    # (root, package name, asmdef, EDM manifest, Maven artifact, Swift products)
    (".", "com.ezoic.ads", "Runtime/Ezoic.Ads.asmdef", "Editor/EzoicDependencies.xml",
     "ezoic-ads-sdk", [("EzoicAdsSDK", "EzoicAdsSDK")]),
    (CMP_DIR, "com.ezoic.cmp-sdk", "Runtime/Ezoic.Cmp.asmdef", "Editor/EzoicCmpDependencies.xml",
     "ezoic-cmp-sdk", [("EzoicCmpSDK", None)]),
]


def unity_imported(path):
    """Whether Unity imports path: no hidden part, no part ending in "~", not a .meta."""
    parts = path.split("/")
    if any(part.startswith(".") or part.endswith("~") for part in parts):
        return False
    return not path.endswith(".meta")


def missing_metas(package_root, tracked):
    """Tracked paths under package_root (files and their folders) that lack a .meta."""
    prefix = "" if package_root == "." else package_root.rstrip("/") + "/"
    assets = set()
    for path in tracked:
        if not path.startswith(prefix):
            continue
        relative = path[len(prefix):]
        if not unity_imported(relative):
            continue
        parts = relative.split("/")
        for i in range(1, len(parts) + 1):
            assets.add(prefix + "/".join(parts[:i]))
    return sorted(a for a in assets if a + ".meta" not in tracked)


def listed_files(root):
    """Files git would ship from root (tracked plus untracked, not ignored), relative to root."""
    listing = subprocess.run(
        ["git", "-C", root, "ls-files", "--cached", "--others", "--exclude-standard"],
        stdout=subprocess.PIPE, check=True, universal_newlines=True).stdout
    return set(line for line in listing.splitlines() if os.path.exists(os.path.join(root, line)))


def check_package(root, spec, tracked, problems):
    """Checks one package rooted at root. tracked holds repo-relative paths ("<root>/..." unless
    root is "."). Returns (package version, {manifest label: Android native version},
    {manifest label: iOS native version})."""
    _, name, asmdef, manifest, artifact, products = spec
    android_versions = {}
    ios_versions = {}
    with open(os.path.join(root, "package.json"), encoding="utf-8") as f:
        package = json.load(f)
    if package.get("name") != name:
        problems.append("%s/package.json: name is %r, expected %r" % (root, package.get("name"), name))

    with open(os.path.join(root, asmdef), encoding="utf-8") as f:
        json.load(f)

    deps = ET.parse(os.path.join(root, manifest)).getroot()
    label = os.path.normpath(os.path.join(root, manifest))

    specs = [p.get("spec") for p in deps.iter("androidPackage")]
    if len(specs) != 1 or not re.fullmatch(r"com\.ezoic\.sdk:%s:[0-9][^:]*" % re.escape(artifact), specs[0] or ""):
        problems.append("%s: expected one androidPackage com.ezoic.sdk:%s:<version>, found %r" % (label, artifact, specs))
    else:
        android_versions[label] = specs[0].rsplit(":", 1)[1]

    spm = list(deps.iter("remoteSwiftPackage"))
    if len(spm) != 1:
        problems.append("%s: expected one remoteSwiftPackage, found %d" % (label, len(spm)))
    else:
        spm = spm[0]
        if spm.get("url") != DIST_URL:
            problems.append("%s: remoteSwiftPackage url is %r" % (label, spm.get("url")))
        # EDM's iOS Resolver adds the package with Unity's AddRemotePackageReferenceAtVersion
        # (an exact version) unless upToNextMajor / upToNextMinor is true, which makes it a
        # range. A range lets iOS resolve a native release this package was not tested with.
        for attribute in ("upToNextMajor", "upToNextMinor"):
            if (spm.get(attribute) or "").lower() not in ("", "false"):
                problems.append("%s: remoteSwiftPackage must pin an exact version (drop %s)" % (label, attribute))
        if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?", spm.get("version") or ""):
            problems.append("%s: remoteSwiftPackage version %r is not an exact X.Y.Z" % (label, spm.get("version")))
        found = [(p.get("name"), p.get("replacesPod")) for p in spm.findall("swiftPackage")]
        if found != products:
            problems.append("%s: swiftPackage products are %r, expected %r" % (label, found, products))
        ios_versions[label + " (Swift package)"] = spm.get("version")

    if list(deps.iter("iosPod")):
        problems.append("%s: iosPod is not supported from 1.22.0 (CocoaPods trunk is frozen)" % label)

    for entry in missing_metas(root, tracked):
        problems.append("%s: no .meta file (Unity ignores it in an installed package)" % entry)
    return package.get("version"), android_versions, ios_versions


def check_native_versions(android_versions, ios_versions, problems):
    """Requires one Android native version and one iOS native version across the manifests
    checked. Returns (Android version, iOS version); either is None when it is not single."""
    single = []
    for platform, found in (("Android", android_versions), ("iOS", ios_versions)):
        values = set(found.values())
        if len(values) != 1 or None in values:
            problems.append("%s native versions missing or different: %r" % (platform, found))
            single.append(None)
        else:
            single.append(values.pop())
    return tuple(single)


def cmp_install_url(version):
    """The documented install URL: the split tag the release workflow pushes."""
    return "https://github.com/ezoic/ezoic-unity-sdk.git#%s%s" % (CMP_TAG_PREFIX, version)


def report(problems, summary):
    if problems:
        print("PACKAGE VALIDATION FAILED: %d issue(s):" % len(problems))
        for p in problems:
            print("  - %s" % p)
        return 1
    print("PACKAGE VALIDATION PASS: " + summary)
    return 0


def validate_standalone_cmp(tree, expect_version):
    """Checks a com.ezoic.cmp-sdk tree on its own: the `git subtree split` the release pushes."""
    problems = []
    tracked = set(os.path.join(tree, path) for path in listed_files(tree))
    if not os.path.isfile(os.path.join(tree, "package.json")):
        return report(["%s: no package.json at the root" % tree], "")
    version, android_versions, ios_versions = check_package(tree, PACKAGES[1], tracked, problems)
    check_native_versions(android_versions, ios_versions, problems)
    if expect_version and version != expect_version:
        problems.append("package version is %r, the release tag says %r" % (version, expect_version))
    with open(os.path.join(tree, "README.md"), encoding="utf-8") as f:
        if cmp_install_url(version) not in f.read():
            problems.append("README.md: does not give the install URL %s" % cmp_install_url(version))
    return report(problems, "standalone com.ezoic.cmp-sdk %s at %s (%d files)." % (version, tree, len(tracked)))


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--standalone-cmp", metavar="DIR",
                        help="validate DIR as a standalone com.ezoic.cmp-sdk tree (the release split)")
    parser.add_argument("--expect-version", metavar="X.Y.Z",
                        help="also require this package version (the release tag without its v)")
    args = parser.parse_args(argv)

    if args.standalone_cmp:
        return validate_standalone_cmp(os.path.abspath(args.standalone_cmp), args.expect_version)

    repo_root = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
    os.chdir(repo_root)
    tracked = listed_files(".")
    problems = []
    versions = {}
    android_versions = {}
    ios_versions = {}

    for spec in PACKAGES:
        root = spec[0]
        version, android, ios = check_package(root, spec, tracked, problems)
        versions[spec[1]] = version
        android_versions.update(android)
        ios_versions.update(ios)

    if len(set(versions.values())) != 1:
        problems.append("package versions differ: %r" % versions)
    if args.expect_version and set(versions.values()) != {args.expect_version}:
        problems.append("package versions %r, the release tag says %r" % (versions, args.expect_version))
    android_native, ios_native = check_native_versions(android_versions, ios_versions, problems)

    with open("tools~/swift-typecheck/Package.swift", encoding="utf-8") as f:
        manifest_text = f.read()
    m = re.search(r'url: "([^"]+)",\s*exact: "([^"]+)"', manifest_text)
    if not m:
        problems.append("tools~/swift-typecheck/Package.swift must pin the dist package with exact:")
    elif m.groups() != (DIST_URL, ios_native):
        problems.append("tools~/swift-typecheck/Package.swift pins %r, the EDM manifests pin %r" % (m.groups(), (DIST_URL, ios_native)))

    with open(TRANSFORMS, encoding="utf-8") as f:
        transforms_text = f.read()
    found = dict(re.findall(r'internal const string (With\w*) = "([^"]*)";', transforms_text))
    if found != ADS_PRODUCTS:
        problems.append("%s: the ads product constants are %r, expected %r" % (TRANSFORMS, found, ADS_PRODUCTS))
    if PACKAGES[0][5][0][0] != ADS_PRODUCTS["WithCmp"]:
        problems.append("Editor/EzoicDependencies.xml adds %r, but the settings switch from %r" % (PACKAGES[0][5][0][0], ADS_PRODUCTS["WithCmp"]))

    # Unity imports every folder of the package not ending in "~": tooling under tools/ would
    # ship to every app that installs com.ezoic.ads.
    for path in tracked:
        if path.split("/")[0] == "tools":
            problems.append("%s: repository tooling belongs in tools~/ (Unity imports tools/)" % path)
            break

    version = versions.get("com.ezoic.cmp-sdk")
    for readme in (os.path.join(CMP_DIR, "README.md"), "README.md"):
        with open(readme, encoding="utf-8") as f:
            if cmp_install_url(version) not in f.read():
                problems.append("%s: does not give the install URL %s" % (readme, cmp_install_url(version)))

    return report(problems, "com.ezoic.ads and com.ezoic.cmp-sdk %s, Android native %s, "
                  "Swift package %s exactly %s." % (version, android_native, DIST_URL, ios_native))


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
