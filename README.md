# Ezoic Ads SDK for Unity

Monetize your Unity game with Ezoic banner, interstitial, and rewarded ads through a
simple C# API. Android and iOS use the native Ezoic Ads SDK; WebGL uses the
shared Ezoic Game SDK in the browser.

- **Package name:** `com.ezoic.ads`
- **Namespace:** `Ezoic.Ads`
- **Minimum Unity:** 2021.3 LTS

## Platform support

| Platform | Status |
| --- | --- |
| Android | Supported (Minimum API Level 24, Target API Level 34+) |
| iOS | Supported (iOS 15+, Xcode 26.2+) |
| WebGL | Browser Game SDK bridge (see [WebGL games](#webgl-games)) |
| Editor / other platforms | API is callable and safe (see [Editor behavior](#editor-and-unsupported-platforms)) |

On Android the API calls the native `com.ezoic.sdk:ezoic-ads-sdk` library; on iOS it calls the
native `EzoicAdsSDK` library (Swift package). WebGL delegates to `window.EzGameSDK`.
On the editor and other unsupported platforms, calls compile and report unsupported
results, so you can develop without platform guards in your game code.

### Native SDK versions and requirements

| | Android | iOS |
| --- | --- | --- |
| Native Ezoic SDK | `com.ezoic.sdk:ezoic-ads-sdk:1.35.0` (brings `com.ezoic.sdk:ezoic-consent-core:1.35.0` and `com.ezoic.sdk:ezoic-cmp-sdk:1.35.0`) | `EzoicAdsSDK` product of the `ezoic-swift-sdk-dist` Swift package, exactly 1.35.1 |
| Google Mobile Ads (pulled in transitively) | 25.x (`play-services-ads:25.5.0`) | 13.3 or later 13.x |
| Meta Audience Network (pulled in transitively, [can be left out](#meta-audience-network-gam-sdk-bidding)) | Google's adapter `com.google.ads.mediation:facebook:6.21.0.3` (Meta Audience Network SDK 6.21.0) | Google's adapter 6.21.1.0 (`FBAudienceNetwork` 6.21.1) |
| InMobi ([GAM SDK Bidding](#inmobi-gam-sdk-bidding), pulled in transitively) | Google's adapter `com.google.ads.mediation:inmobi:11.5.0.1` | Google's adapter 11.5.0.0 (InMobi SDK 11.5.0, a dynamic framework) |
| Toolchain | Target API Level 34+ (the SDK depends on `androidx.browser:browser:1.8.0`, which needs compileSdk 34+) | Xcode 26.2+ (required by Google Mobile Ads 13.x) |
| Minimum OS | Android 7.0 (API 24) | iOS 15.0 |

If your project also uses the Google Mobile Ads Unity plugin or another package that pins
Google Mobile Ads, use a release built on Google Mobile Ads Android 25.x / iOS 13.3 or later 13.x so EDM4U
can resolve a single version. The Android library needs `play-services-ads` 25.5.0, so a custom
`mainTemplate.gradle` or another plugin that pins an older Google Mobile Ads version must allow
25.5.0. On iOS, Google Mobile Ads must also come in through a single channel: if this package
installs as a Swift package while another plugin installs the `Google-Mobile-Ads-SDK`
CocoaPod, the app links two copies of Google Mobile Ads.

The Android and iOS native SDKs can have their own version numbers (1.27.0 used Android 1.26.0
with iOS 1.27.0). This release uses Android 1.35.0 with iOS 1.35.1. Startup requests retry after temporary network
or server failures, Prebid startup waits at most 5 seconds, and Google Mobile Ads startup fails
with an error after 35 seconds. On iOS a Prebid startup failure no longer blocks Google ads.
Banner refresh also includes the native 1.33.2 change: loaded age plus one continuously visible second.
Native 1.34.0 and 1.35.0 add [smaller banner sizes](#banner-ad), separate iOS tracking and US privacy
choices, and [InMobi startup by the SDK](#inmobi-gam-sdk-bidding). This package's own 1.34.0 and 1.34.1
releases used native 1.33.1 and 1.33.3, so 1.35.0 is the first with the native 1.34.0 changes.
Both pins are exact, so builds use the native release this package was tested with.

## Installation

### 1. Add the package (UPM git URL)

In Unity, open **Window → Package Manager → + → Add package from git URL…** and enter:

```
https://github.com/ezoic/ezoic-unity-sdk.git#v1.35.0
```

Or add it to your project's `Packages/manifest.json` dependencies:

```json
{
  "dependencies": {
    "com.ezoic.ads": "https://github.com/ezoic/ezoic-unity-sdk.git#v1.35.0"
  }
}
```

The `#v1.35.0` suffix pins a released version; omit it to track the default branch.

### 2. Provide the native Android library

The Android ads run on the native `com.ezoic.sdk:ezoic-ads-sdk:1.35.0` library, which is
published on Maven Central together with the libraries it depends on,
`com.ezoic.sdk:ezoic-consent-core:1.35.0` and the Ezoic CMP `com.ezoic.sdk:ezoic-cmp-sdk:1.35.0`
(Gradle and EDM4U add them for you). You need to make that dependency available to your Android build
in **one** of two ways.

**Option A — External Dependency Manager for Unity (EDM4U), recommended.**
Install [EDM4U](https://github.com/googlesamples/unity-jar-resolver). This package ships an
`Editor/EzoicDependencies.xml` manifest, so EDM4U's Android Resolver automatically adds the
native library (from Maven Central) to your generated Gradle build. No further action needed.

**Option B — Manual Gradle dependency.**
If you do not use EDM4U, enable **Custom Main Gradle Template** under
**Project Settings → Player → Android → Publishing Settings**, then add the dependency and the
Maven Central repository to the generated `Assets/Plugins/Android/mainTemplate.gradle`:

```gradle
dependencies {
    implementation 'com.ezoic.sdk:ezoic-ads-sdk:1.35.0'
}
```

Make sure `mavenCentral()` is listed in your project's repositories (in
`settingsTemplate.gradle` or the app `build.gradle`, depending on your Gradle setup).
The **Include Ezoic CMP** and **Include Meta Audience Network** settings apply to a hand-written
dependency too.

Set **Minimum API Level** to 24 or higher and **Target API Level** to 34 or higher under
**Project Settings → Player → Android → Other Settings**.

### 3. Configure the Android manifest (Google Ad Manager app ID)

The native SDK serves through Google Ad Manager, which requires your app ID in the Android
manifest. Enable **Custom Main Manifest** under
**Project Settings → Player → Android → Publishing Settings** and add the `meta-data` entry
inside the `<application>` tag of `Assets/Plugins/Android/AndroidManifest.xml`:

```xml
<manifest>
  <application>
    <meta-data
        android:name="com.google.android.gms.ads.APPLICATION_ID"
        android:value="ca-app-pub-XXXXXXXXXXXXXXXX~YYYYYYYYYY" />
  </application>
</manifest>
```

Replace the value with the Google Ad Manager application ID provided for your account. A
missing or incorrect app ID causes the app to crash on start.

### 4. Provide the native iOS library

iOS ads run on the native `EzoicAdsSDK` library (requires **iOS 15+** and **Xcode 26.2+**),
distributed as the Swift package [`ezoic-swift-sdk-dist`](https://github.com/ezoic/ezoic-swift-sdk-dist).
Unity automatically adds this package's Swift bridge
(`Runtime/Plugins/iOS/EzoicAdsUnityBridge.swift`) to the generated Xcode project as a native
plugin — you do not copy or configure any source yourself. You only need to make the native
library available to the generated Xcode project in **one** of two ways.

**Option A — External Dependency Manager with Swift Package Manager, recommended.**
Install Unity's [External Dependency Manager](https://docs.unity3d.com/Packages/com.unity.external-dependency-manager@2.1/manual/index.html)
2.1 or later (`com.unity.external-dependency-manager`, Unity 2022.3+), or Google's
[EDM4U](https://github.com/googlesamples/unity-jar-resolver) 1.2.189 or later (Unity 2021.3+).
Make sure **Swift Package Manager Integration** is on in the iOS Resolver settings
(**Edit → Project Settings → External Dependency Manager → iOS Resolver** for Unity's EDM,
**Assets → External Dependency Manager → iOS Resolver → Settings** for EDM4U, where it is on by
default). This package's `Editor/EzoicDependencies.xml` then makes the iOS Resolver add the
`https://github.com/ezoic/ezoic-swift-sdk-dist.git` package (exactly version 1.35.1) to the
generated Xcode project and link its `EzoicAdsSDK` product (the ads SDK with the
Ezoic CMP and Meta Audience Network) to `UnityFramework`. With **Include Ezoic CMP** or
**Include Meta Audience Network** off, this package then switches that product to the one
without them (see [Using your own CMP](#using-your-own-cmp) and
[Meta Audience Network](#meta-audience-network-gam-sdk-bidding)).
It also embeds the package's dynamic frameworks (`InMobiSDK.framework`, Amazon's
`DTBiOSSDK.framework` and Prebid's `OMSDK_Prebidorg.framework`) in the `Unity-iPhone` app
target: Xcode embeds a package's dynamic frameworks only in a target that links the package,
and here only `UnityFramework` does.
Xcode resolves the package, and Google Mobile Ads, Prebid Mobile, Amazon APS and InMobi with it,
when you open or build the project. No further action needed.

**Option B — Add the Swift package in Xcode.**
If you do not use EDM, build the Xcode project from Unity, open `Unity-iPhone.xcodeproj`, and
choose **File → Add Package Dependencies…**. Enter
`https://github.com/ezoic/ezoic-swift-sdk-dist.git`, set **Dependency Rule** to
**Exact Version** `1.35.1`, click **Add Package**, and add **one** ads product to the
`UnityFramework` target:

| Product | Ezoic CMP | Meta Audience Network |
| --- | --- | --- |
| `EzoicAdsSDK` | yes | yes |
| `EzoicAdsSDKWithoutCMP` ([Using your own CMP](#using-your-own-cmp)) | no | yes |
| `EzoicAdsSDKNoMeta` ([Meta Audience Network](#meta-audience-network-gam-sdk-bidding)) | yes | no |
| `EzoicAdsSDKWithoutCMPNoMeta` | no | no |

Every ads product loads three dynamic frameworks that the app itself must embed:
`InMobiSDK.framework`, `DTBiOSSDK.framework` and `OMSDK_Prebidorg.framework`. Without them a
device build stops at launch (`Library not loaded: @rpath/InMobiSDK.framework/InMobiSDK`);
a debug build run on the Simulator does not show it. Build once more from Unity with **Append**
after adding the package, and this package's build step embeds them in `Unity-iPhone`. Or add
them yourself: in `Unity-iPhone` → **Build Phases** → **Embed Frameworks**, add each from the
build products folder (`BUILT_PRODUCTS_DIR`) with **Code Sign On Copy**.

A **Replace** build from Unity regenerates the Xcode project and drops the package, so use
**Append** or add it again.

**CocoaPods is not supported from 1.22.0.** CocoaPods trunk stopped receiving Ezoic releases
at 1.19.1 and becomes read-only on December 2, 2026, and this package's bridge needs the 1.22.0
native API. `Editor/EzoicDependencies.xml` therefore declares no CocoaPod: with Swift Package
Manager Integration off, or an EDM4U older than 1.2.189, EDM adds no Ezoic library and the
Xcode build fails with `no such module 'EzoicAdsSDK'`. Turn the integration on (Option A) or
add the package in Xcode (Option B). Remove any `pod 'EzoicAdsSDK'` line you added to a
`Podfile` yourself.

Set the iOS Deployment Target to **15.0 or higher** under
**Project Settings → Player → iOS → Other Settings → Target minimum iOS Version**.

The generated Xcode project's `Info.plist` also needs your Google Ad Manager application
ID, `NSUserTrackingUsageDescription` and the SKAdNetwork IDs; see
[Required App Setup](https://docs.ezoic.com/docs/mobileapps/ios/#required-app-setup-for-ads-to-serve).
`SKAdNetworkItems` needs every ID in Ezoic's combined list,
[docs.ezoic.com/skadnetworkids.xml](https://docs.ezoic.com/skadnetworkids.xml), not just
Google's: Apple reads these only from the app's `Info.plist`, and buyers whose ID is missing
(Amazon, InMobi, Meta, Magnite, PubMatic and other non-Google buyers) can't use SKAdNetwork
attribution. From 1.29.0 that includes Meta's `v9wttpbfk9.skadnetwork` and
`n38lu8286q.skadnetwork` (unless you leave Meta out), and from 1.33.1 InMobi's
`wzmmz9fp6w.skadnetwork`. Unity writes a new `Info.plist` when it
replaces the Xcode project, so re-apply these after each such build (for example from a `[PostProcessBuild]` editor script).

## Meta Audience Network (GAM SDK Bidding)

From 1.29.0 the native SDKs include Google's Meta Audience Network mediation adapter, so Meta
bids for your banner, interstitial and rewarded inventory in Ezoic's Google Ad Manager auctions
(GAM SDK Bidding). Its wins report as Google Ad Manager impressions. There is nothing to
configure or initialize in your game, and no Meta account or placement IDs: Ezoic maps Meta's
placements in Google Ad Manager. Until those mappings exist Meta is in the app but never bids.

It is **on by default**. To leave it out, open **Edit → Project Settings → Ezoic** and turn off
**Include Meta Audience Network**. The setting is saved in `ProjectSettings/EzoicAdsSettings.json`
next to **Include Ezoic CMP**; build scripts can set
`Ezoic.Ads.Editor.EzoicAdsSettings.IncludeMetaAudienceNetwork = false` before building. With it
off:

- **Android:** after Unity generates the Gradle project, the package adds this block to
  `unityLibrary/build.gradle` and `launcher/build.gradle`, so neither Google's Meta adapter nor
  the Meta Audience Network SDK is in the app, and the native SDK stops reporting Meta as
  available:

  ```gradle
  configurations.all {
      exclude group: 'com.google.ads.mediation', module: 'facebook'
      exclude group: 'com.facebook.android', module: 'audience-network-sdk'
  }
  ```

  If you would rather keep it in your own Gradle template (for example to see it in version
  control), paste the same block at the end of `Assets/Plugins/Android/mainTemplate.gradle`
  (**Custom Main Gradle Template**); an exclude there also applies to the launcher. As with the
  CMP, EDM's Android Resolver must patch `mainTemplate.gradle` rather than copy `.aar` files into
  `Assets/Plugins/Android`: the build stops with an error if it finds a copied
  `com.google.ads.mediation.facebook` or `audience-network-sdk` `.aar`.
- **iOS:** after EDM's iOS Resolver has added the Swift package, the package links
  `EzoicAdsSDKNoMeta` instead of `EzoicAdsSDK` (or `EzoicAdsSDKWithoutCMPNoMeta` with
  **Include Ezoic CMP** off too). No Meta or Google Meta adapter code is linked. Build with
  **Replace** after changing the setting. If you add the Swift package in Xcode yourself, add one
  of the `…NoMeta` products (see the table in
  [Provide the native iOS library](#4-provide-the-native-ios-library)).

What to know:

- **Apps for children under 13 must turn it off.** Meta does not allow its SDK in apps whose
  primary audience is children under 13
  ([Meta's COPPA guidance](https://developers.facebook.com/docs/audience-network/optimization/best-practices/coppa)).
  For other apps, `EzoicAds.SetSubjectToCOPPA(true)` also sets Meta's mixed-audience flag, and
  Meta then serves no ads to users in the United States.
- **SKAdNetwork (iOS):** add Meta's `v9wttpbfk9.skadnetwork` and `n38lu8286q.skadnetwork` to
  `SKAdNetworkItems` in `Info.plist`. Both are in
  [docs.ezoic.com/skadnetworkids.xml](https://docs.ezoic.com/skadnetworkids.xml); see
  [Provide the native iOS library](#4-provide-the-native-ios-library).
- **App size:** about **2.4 MB** more in a minified Android release APK (most of it a dex file in
  the Meta SDK's assets, which R8 can't shrink). On iOS the Meta SDK and adapter are static
  libraries linked into `UnityFramework`; nothing extra is embedded.
- **Android manifest:** the merged manifest gains Meta's `com.facebook.ads.AudienceNetworkActivity`,
  the `com.facebook.ads.AudienceNetworkContentProvider` provider and a `<queries>` entry for
  `com.facebook.katana`. Gradle merges them; nothing to add by hand.
- **GDPR:** Meta is not on the IAB Global Vendor List. Google's Additional Consent provider 89
  covers it, read from `IABTCF_AddtlConsent`, which the Ezoic CMP writes for the providers
  configured for your domain. With your own CMP, make sure it writes that key and lists
  provider 89.
- **US state privacy:** after a US opt-out the native SDK turns on Meta's Limited Data Use
  before each Google Ad Manager request, and turns it off when the opt-out is gone.

## InMobi (GAM SDK Bidding)

From 1.33.1 InMobi bids for your banner, interstitial and rewarded inventory in Ezoic's Google
Ad Manager auctions (GAM SDK Bidding) on both platforms, through Google's InMobi mediation
adapter. Its wins report as Google Ad Manager impressions. There is nothing to configure or
initialize in your game, and no InMobi account or placement IDs: Ezoic maps InMobi's placements
in Google Ad Manager.

- **Android:** the native `ezoic-ads-sdk` already depends on Google's adapter
  `com.google.ads.mediation:inmobi:11.5.0.1`; nothing changes for Android in this release.
- **iOS:** native 1.33.0 adds Google's adapter 11.5.0.0 (InMobi SDK 11.5.0) to every ads product,
  the `…WithoutCMP` and `…NoMeta` ones too. There is no setting to leave it out. It needs
  Google Mobile Ads 13.3 or later, which the Swift package now requires.
- **Dynamic framework (iOS):** InMobi's SDK is a dynamic framework, unlike the rest of the
  Ezoic SDK. The app target must embed it, along with `DTBiOSSDK.framework` and
  `OMSDK_Prebidorg.framework`; this package's iOS build step does that for `Unity-iPhone` (see
  [Provide the native iOS library](#4-provide-the-native-ios-library)). If your build pipeline
  replaces Unity's app target or links the package only from a framework target of its own,
  embed these three frameworks in the app target yourself.
- **SKAdNetwork (iOS):** add InMobi's `wzmmz9fp6w.skadnetwork` to `SKAdNetworkItems` in
  `Info.plist`. It is in [docs.ezoic.com/skadnetworkids.xml](https://docs.ezoic.com/skadnetworkids.xml).
- **Startup (1.35.0+):** the native SDK starts the InMobi SDK itself when Google Mobile Ads
  hasn't. With the built-in CMP it waits for the consent decision; with your own CMP, collect
  consent before `Initialize`. Child-directed users are marked age-restricted for InMobi.
- **Your own InMobi account:** if your game already runs the InMobi SDK, let it finish starting
  before `EzoicAds.Initialize`; the Ezoic SDK then leaves it alone. InMobi accepts one account per
  app, so a later start with another account fails.

## Quick start

All API members are safe to call from the Unity main thread. Make your **first** call
(usually `EzoicAds.Initialize`) from the main thread — for example from a `MonoBehaviour`'s
`Start` or `Awake`. Ad event callbacks are always delivered on the Unity main thread, so it is
safe to touch `GameObject`s, UI, and scene state directly from them.

### Initialize

Initialize once, early in your app's lifecycle, with your Ezoic-registered domain:

```csharp
using Ezoic.Ads;
using UnityEngine;

public class AdsBootstrap : MonoBehaviour
{
    void Start()
    {
        EzoicAds.Initialize("example.com", (success, error) =>
        {
            if (success)
            {
                Debug.Log("Ezoic Ads initialized. SDK version: " + EzoicAds.Version);
            }
            else
            {
                Debug.LogWarning("Ezoic Ads init failed: " + error);
            }
        });
    }
}
```

Signal a new screen / pageview at any time after initialization:

```csharp
EzoicAds.TrackPageview();
```

### Privacy and consent (GDPR and US states)

The native SDK includes consent management (CMP), **on by default**:

- **GDPR regions:** an IAB TCF consent dialog. Ad loads wait for the user's decision and then
  fail without one.
- **Covered US states** (the 15 states with consumer privacy laws): a privacy notice card the
  SDK shows by itself at the bottom of the screen, each launch until the user chooses
  **Consent** or **Do Not Sell My Information**. It never blocks the game or holds back ads.
  The choice is written as the standard `IABGPP_*` values.
- **Elsewhere** nothing is shown and ads load as usual.
- **iOS, App Tracking Transparency denied** (1.27.0+): if the user denied tracking (or it is
  restricted), the CMP rejects consent by itself and shows no dialog. `PresentConsentIfRequired`
  reports `Decided` with `RejectAll` (then `AlreadyDecided` once it is stored),
  `PresentConsentSettings` reports `Decided` with `RejectAll` without opening anything, and
  `IsPrivacyOptionsRequired` is `false`, so the "Privacy settings" button hides. If the user
  later allows tracking, the CMP asks again. From 1.35.0 this applies to GDPR regions only: in
  US states tracking permission and the privacy choice are separate, so the notice and the
  settings stay available and denying tracking is not an opt-out.
- **iOS without tracking permission** (1.35.0+), also while the user hasn't been asked: ads are
  non-personalized, no publisher-provided ID is sent, the device ID is temporary, Meta's data use
  is limited and Amazon doesn't bid. This applies with your own CMP too.

So:

1. **Ask for consent once per launch, right after `Initialize`.** You don't need to wait for
   the init callback; the request waits for initialization to finish. In US states it reports
   `NotRequired`, because the SDK shows the notice itself.
2. **Add a "Privacy settings" button** that calls `PresentConsentSettings`, and show it unless
   `EzoicAds.IsPrivacyOptionsRequired` is `false` (`null` means not known yet). In GDPR regions it reopens the TCF dialog
   (TCF policy requires users to be able to change or withdraw consent at any time); in covered
   US states it opens the US privacy settings, reporting `Decided` with `AcceptAll` (not opted
   out) or `RejectAll` (opted out of sale/sharing), or `Dismissed` when closed without saving.

```csharp
EzoicAds.Initialize("example.com", (success, error) => { /* ... */ });

EzoicAds.PresentConsentIfRequired(result =>
{
    // result.Outcome: NotRequired, AlreadyDecided, Decided (see result.Decision),
    // Dismissed (ask again later), AlreadyPresenting, or Failed (see result.Error).
    Debug.Log("Consent: " + result);
});

// "Privacy settings" button handler:
EzoicAds.PresentConsentSettings(result => Debug.Log("Consent settings: " + result));

// Hide the button only where it doesn't apply (false). null means not known yet
// (initialization or the US-state settings are still loading), so keep it visible:
bool showPrivacyButton = EzoicAds.IsPrivacyOptionsRequired != false;
```

Calling `PresentConsentIfRequired` again is harmless: it reports `AlreadyPresenting` while a
dialog is open and `AlreadyDecided` once a valid decision is stored. Call it again after a
`Dismissed` or `Failed` outcome to re-ask.

#### Using your own CMP

If your app already runs another CMP (Google UMP, OneTrust, Didomi, …):

1. **Turn the Ezoic CMP off in code**, so the SDK reads that CMP's `IABTCF_*` / `IABGPP_*`
   values:

   ```csharp
   EzoicAds.Initialize(new EzoicConfiguration("example.com") { CmpEnabled = false }, (success, error) => { /* ... */ });
   ```

2. **Optionally, leave the Ezoic CMP's code out of the app**: open
   **Edit → Project Settings → Ezoic** and turn off **Include Ezoic CMP** (on by default). The
   setting is saved in `ProjectSettings/EzoicAdsSettings.json`; build scripts can set
   `Ezoic.Ads.Editor.EzoicAdsSettings.IncludeCmp = false` before building. With it off:
   - **Android:** after Unity generates the Gradle project, the package adds
     `configurations.all { exclude group: 'com.ezoic.sdk', module: 'ezoic-cmp-sdk' }` to
     `unityLibrary/build.gradle` and `launcher/build.gradle` (`ezoic-ads-sdk` and
     `ezoic-consent-core` stay).
   - **iOS:** after EDM's iOS Resolver has added the Swift package, the package switches the
     product linked to `UnityFramework` from `EzoicAdsSDK` to `EzoicAdsSDKWithoutCMP`
     (`EzoicAdsSDKWithoutCMPNoMeta` with **Include Meta Audience Network** off too) in the
     generated Xcode project. Your code and `import EzoicAdsSDK` don't change.

   Step 1 is still needed: an app without the CMP behaves exactly like `CmpEnabled = false`,
   and with `CmpEnabled` left `true` the native SDK logs a warning at `Initialize`.
   `EzoicAds.IsBuiltInCmpIncluded` tells the two apart at runtime: `true` when the app contains
   the Ezoic CMP, `false` when the build left it out.

   Notes:
   - Leave **Include Ezoic CMP** on if the project also has the standalone `com.ezoic.cmp-sdk`
     package, which needs the CMP; Android and iOS builds stop with an error otherwise.
   - Android: EDM's Android Resolver must patch `mainTemplate.gradle` (**Custom Main Gradle
     Template** on). If it copies the libraries into `Assets/Plugins/Android` instead, a Gradle
     exclude can't remove the copied `ezoic-cmp-sdk` file, so the build stops with an error that
     says so. With a hand-written Gradle dependency (no EDM), the exclude applies as well.
   - iOS: build with **Replace** after changing the setting. If you add the Swift package in
     Xcode yourself, add `EzoicAdsSDKWithoutCMP` (or `EzoicAdsSDKWithoutCMPNoMeta`) instead of
     `EzoicAdsSDK`.

**Manual consent.** You can also pass consent signals yourself. `SetGDPRConsent` writes your
values to `IABTCF_gdprApplies` and `IABTCF_TCString` (since native 1.19.0) and makes the
built-in dialog stand down, but only for the current launch, so call it **before**
`Initialize` on every launch (or set `CmpEnabled = false`):

```csharp
EzoicAds.SetGDPRConsent(true, tcfConsentString);
EzoicAds.SetGPPConsent("DBABBg~BVoAAACA.QA", "8");   // GPP string and applicable section IDs
EzoicAds.SetSubjectToCOPPA(false);
```

The GPP section depends on the user's state (`8` is California's); pass the sections your
string contains. After `SetGPPConsent`, the built-in CMP leaves the `IABGPP_*` values to your
app.

**Standalone consent.** An Ezoic publisher's app that shows no Ezoic ads can use the same CMP
through the separate `com.ezoic.cmp-sdk` package instead; see
[Standalone consent package](#standalone-consent-package-comezoiccmp-sdk). Use one of the two
packages, not both.

### App details for bidders (optional)

```csharp
// Paid or free app (OpenRTB app.paid). Unset (null, the default) sends nothing.
EzoicAds.Initialize(new EzoicConfiguration("example.com") { AppPaid = false }, (success, error) => { /* ... */ });

// The app's content language (ISO-639-1, e.g. "en") and genre, sent with every later ad
// request. Can be called before Initialize; SetAppContent(null, null) clears it.
EzoicAds.SetAppContent(language: "en", genre: "Puzzle");

// The web page that matches the current screen, sent as the content URL of Google Ad Manager
// requests until the next call. Null goes back to the default, your site (https://<domain>/).
EzoicAds.SetContentUrl("https://example.com/recipes/42");
```

Google Ad Manager requests carry a content URL (your site, `https://<domain>/`, unless you call
`SetContentUrl`) and a publisher-provided ID (PPID): an MD5 of the SDK's per-install random ID
and your domain ID, never the advertising ID. The PPID is not sent under COPPA, after a US
opt-out, when ads are non-personalized, or while consent doesn't allow the SDK to store its ID
or can't be read.

### Banner ad

```csharp
using Ezoic.Ads;

// adaptive banner anchored to the bottom of the screen (pass a size like "320x50" for fixed)
var banner = new EzoicBannerAd(adUnitId: 12345, position: BannerPosition.Bottom);

banner.OnLoaded      += () => banner.Show();
banner.OnLoadFailed  += error => Debug.LogWarning("Banner failed: " + error);
banner.OnClicked     += () => Debug.Log("Banner clicked");
banner.OnImpression  += () => Debug.Log("Banner impression");
banner.OnSizeChanged += (width, height) => Debug.Log($"Banner size: {width}x{height}");
banner.CollapseOnNoFill = true; // default: collapse the view after a terminal no-fill

banner.Load();

// later: banner.Hide();  banner.Show();
// when done: banner.Destroy();
```

`BannerPosition` supports `Top`, `Bottom`, `TopLeft`, `TopRight`, `BottomLeft`,
`BottomRight`, and `Center`. Banners stay inside the safe area on both platforms: on Android
the banner is moved clear of the status bar, the navigation bar and a display cutout (notch)
when the game draws behind them (edge-to-edge, the default from Android 15 with Target API
Level 35+), and on iOS it is pinned to the safe area.

**Smaller sizes** (1.35.0+). A banner also accepts smaller standard sizes that fit inside its
requested or adaptive size, so a `"300x250"` banner can show 300x100 or 300x50. `OnSizeChanged`
reports the size that filled, and the banner stays at its position. To request only the one size:

```csharp
banner.AutomaticSizesEnabled = false; // before Load()
```

Sizes that don't fit the screen are not requested. When none is left, `OnLoadFailed` fires.

**Loading before showing.** `Load()` requests an ad right away, also while the banner is hidden,
so you can preload a banner and call `Show()` later. To make the request wait until the banner is
on screen instead, set `LazyLoadEnabled` (1.35.0+). A hidden banner then raises no event until you
call `Show()`, so don't combine it with a `Show()` in `OnLoaded` after a `Hide()`:

```csharp
banner.LazyLoadEnabled = true; // before Load(); default false
```

`Hide()` and `Show()` take effect even while a load is in flight: a banner hidden before its ad
arrives stays hidden. While the US privacy notice card is on screen the SDK hides a banner that
would cover it, and `Show()` does not override that.

Banners refresh after the loaded creative reaches 30 seconds of age (or the interval Ezoic
sets for the ad unit) and the banner has been continuously visible for one second. Hidden,
detached and background time counts toward age, but refresh requires a visible banner, the
app in the foreground and no load already pending. Each new creative resets age and visibility;
a failed replacement keeps the old creative and a full interval between attempts. Server
refresh-off settings and count limits still apply. There is nothing to configure.

Always call `banner.Destroy()` when you are done with a banner; skipping it leaks the native
ad object, since the managed and native peers hold a cross-heap reference cycle that neither
garbage collector can collect on its own.

### Interstitial ad

Interstitials use a static load pattern that hands you a ready instance:

```csharp
using Ezoic.Ads;

EzoicInterstitialAd.Load(
    adUnitId: 23456,
    onLoaded: ad =>
    {
        ad.OnShown        += () => Debug.Log("Interstitial shown");
        ad.OnDismissed    += () => Debug.Log("Interstitial dismissed");
        ad.OnFailedToShow += error => Debug.LogWarning("Show failed: " + error);
        ad.OnImpression   += () => Debug.Log("Interstitial impression");
        ad.OnClicked      += () => Debug.Log("Interstitial clicked");

        if (ad.IsLoaded)
        {
            ad.Show();
        }
        // destroyed for you after OnDismissed (or OnFailedToShow before it was shown);
        // call ad.Destroy() yourself only for an ad you never show
    },
    onFailed: error => Debug.LogWarning("Interstitial load failed: " + error));
```

An interstitial that Google renders is closed by the SDK once it has been in front for about
20 seconds without being dismissed, and `OnDismissed` fires as usual; rewarded ads are never
closed this way.

An interstitial is single-use. From 1.28.0 the SDK destroys it for you after `OnDismissed`, or
after `OnFailedToShow` when it was never shown, so load a new one for the next break. Call
`ad.Destroy()` yourself for an ad you load and never show; skipping it leaks the native ad
object, since the managed and native peers hold a cross-heap reference cycle that neither
garbage collector can collect on its own. Calling `Destroy()` on an ad that was already
destroyed does nothing.

### Rewarded ad

Rewarded ads have the same shape as interstitials, plus an earned-reward event:

```csharp
using Ezoic.Ads;

EzoicRewardedAd.Load(
    adUnitId: 34567,
    onLoaded: ad =>
    {
        ad.OnUserEarnedReward += (type, amount) =>
            Debug.Log($"Reward earned: {amount} {type}");
        ad.OnShown        += () => Debug.Log("Rewarded shown");
        ad.OnDismissed    += () => Debug.Log("Rewarded dismissed");
        ad.OnFailedToShow += error => Debug.LogWarning("Show failed: " + error);
        ad.OnImpression   += () => Debug.Log("Rewarded impression");
        ad.OnClicked      += () => Debug.Log("Rewarded clicked");

        if (ad.IsLoaded)
        {
            ad.Show();
        }
        // destroyed for you after OnDismissed (or OnFailedToShow before it was shown);
        // call ad.Destroy() yourself only for an ad you never show
    },
    onFailed: error => Debug.LogWarning("Rewarded load failed: " + error));
```

Unity still requires `adUnitId` in `EzoicRewardedAd.Load`. The native rewarded SDK
ignores this number as of 1.25.0; the Unity API has no number-free overload yet.

A rewarded ad is single-use and, like an interstitial, is destroyed for you after `OnDismissed`
(or after `OnFailedToShow` when it was never shown). Call `ad.Destroy()` yourself for an ad you
load and never show.

## WebGL games

WebGL builds use the shared browser Game SDK through a JavaScript plug-in. Android
and iOS continue using their native SDKs. Import **WebGL Integration** from the
Package Manager samples for a small game with explicit test mode and reward buttons.

Initialize from the Unity main thread:

```csharp
EzoicAds.Initialize(new EzoicConfiguration("your-approved-domain.com")
{
    WebTestMode = false
}, (success, error) =>
{
    if (!success) Debug.LogWarning(error);
});
```

For local development, set `WebTestMode = true`. Test ads are simulations; they do
not prove live demand or revenue. Initialization rejects an older Game SDK that
does not report the requested mode. The shared browser SDK keeps its first
initialization settings, so reload the page when changing modes. After a failed
initialization, fix the page setup and reload before trying again.

The Unity plug-in loads `https://www.ezojs.com/ezoic/gamesdk.js` when needed. Live
ads also require the approved publisher page's Ezoic web integration and consent
scripts. Add these to your WebGL HTML template before starting Unity:

```html
<script data-cfasync="false" src="https://cmp.gatekeeperconsent.com/min.js"></script>
<script data-cfasync="false" src="https://the.gatekeeperconsent.com/cmp.min.js"></script>
<script async src="https://www.ezojs.com/ezoic/sa.min.js"></script>
<script>
  window.ezstandalone = window.ezstandalone || {};
  ezstandalone.cmd = ezstandalone.cmd || [];
  ezstandalone.cmd.push(function () { ezstandalone.showAds(); });
</script>
```

For a game embedded in another page, the publisher host owns those scripts and
must mark the game iframe with `data-ez-game`. The Unity build loads the Game SDK
inside that iframe. Keep the publisher's consent controls reachable. The native
consent, COPPA and app metadata methods do not configure web consent or bidder
settings; configure those through the publisher's web integration.

WebGL uses the existing interstitial and rewarded classes. `Load` prepares a
single-use handle after initialization; it does not prefetch an ad. The auction
starts at `Show`, so `IsLoaded` does not promise fill. Ad unit numbers are not web
placements. Request rewarded ads only after the player chooses a stated reward.
Grant that reward only in `OnUserEarnedReward`, never in `OnShown` or
`OnDismissed`. A closed or unfilled ad must not block the game.

The bridge pauses `AudioListener.pause` when the ad starts and restores its prior
value after the ad ends. The game owns its gameplay pause: pause on `OnShown`
and restore the prior state on `OnDismissed` or `OnFailedToShow`. Prevent duplicate
button actions while a break is pending. A `busy` failure from a second request
does not mean the first ad has ended. Destroying an ad suppresses its user
callbacks and rewards; internal audio cleanup remains until the ad ends.
The bridge does not synthesize impression or click events from completion.

Signal active play with `EzoicAds.GameplayStart()` and pauses or game over with
`EzoicAds.GameplayStop()`. These signals do not pause Unity for you.
`EzoicAds.CheckAdBlock(callback)` reports the Game SDK's blocker check.

Web banners use the Game SDK's shared banner slot. Its sizes are maximum boxes,
and its anchors are top or bottom. No-fill is reported through `OnLoadFailed`.
Web banner and native banner behavior differ; use the WebGL sample and handle
failures before reserving space.

## Samples

The package ships a **Basic Integration** sample: a single `MonoBehaviour` with an
IMGUI control panel that initializes the SDK and loads, shows, hides, and destroys
banner, interstitial, and rewarded ads while logging every ad event on screen.

To import it, open **Window → Package Manager**, select **Ezoic Ads** in the
package list, open the **Samples** tab, and click **Import** next to
*Basic Integration*. Then attach the imported `EzoicAdsDemo` script to a
`GameObject` in an empty scene, set your domain and ad unit ids in the Inspector,
and build to a device. See the sample's own README for details.

## Editor and unsupported platforms

You do not need to guard Ezoic calls with `#if UNITY_ANDROID`. On the Unity editor and any
platform that is not yet supported:

- Every method is callable and never throws.
- The SDK logs a single one-line warning that the platform is unsupported.
- Load calls (`EzoicBannerAd.Load`, `EzoicInterstitialAd.Load`, `EzoicRewardedAd.Load`) and
  `EzoicAds.Initialize` deliver their failure callback asynchronously, so your event wiring and
  game flow behave the same as on device — you just get a failure instead of a fill.
- `EzoicAds.PresentConsentIfRequired` and `EzoicAds.PresentConsentSettings` deliver a
  `ConsentOutcome.Failed` result asynchronously.
- `EzoicAds.IsInitialized` and `EzoicAds.IsBuiltInCmpIncluded` are `false`,
  `EzoicAds.IsConsentRequired` and `EzoicAds.IsPrivacyOptionsRequired` are `null`, and
  `EzoicAds.Version` is an empty string.

## API reference

### `EzoicAds` (static)

| Member | Description |
| --- | --- |
| `Initialize(string domain, Action<bool, string> onComplete = null)` | Initialize the SDK for your domain. The callback reports `(success, error)`. Calling it again after a successful initialization (e.g. from a reloaded scene) reports success; the native SDK keeps the configuration from the first call. |
| `Initialize(EzoicConfiguration configuration, Action<bool, string> onComplete = null)` | Same, with options. `EzoicConfiguration(string domain)` has `CmpEnabled` (default `true`; set `false` if you run your own CMP, see [Using your own CMP](#using-your-own-cmp)) and `AppPaid` (`bool?`, default `null`: not sent). |
| `IsInitialized` | `true` once initialization succeeds. |
| `TrackPageview()` | Signal a new pageview / screen. |
| `PresentConsentIfRequired(Action<ConsentResult> onComplete = null)` | Show the built-in consent dialog if this user must decide. Call once per launch right after `Initialize`. |
| `PresentConsentSettings(Action<ConsentResult> onComplete = null)` | "Privacy settings": reopens the TCF dialog in GDPR regions, opens the US privacy settings in covered US states. |
| `IsConsentRequired` | `bool?`: `true` when GDPR applies and the built-in dialog is in charge; `null` until initialization completes. |
| `IsPrivacyOptionsRequired` | `bool?`: `true` in a GDPR region or a covered US state while the built-in CMP is in charge, `false` elsewhere, `null` while unknown. Show your "Privacy settings" button unless it is `false`. |
| `IsBuiltInCmpIncluded` | `bool`: `true` when the app contains the Ezoic CMP (the default), `false` when the build left it out (**Include Ezoic CMP** off, see [Using your own CMP](#using-your-own-cmp)). Without it the SDK acts as with `CmpEnabled = false`. Doesn't need `Initialize`. |
| `ResetConsent()` | Delete the built-in dialog's stored decision so it is shown again. |
| `SetGDPRConsent(bool applies, string consentString)` | Set GDPR/TCF consent manually: written to `IABTCF_gdprApplies` / `IABTCF_TCString` (call before `Initialize`; the built-in dialog stands down for this launch). |
| `SetGPPConsent(string gppString, string sectionIds)` | Set GPP consent. |
| `SetSubjectToCOPPA(bool subject)` | Flag child-directed treatment. |
| `SetAppContent(string language, string genre)` | Describe the app's content to bidders (ISO-639-1 language, free-text genre); `null` for both clears it. |
| `SetContentUrl(string url)` | The web page matching the current screen, sent as the content URL of Google Ad Manager requests until the next call (absolute http(s) URL, at most 512 characters); `null` goes back to your site. |
| `Version` | Native SDK version string (empty on unsupported platforms). |

`ConsentResult` has `Outcome` (`ConsentOutcome`: `NotRequired`, `AlreadyDecided`, `Decided`,
`Dismissed`, `AlreadyPresenting`, `Failed`), `Decision` (`ConsentDecision`: `None`,
`AcceptAll`, `RejectAll`, `Custom`; set when `Outcome` is `Decided`), and `Error` (set when
`Outcome` is `Failed`). Consent callbacks run on the Unity main thread.

### `EzoicBannerAd`

Constructor `EzoicBannerAd(int adUnitId, BannerPosition position, string size = null)`
(`size` such as `"320x50"`; `null` requests an adaptive banner). Methods: `Load()`, `Show()`,
`Hide()`, `Destroy()`. Property: `CollapseOnNoFill` (default `true`) collapses the view after a
terminal no-fill when nothing is displayed. Events: `OnLoaded`, `OnLoadFailed(string)`,
`OnClicked`, `OnImpression`, `OnSizeChanged(int width, int height)` (dp/pt; `0, 0` on collapse).
Calling `Load()` again while a load is running does not raise `OnLoadFailed`: the native SDK
(1.28.0+) answers it with `LoadInProgress` (code 3007), which this package drops, and the running
load still raises `OnLoaded` or `OnLoadFailed` itself.

### `EzoicInterstitialAd`

Static `Load(int adUnitId, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)`.
Instance members: `Show()`, `Destroy()`, `IsLoaded`. Events: `OnShown`, `OnFailedToShow(string)`,
`OnDismissed`, `OnImpression`, `OnClicked`. Destroyed automatically after `OnDismissed`, or after
`OnFailedToShow` when it was never shown.

### `EzoicRewardedAd`

Same shape as `EzoicInterstitialAd`, plus `OnUserEarnedReward(string type, int amount)`.

## Standalone consent package (`com.ezoic.cmp-sdk`)

For Ezoic publishers' apps that show **no Ezoic ads**, this repository also ships the CMP on its
own as the `com.ezoic.cmp-sdk` package (namespace `Ezoic.Cmp`), released at the same version.
Each `vX.Y.Z` release also publishes it on its own as the tag `cmp-sdk/vX.Y.Z` (and the branch
`upm/cmp-sdk`), whose root is the package:

```
https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.35.0
```

`EzoicCmp` has the same consent members as `EzoicAds` (`Initialize(domain)`,
`PresentConsentIfRequired`, `PresentConsentSettings`, `IsConsentRequired`,
`IsPrivacyOptionsRequired`, `ResetConsent`) and the same `ConsentResult` shape. It depends only
on the native consent library (`com.ezoic.sdk:ezoic-cmp-sdk` / the `EzoicCmpSDK` Swift package
product), so it can't be combined with **Include Ezoic CMP** off. See [its README](com.ezoic.cmp-sdk~/README.md).

`Ezoic.Cmp` and `Ezoic.Ads` each define `ConsentResult` / `ConsentOutcome` / `ConsentDecision`,
so a script that imports both namespaces must qualify them (e.g. `Ezoic.Ads.ConsentResult`).

**Use one package.** `com.ezoic.ads` already includes the CMP. If an app installs both, each
native library is still linked once (Gradle resolves one `ezoic-cmp-sdk`; EDM merges both
packages' Swift package entries into one reference), and `EzoicAds` takes the CMP over.

## License

See [LICENSE](LICENSE). Copyright (c) 2026 Ezoic Inc.
