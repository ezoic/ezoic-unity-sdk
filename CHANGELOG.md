# Changelog

All notable changes to the Ezoic Ads Unity SDK are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.35.0] - 2026-12-23

Uses native Ezoic SDK 1.35.0 on Android and iOS, pinned exactly (was 1.33.3), so it brings the changes of native 1.34.0 and 1.35.0. This package's own 1.34.0 and 1.34.1 releases did not contain native 1.34.0: they used native 1.33.1 and 1.33.3.

### Added
- `EzoicBannerAd.LazyLoadEnabled`, `false` by default. Native 1.34.0 can hold a banner's request until the banner is on screen, and does so by default. This package turns that off, so a banner loaded while hidden and shown later still loads as before. Set it to `true` before `Load()` to wait for the banner to be visible.
- `EzoicBannerAd.AutomaticSizesEnabled`, `true` by default. See the size change below. Neither property has an effect on WebGL.

### Changed
- **Smaller banner sizes can fill.** A banner with a size, or an adaptive one, now also accepts smaller standard sizes that fit inside it (a 300x250 banner can show 300x100, 300x50 and so on), and `OnSizeChanged` reports the size that filled. Set `AutomaticSizesEnabled = false` before `Load()` to request only the one size.
- **Sizes must fit the screen.** Only sizes that fit the space the banner has are requested. When none fits (a 728x90 banner on a phone with `AutomaticSizesEnabled = false`), `OnLoadFailed` fires without a request.
- **iOS, App Tracking Transparency.** Tracking permission and US state privacy choices are now separate: denying tracking no longer opts the user out in US states, or clears an opt-out, and the US privacy notice and settings stay available. An opt-out stored earlier stays until the user changes it. Without tracking permission, also while the user hasn't been asked, the SDK sends no publisher-provided ID, uses a temporary device ID, requests non-personalized ads, limits Meta's data use and skips Amazon bids. This applies with your own CMP too.
- **InMobi** can now bid through Google Ad Manager in every app where Ezoic has mapped its placements: the native SDK starts the InMobi SDK itself when Google Mobile Ads hasn't. It waits for the consent decision of the built-in CMP; with your own CMP, collect consent before `Initialize`. An app without that mapping keeps InMobi demand through Ezoic's own auction.
- If your game already runs the InMobi SDK with its own InMobi account, let InMobi finish starting before `EzoicAds.Initialize`. InMobi accepts one account per app.

### Fixed
- A banner that collapsed after a no-fill is retried by the native SDK again (up to 3 times while on screen). The hidden container around it held those retries back.
- iOS: the container around a banner no longer shrinks to the size of the last ad. The native SDK measures it to choose the sizes of the next refresh.
- iOS: an adaptive banner is chosen for the width of the safe area, not the full screen.
- iOS: `Show()` on a banner that was hidden and then collapsed is no longer ignored.

### Known issues
- iOS (native 1.35.0): after a smaller ad fills, later refreshes of that banner are limited to that ad's size. Set `AutomaticSizesEnabled = false` to keep a banner at one size.

## [1.34.1] - 2026-12-18

### Changed
- Uses native Ezoic SDK 1.33.3 on Android and iOS, pinned exactly. No public API changes.
- Startup requests retry after 1, 2 and 4 seconds on network failures and server errors (5xx). No retry starts after 35 seconds; a request already running can bring the total wait to about 55 seconds. Blocks and refusals remain final.
- On iOS, a Prebid startup failure no longer blocks Google ads. Both platforms wait at most 5 seconds for Prebid and use it once ready.
- If Google Mobile Ads startup takes longer than 35 seconds, initialization reports a failure through the existing C# callback. Initialization can be called again.
- Includes native 1.33.2 banner and anchor refresh behavior: loaded age (30 seconds by default) plus one continuously visible second. Hidden and background time counts toward age; refresh still requires visibility and foreground activity. Server refresh limits are unchanged.
- WebGL support from the already tagged 1.34.0 release (#26) is retained unchanged.

## [1.34.0] - 2026-12-18

### Added
- WebGL support through the shared browser Game SDK: explicit test/live mode, commercial and rewarded breaks, banners and gameplay signals. Live initialization rejects legacy SDKs that cannot prove the requested mode.
- Audio pauses on ad start and restores its previous state on the terminal result. Destroyed handles suppress user callbacks and rewards while retaining audio cleanup. A reward requires both successful completion and the earned-reward flag.
- WebGL Integration sample with opt-in rewards, duplicate-request guards and game-state restoration. WebGL C# compilation, JavaScript bridge tests and lifecycle regression tests run in CI.

### Notes
- Android and iOS keep native SDK pins at 1.33.1. The standalone CMP remains mobile-only.
- WebGL Load prepares a handle; Show starts the auction. No impression or click event is inferred from completion. Web consent belongs to the publisher page.

## [1.33.1] - 2026-12-18

InMobi, `SetContentUrl`, and iOS apps embed the SDK's dynamic frameworks. Uses native SDK 1.33.1 on Android and iOS. This is the first release of this package since 1.29.0, so it brings the native changes of 1.30.0 to 1.33.0 as well. Native 1.33.0 added InMobi on iOS (the Android SDK already included it); 1.33.1 is a packaging fix on iOS and has no code change on Android.

### Added
- **InMobi bids in Ezoic's Google Ad Manager auctions** (GAM SDK Bidding) through Google's InMobi mediation adapter: on iOS adapter 11.5.0.0 (InMobi SDK 11.5.0), new in native 1.33.0 and part of every ads product (`EzoicAdsSDK`, `…WithoutCMP`, `…NoMeta`); on Android `com.google.ads.mediation:inmobi:11.5.0.1`, which `ezoic-ads-sdk` already depends on. No app code, account or placement IDs; its wins report as Google Ad Manager impressions. See "InMobi (GAM SDK Bidding)" in the README.
- iOS: add InMobi's SKAdNetwork ID `wzmmz9fp6w.skadnetwork` to `SKAdNetworkItems` (it is in [docs.ezoic.com/skadnetworkids.xml](https://docs.ezoic.com/skadnetworkids.xml)).
- `EzoicAds.SetContentUrl(string url)`: the web page that matches the current screen, sent as the content URL of Google Ad Manager requests until the next call. `null` or blank goes back to your site, `https://<domain>/`. An absolute http(s) URL of at most 512 characters; anything else is dropped with a native warning. Can be called before `Initialize`. Android and iOS.

### Changed
- Native pins: `com.ezoic.sdk:ezoic-ads-sdk:1.33.1` and the `ezoic-swift-sdk-dist` Swift package exactly 1.33.1. If you add the Swift package in Xcode yourself, choose **Exact Version** 1.33.1.
- iOS requires Google Mobile Ads 13.3 or later (was 13.0), which Google's InMobi adapter needs. Another plugin that pins Google Mobile Ads iOS must allow 13.3.
- **Google Ad Manager requests carry a content URL and a publisher-provided ID (PPID)** (native 1.30.0). The content URL is your site, `https://<domain>/`, unless you call `SetContentUrl`. The PPID is an MD5 of the SDK's per-install random ID and your domain ID, never the advertising ID; it is not sent under COPPA, after a US opt-out, when ads are non-personalized, or while consent doesn't allow the SDK to store its ID. From native 1.32.0 it is also withheld when consent can't be read (a US GPP section whose opt-out can't be decoded, or a TC string without its GDPR data).
- **Price-floor steps always end with the zero-floor step** (native 1.31.0), so a request is no longer dropped before its last try.
- **Empty banners ask again** (native 1.32.0): a banner whose request ends with no ad retries up to 3 times while it is on screen, instead of staying empty until the screen is left.

### Fixed
- **iOS: the app embeds the SDK's dynamic frameworks.** Every ads product loads `InMobiSDK.framework` (new) and, already before this release, Amazon's `DTBiOSSDK.framework` and Prebid's `OMSDK_Prebidorg.framework`. EDM links the Swift package to `UnityFramework` only, and Xcode embeds a package's dynamic frameworks only in a target that links the package, so the app didn't contain them and a device build could stop at launch with `Library not loaded: @rpath/…framework`. Debug builds run on the Simulator didn't show it. The iOS build post-processor now adds the three frameworks to the `Unity-iPhone` target's **Embed Frameworks** phase (signed on copy), for every combination of **Include Ezoic CMP** and **Include Meta Audience Network**. It leaves the project alone when the app target links the package itself (Xcode embeds them then) and when they are already embedded. If you add the Swift package in Xcode yourself, build once more from Unity with **Append**, or embed them by hand (see the README).

## [1.29.0] - 2026-12-10

Meta Audience Network. Uses native SDK 1.29.0 on Android and iOS. No change to the runtime API.

### Added
- **Meta Audience Network bids in Ezoic's Google Ad Manager auctions** (GAM SDK Bidding) through Google's Meta mediation adapter, which native 1.29.0 includes: on Android `com.google.ads.mediation:facebook:6.21.0.3` (Meta Audience Network SDK 6.21.0), a dependency of `ezoic-ads-sdk`; on iOS adapter 6.21.1.0 with `FBAudienceNetwork` 6.21.1, linked by the `EzoicAdsSDK` product. Nothing to configure or initialize in your game; Meta stays dormant until Ezoic has mapped your ad units to Meta in Google Ad Manager. Its wins report as Google Ad Manager impressions. A minified Android release APK grows by about 2.4 MB. `SetSubjectToCOPPA(true)` also sets Meta's mixed-audience flag, and a stored US opt-out turns on Meta's Limited Data Use. See "Meta Audience Network (GAM SDK Bidding)" in the README.
- **Include Meta Audience Network** project setting (**Edit → Project Settings → Ezoic**, default on, saved in `ProjectSettings/EzoicAdsSettings.json` next to **Include Ezoic CMP**; build scripts can set `Ezoic.Ads.Editor.EzoicAdsSettings.IncludeMetaAudienceNetwork`). Apps whose primary audience is children under 13 must turn it off (Meta's COPPA policy). With it off, Android builds add `configurations.all { exclude group: 'com.google.ads.mediation', module: 'facebook'; exclude group: 'com.facebook.android', module: 'audience-network-sdk' }` to the generated `unityLibrary/build.gradle` and `launcher/build.gradle`, and iOS builds link `EzoicAdsSDKNoMeta` (or `EzoicAdsSDKWithoutCMPNoMeta` with **Include Ezoic CMP** off too) instead of `EzoicAdsSDK`. The build stops with an error if EDM copied the Meta `.aar` files into `Assets/Plugins/Android` instead of patching `mainTemplate.gradle`.
- iOS: add Meta's SKAdNetwork IDs `v9wttpbfk9.skadnetwork` and `n38lu8286q.skadnetwork` to `SKAdNetworkItems` (both are in [docs.ezoic.com/skadnetworkids.xml](https://docs.ezoic.com/skadnetworkids.xml)) unless you leave Meta out.

### Changed
- Native pins: `com.ezoic.sdk:ezoic-ads-sdk:1.29.0` and the `ezoic-swift-sdk-dist` Swift package exactly 1.29.0. If you add the Swift package in Xcode yourself, choose **Exact Version** 1.29.0 and one of `EzoicAdsSDK`, `EzoicAdsSDKWithoutCMP`, `EzoicAdsSDKNoMeta` or `EzoicAdsSDKWithoutCMPNoMeta`.
- The iOS build post-processor now picks among the four ads products, matching whole product names (`EzoicAdsSDK` is a prefix of the other three), and switches a previous build's product to the one the two settings ask for.

## [1.28.1] - 2026-12-10

### Changed
- Uses native SDK 1.28.1 on Android and iOS: the native SDK identifies itself with its own User-Agent, `EzoicAppSDK/<version> (Android|iOS <os>)`, on the requests it sends to Ezoic (before: `okhttp/4.12.0` on Android, the CFNetwork default on iOS). Native pins: `com.ezoic.sdk:ezoic-ads-sdk:1.28.1` and the `ezoic-swift-sdk-dist` Swift package exactly 1.28.1. No Unity API change.

## [1.28.0] - 2026-12-09

Bug fixes. Uses native SDK 1.28.0 on Android and iOS. No API change: the behavior changes below need nothing in your game, except that you no longer need to destroy a full-screen ad after it is dismissed.

### Fixed
- **Banners no longer cover the US privacy notice card.** While the card is on screen the native SDK hides a banner that would cover it; this package set the banner view's visibility itself (iOS on every size change and `Show()`, Android when an ad filled), which undid that, so a bottom banner could sit on top of the card's buttons. The banner is now inside a container this package owns, and `Show()`, `Hide()` and collapse change only the container.
- **Android: `Hide()` during a load stays hidden.** `Load(); Hide();` showed the banner again when the ad arrived, because the native SDK makes a filled banner visible. The container keeps it hidden until `Show()`.
- **Android: banners stay in the safe area.** A top or bottom banner is moved clear of the status bar, the navigation bar and a display cutout when the game draws behind them (edge-to-edge, the default from Android 15 with Target API Level 35+); before, a bottom banner could sit under the navigation bar. iOS already used the safe area.
- **Android: `SetGDPRConsent(applies, null)` and `SetGPPConsent(null, …)` work.** A `null` string could fail to reach the native SDK (Unity cannot pick the Java method from a `null` argument), so the call was dropped with a logged exception. They are now called by exact JNI signature and pass a real `null`, which clears the value.
- **Interstitial and rewarded ads are destroyed after use.** As in the other Ezoic SDKs, the ad is destroyed by itself after `OnDismissed`, or after `OnFailedToShow` when it was never shown; on iOS the bridge kept every spent ad until the game called `Destroy()`. Call `Destroy()` yourself only for an ad you load and never show; calling it again is harmless. On Android the native listener is cleared before the ad is destroyed.
- **Android: fewer JNI references.** The current Activity reference taken for every call is released, and the native `EzoicAds` instance is looked up once instead of on every call and property read.
- **Banners ignore the native `LoadInProgress` error (code 3007).** Native 1.28.0 answers a `loadAd()` made while a banner load is running with a load failure carrying code 3007, while the running load still reports its own result. A second `Load()` therefore raised `OnLoadFailed` for a banner that was still loading. Both bridges now drop code 3007: no `OnLoadFailed`, no collapse, no teardown. Interstitial and rewarded loads are unaffected (every load is a new ad).
- The Basic Integration sample no longer calls the SDK from every `OnGUI` pass; it updates its labels and buttons from SDK events.

### Changed
- Native pins: `com.ezoic.sdk:ezoic-ads-sdk:1.28.0` and the `ezoic-swift-sdk-dist` Swift package **exactly** 1.28.0 (both EDM manifests and the CI type-check package). The iOS pin was "up to next major", so an iOS build could resolve a newer native release than this package was tested with, while Android was always exact (earlier entries here that say "pin" for iOS meant that minimum). If you add the Swift package in Xcode yourself, choose **Exact Version** 1.28.0.
- The repository's tooling moved from `tools/` to `tools~/`, so Unity no longer imports it into projects that install the package.

## [1.27.0] - 2026-12-01

### Changed
- iOS: if the user denied App Tracking Transparency, the Ezoic CMP now rejects consent automatically and shows no dialog; it asks again if the user later allows tracking. Uses native SDK 1.26.0 on Android and 1.27.0 on iOS. While tracking is denied (or restricted), `PresentConsentIfRequired` reports `Decided` with `RejectAll` (then `AlreadyDecided` once stored), `PresentConsentSettings` reports `Decided` with `RejectAll` without opening the dialog, and `IsPrivacyOptionsRequired` is `false`. The iOS `EzoicAdsSDK` Swift package pin moves to 1.27.0 (up to next major); Android stays on `com.ezoic.sdk:ezoic-ads-sdk:1.26.0`. No Unity API change.

## [1.26.0] - 2026-11-23

### Changed
- Pin Android `com.ezoic.sdk:ezoic-ads-sdk` and the iOS `EzoicAdsSDK` Swift package to 1.26.0. Banner bid requests now tell bidders where the ad sits on screen (OpenRTB `banner.pos`): the native SDK measures the banner view when it asks for bids. A Unity banner is overlaid on the game view, so it reports above the fold; a banner hidden with `Hide()` when it asks for bids sends no position. No Unity API change and nothing to change in your game.

## [1.25.0] - 2026-11-19

### Changed
- Pin Android `com.ezoic.sdk:ezoic-ads-sdk` and the iOS `EzoicAdsSDK` Swift package to 1.25.0. The native rewarded loaders now accept a call without an ad unit number. The Unity `EzoicRewardedAd.Load` method still requires `adUnitId`; native rewarded loads ignore its value. No Unity API change.

## [1.24.0] - 2026-11-17

This package goes from 1.22.3 to 1.24.0, the version the Android and iOS native SDKs now share again (there is no 1.23 of this package). The Ezoic CMP stays included and on by default; apps that use another CMP can now leave its code out of the build.

### Added
- **Include Ezoic CMP** project setting (**Edit → Project Settings → Ezoic**, default on, saved in `ProjectSettings/EzoicAdsSettings.json`; build scripts can set `Ezoic.Ads.Editor.EzoicAdsSettings.IncludeCmp`). Turn it off only if your app uses another CMP, together with `CmpEnabled = false`. With it off, Android builds add `configurations.all { exclude group: 'com.ezoic.sdk', module: 'ezoic-cmp-sdk' }` to the generated `unityLibrary/build.gradle` and `launcher/build.gradle`, and iOS builds link the `EzoicAdsSDKWithoutCMP` product of the Swift package instead of `EzoicAdsSDK` (after EDM's iOS Resolver has added it). The app then behaves exactly as with `CmpEnabled = false`. The build stops with an error if the project also has `com.ezoic.cmp-sdk` (which needs the CMP), or if EDM copied the Android libraries into `Assets/Plugins/Android` instead of patching `mainTemplate.gradle`. See "Using your own CMP" in the README.
- `EzoicAds.IsBuiltInCmpIncluded` (`bool`): `true` when the app contains the Ezoic CMP, `false` when the build left it out. `false` in the editor and on unsupported platforms.

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.24.0` and the `EzoicAdsSDK` Swift package 1.24.0 (up to next major). The native consent types (`ConsentOutcome`, `ConsentDecisionType`, `ConsentOutcomeListener`, iOS `EzoicErrorCode`) moved into a new small library, `com.ezoic.sdk:ezoic-consent-core` / `EzoicConsentCore`, which the ads library brings in alongside `ezoic-cmp-sdk`. Nothing changes for code that only uses this package's C# API. If your own Swift code uses CMP-only types (`EzoicCmp`, `EzoicCmpConfiguration`, `CmpError`), add `import EzoicCmpSDK`: `import EzoicAdsSDK` no longer re-exports them. If you added the Swift package in Xcode yourself, update it to 1.24.0 or later.

## [1.22.3] - 2026-11-17

This package goes from 1.22.0 straight to 1.22.3: there is no 1.22.1 or 1.22.2, and this release has every native change since 1.22.0. The Android and iOS native SDKs now have their own version numbers, and this package's version follows the Android one. No API change in this package: the iOS native SDK's new sticky anchor banner (`EzoicAnchorAd`) is not available through this package's C# API.

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.22.3` (which brings `com.ezoic.sdk:ezoic-cmp-sdk:1.22.3`) and the `EzoicAdsSDK` Swift package 1.23.2 (up to next major). If you added the Swift package in Xcode yourself, update it to 1.23.2 or later.
- Interstitials: an interstitial that Google renders is closed by the SDK once it has been in front for about 20 seconds without being dismissed, and `OnDismissed` fires as usual. Google decides when its close button appears, and a few video ads withheld it for minutes, with no way for the game to close them. Time the ad spends covered (a store page, a browser, the game in the background) does not count. Rewarded ads are never closed this way. Nothing to change in your game.
- Banners created without a size: the native SDKs request the largest of 728x90, 468x60 and 320x50 that fits the width the banner has, not the screen width. A Unity banner is overlaid on the game view, so most games get the same size as before. On iOS the width is measured inside the safe area, so an iPhone whose safe area in landscape is narrower than 728 points can get 468x60 where it got 728x90.

### Fixed
- Android: a banner won by a header bidding (Prebid) ad is shown at its real size. Before, the SDK could shrink it to about 1x1 right after it loaded, so the ad counted as loaded but was not visible, and `OnSizeChanged` reported the requested size and then a tiny one.

## [1.22.0] - 2026-11-11

### Added
- `EzoicAds.IsPrivacyOptionsRequired` (`bool?`): `true` in a GDPR region or a covered US state while the built-in CMP is in charge, so you know when to show a "Privacy settings" button; `null` while unknown.
- `EzoicAds.SetAppContent(string language, string genre)` describes the app's content to bidders (OpenRTB `app.content`; ISO-639-1 language, free-text genre; `null` for both clears it), and `EzoicConfiguration.AppPaid` (`bool?`, default `null`: not sent) sets OpenRTB `app.paid`.
- US-state privacy (native 1.22.0, no code change): in the 15 covered US states the SDK shows a privacy notice card by itself each launch until the user chooses **Consent** or **Do Not Sell My Information**, and writes the IAB GPP (`IABGPP_*`) values. Ads never wait for it. After an opt-out, Google Ad Manager requests carry restricted data processing.
- `PresentConsentSettings` is region-aware: in covered US states it opens the US privacy settings and reports `Decided` with `AcceptAll` (not opted out) or `RejectAll` (opted out), or `Dismissed`. In GDPR regions it reopens the TCF dialog, as before. `PresentConsentIfRequired` reports `NotRequired` in US states. There are no new `ConsentOutcome` values.
- New package **`com.ezoic.cmp-sdk`** in this repository (`com.ezoic.cmp-sdk~/`), for Ezoic publishers' apps that show no Ezoic ads: `EzoicCmp` with the same consent members and `ConsentResult` shape, on the native `com.ezoic.sdk:ezoic-cmp-sdk` / `EzoicCmpSDK` libraries. Each release publishes it on its own as the tag `cmp-sdk/vX.Y.Z` (and the branch `upm/cmp-sdk`); install it with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.22.0`. Its `EzoicCmpConfiguration.AutoPresentConsent` (default `true`) asks for consent once right after `Initialize`. `Ezoic.Cmp` and `Ezoic.Ads` both define `ConsentResult` / `ConsentOutcome` / `ConsentDecision`, so a script importing both namespaces must qualify them. Use one of the two packages; if an app installs both, each native library is linked once and `EzoicAds` takes the CMP over.

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.22.0` and the `EzoicAdsSDK` Swift package 1.22.0 (up to next major). The native consent code moved into its own library, `com.ezoic.sdk:ezoic-cmp-sdk:1.22.0` / the `EzoicCmpSDK` module, which the ads library brings in; its Java package and Swift types keep their names, and nothing changes for code that only uses this package's C# API. If your own Swift code reads `.failed(let error)` from the native `ConsentOutcome`, its type is now `Error`: read the code with `(error as? EzoicErrorCode)?.code`.
- iOS: a `ConsentResult` with `Outcome == Failed` always carries an `Error` message, and an outcome value this package does not know reads as `Dismissed`.

### Removed
- The iOS CocoaPods fallback (`iosPod EzoicAdsSDK ~> 1.19` in `Editor/EzoicDependencies.xml`). CocoaPods trunk stopped receiving Ezoic releases at 1.19.1 and becomes read-only on December 2, 2026, and this package's bridge needs the 1.22.0 API. iOS needs the Swift package: keep **Swift Package Manager Integration** on in EDM's iOS Resolver (EDM4U 1.2.189+, Unity's EDM 2.1+), or add the package in Xcode (see the README). Remove any `pod 'EzoicAdsSDK'` line from a hand-edited `Podfile`.

## [1.21.0] - 2026-11-04

### Changed
- Native SDK pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.21.0` and the `EzoicAdsSDK` Swift package 1.21.0 (up to next major). No API change in this package.
- Banners now refresh automatically every 30 seconds, or at the interval Ezoic sets for the ad unit. This package never exposed refresh settings, so there is nothing to change in your game.
- Android: InMobi joins Ezoic's Google Ad Manager auctions through GAM SDK Bidding. The native library now includes Google's InMobi adapter (`com.google.ads.mediation:inmobi:11.5.0.1`); nothing to configure. EDM4U / Gradle also pull in Google Mobile Ads `play-services-ads` 25.5.0 (was 25.2.0), Kotlin stdlib 2.2.21 and kotlinx-coroutines 1.10.1. If a custom `mainTemplate.gradle` or another plugin pins `play-services-ads`, it must allow 25.5.0. This package has no Kotlin sources, so the native SDK's Kotlin 2.2+ requirement (for apps that compile Kotlin against Google Mobile Ads) only applies if your project compiles its own Kotlin against it.
- iOS: with its debug logging on, native 1.21.0 logs a warning at initialize when `Info.plist` lacks `SKAdNetworkItems`, lacks Google's or InMobi's SKAdNetwork ID, or has uppercase IDs. This package does not turn native debug logging on.
- iOS CocoaPods installs (`~> 1.19`, unchanged) keep resolving the newest `EzoicAdsSDK` on CocoaPods trunk: 1.19.1 until the final 1.20.0 release lands (trunk is read-only from December 2, 2026; 1.21.0 is not on trunk). They don't get the 1.21.0 native changes: banners there refresh only when Ezoic's server turns refresh on for the ad unit. The Swift package gets 1.21.0.

## [1.20.0] - 2026-11-04

### Added
- iOS: Swift Package Manager install. `Editor/EzoicDependencies.xml` declares the native SDK as the Swift package `https://github.com/ezoic/ezoic-swift-sdk-dist.git` (product `EzoicAdsSDK`, up to next major version from 1.20.0). With Unity's External Dependency Manager 2.1+ or EDM4U 1.2.189+ and **Swift Package Manager Integration** on in the iOS Resolver settings, EDM adds the package to the generated Xcode project and skips the `EzoicAdsSDK` CocoaPod. Without EDM, add the package in Xcode (see the README).

### Changed
- iOS native SDK 1.20.0. Only its dependencies change: Prebid Mobile 3.4.1 and Amazon APS 5.6.6 now come from their official Swift packages, and Google Mobile Ads stays on 13.x. No API change. Android stays on `com.ezoic.sdk:ezoic-ads-sdk:1.19.1`.
- The CocoaPod requirement is now `~> 1.19` (was `~> 1.19.1`), so EDM without Swift Package Manager, and manual Podfiles, resolve 1.19.1 today and 1.20.0 once it is published to CocoaPods trunk.

### Deprecated
- The CocoaPods install path. CocoaPods trunk becomes permanently read-only on December 2, 2026, so the `EzoicAdsSDK` pod gets no native SDK updates after 1.20.0. Move to Swift Package Manager to keep receiving them.

## [1.19.1] - 2026-10-23

### Fixed
- Native SDK pins bumped to 1.19.1. Android release builds made with Android Gradle Plugin 9 no longer crash at startup with "Failed to create an instance of androidx.work.impl.WorkDatabase". On iOS, consent set with `SetGDPRConsent` / `SetGPPConsent` now reaches Google Mobile Ads, IMA and Amazon.

## [1.19.0] - 2026-10-23

### Added
- Consent APIs for the native SDKs' built-in IAB TCF consent dialog (CMP): `EzoicAds.PresentConsentIfRequired(Action<ConsentResult>)`, `EzoicAds.PresentConsentSettings(Action<ConsentResult>)`, `EzoicAds.IsConsentRequired` and `EzoicAds.ResetConsent()`, with the `ConsentResult` / `ConsentOutcome` / `ConsentDecision` types. Results are delivered on the Unity main thread. In the editor and on unsupported platforms the present calls report `ConsentOutcome.Failed`.
- `EzoicConfiguration` with `CmpEnabled` (default `true`) and the `EzoicAds.Initialize(EzoicConfiguration, Action<bool, string>)` overload. Set `CmpEnabled = false` if your app runs another CMP.
- The Basic Integration sample asks for consent after `Initialize` and has "Privacy settings" and "Reset consent" buttons.

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.19.0` / `EzoicAdsSDK ~> 1.19.0` (from 1.11.0). Every native API the bridges call is unchanged. The native SDKs now send COPPA to Google Mobile Ads, IMA and Amazon, keep the device id only while consent allows storage, send a launch pageview for apps that initialize after their first screen, and no longer hold ad requests for 2 s waiting on a pageview id.
- **Requirements raised by the native SDKs:** iOS 15.0+ (was 14.0) and Xcode 26.2+; Google Mobile Ads 13.x on iOS and 25.x on Android (pulled in transitively; was 12.x / 22.x). Android still needs Minimum API Level 24, and now Target API Level 34+ (the native SDK depends on `androidx.browser:browser:1.8.0`, which needs compileSdk 34). If your project also uses the Google Mobile Ads Unity plugin, use a release built on those Google Mobile Ads versions.
- **Action required for GDPR-region users:** since native 1.13 the built-in consent dialog is on by default, and ad loads for users in GDPR regions fail until they have decided. Call `EzoicAds.PresentConsentIfRequired` right after `EzoicAds.Initialize` and add a "Privacy settings" button that calls `EzoicAds.PresentConsentSettings`, or set `EzoicConfiguration.CmpEnabled = false` if you run your own CMP. `SetGDPRConsent` now also makes the built-in dialog stand down for the current launch, so call it before `Initialize`.

### Fixed
- iOS: the Swift bridge imported `EzoicAdsSDK`, but the `EzoicAdsSDK` CocoaPod (the EDM4U / Podfile install path) vends the module `EzoicAdsSDKBinary`, so Unity iOS builds failed to compile the bridge. It now imports `EzoicAdsSDKBinary` when available and falls back to `EzoicAdsSDK` (SwiftPM). CI now also compiles the bridge against the real CocoaPod.
- `EzoicAds.Initialize` called again after the SDK is already initialized (for example from a scene that is loaded twice) now reports success instead of failing with "Ezoic SDK is already initialized." (native error 1002). The native SDK keeps the configuration from the first call.

## [1.11.0] - 2026-09-23

### Changed
- Rewarded reports can include the reward name, and a close before the reward is granted. The native SDK sends those reports. No Unity API change. Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.11.0` / `EzoicAdsSDK ~> 1.11.0`.

## [1.10.1] - 2026-09-14

### Fixed
- Impression reporting: the impression event now reports the ad unit path without the network-code prefix, so rendered app impressions are counted correctly in Ezoic reporting. Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.10.1` / `EzoicAdsSDK ~> 1.10.1`. No Unity API change.

## [1.10.0] - 2026-09-11

### Changed
- Rewarded ads report their lifecycle (request, start, reward granted, close, failed-to-show) so rewarded performance can be tracked per placement. Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.10.0` / `EzoicAdsSDK ~> 1.10.0`. No Unity API change.

## [1.9.1] - 2026-09-11

### Changed
- Rewarded ads pass a server-issued rewarded impression id to Google Mobile Ads as the server-side verification (SSV) `user_id`, so SSV callbacks for rewarded completions can be matched. Native pins bumped to `com.ezoic.sdk:ezoic-ads-sdk:1.9.1` / `EzoicAdsSDK ~> 1.9.1`. No Unity API change.

## [1.9.0] - 2026-09-11

### Added

- `EzoicBannerAd.CollapseOnNoFill` (default `true`) and `OnSizeChanged(int width, int height)` so unfilled banners collapse instead of leaving a blank hole. Native SDKs keep the previous creative on screen through a failed refresh.

### Changed

- Bump native Ezoic Ads SDK pins to 1.9.0.
- iOS: the banner overlay now starts at zero height and is sized from the native SDK's size-changed callback once a creative fills (matching Android's `WRAP_CONTENT` overlay), so an unfilled banner no longer reserves or intercepts taps in a blank strip.

## [1.8.0] - 2026-09-08

### Changed

- Bump native Ezoic Ads SDK pins to 1.8.0. `testMode` now also requests $0.00 Ezoic test-ad fill on no-demand auctions (development builds / simulators only); the first auction is still a real auction.

## [1.7.0] - 2026-09-08

### Changed

- Bump native SDK pins to 1.7.0. Prebid floor gate: the native SDKs now attach Prebid keywords to the GAM request only when the Prebid bid meets the current eb_br rung floor (Google-only requests otherwise), mirroring web adjustHbValues; ad-unit config parses the new `targeting_floors` array parallel to `targeting_hashes`. Prebid Mobile demand is fetched once per load.

## [1.6.1] - 2026-09-02

### Changed

- Bump native SDK pins to 1.6.1 (AppSDK/BundleId on ad-config requests; imp.ext.ezoic identity echo on auction imps).
- Native SDKs now fit the Prebid creative size to the ad view width before resizing (outstream video fills the frame; no more clipped 640x360 creatives).

## [1.0.1] - 2026-07-06

### Fixed

- `EzoicMainThreadDispatcher.Init()` called `DontDestroyOnLoad` unconditionally,
  which throws `InvalidOperationException` outside play mode. Any first SDK call
  from an editor script or EditMode test crashed instead of being a safe no-op as
  documented. `DontDestroyOnLoad` is now only applied while playing.

## [1.0.0] - 2026-07-05

First public release.

### Added

- Android support backed by the native `com.ezoic.sdk:ezoic-ads-sdk:1.5.0`
  library and iOS support backed by the native `EzoicAdsSDK` CocoaPod
  (`~> 1.5.0`, iOS 14+), both resolved through the External Dependency Manager
  for Unity (EDM4U) or a manual Gradle dependency / Podfile line. The full
  `EzoicAds`, `EzoicBannerAd`, `EzoicInterstitialAd`, and `EzoicRewardedAd` API
  behaves identically on both platforms: ad event callbacks are delivered on the
  Unity main thread, calls after `Destroy()` are safe no-ops, and no call throws.
- Banner, interstitial, and rewarded ad types with their full event surfaces,
  including the rewarded ad's `OnUserEarnedReward(string type, int amount)`.
- On unsupported platforms (including the Unity editor) the full API remains
  callable: it logs a one-line warning and delivers load callbacks as failures so
  game code runs unchanged.
- "Basic Integration" sample (importable from the Package Manager Samples tab): a
  single MonoBehaviour with an IMGUI control panel that initializes the SDK and
  loads, shows, hides, and destroys every ad type while logging each ad event.

## [0.1.0] - 2026-07-05

Initial release.

### Added

- `EzoicAds` entry point: `Initialize`, `IsInitialized`, `TrackPageview`,
  `SetGDPRConsent`, `SetGPPConsent`, `SetSubjectToCOPPA`, and `Version`.
- `EzoicBannerAd` with positional placement (`BannerPosition`), `Load`, `Show`,
  `Hide`, `Destroy`, and the `OnLoaded`, `OnLoadFailed`, `OnClicked`, and
  `OnImpression` events.
- `EzoicInterstitialAd` with a static `Load` pattern, `Show`, `Destroy`,
  `IsLoaded`, and the `OnShown`, `OnFailedToShow`, `OnDismissed`, `OnImpression`,
  and `OnClicked` events.
- `EzoicRewardedAd` with the same shape as the interstitial plus
  `OnUserEarnedReward`.
- Android support backed by the native `com.ezoic.sdk:ezoic-ads-sdk:1.5.0`
  library, resolved through the External Dependency Manager for Unity (EDM4U) or
  a manual Gradle dependency.
- On unsupported platforms (including the Unity editor) the full API is callable:
  it logs a one-line warning and delivers load callbacks as failures so game code
  runs unchanged.

[Unreleased]: https://github.com/ezoic/ezoic-unity-sdk/compare/v1.9.0...HEAD
[1.9.0]: https://github.com/ezoic/ezoic-unity-sdk/releases/tag/v1.9.0
[1.0.1]: https://github.com/ezoic/ezoic-unity-sdk/releases/tag/v1.0.1
[1.0.0]: https://github.com/ezoic/ezoic-unity-sdk/releases/tag/v1.0.0
[0.1.0]: https://github.com/ezoic/ezoic-unity-sdk/releases/tag/0.1.0
