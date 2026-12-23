# Changelog

All notable changes to the Ezoic CMP Unity package (`com.ezoic.cmp-sdk`) are documented in
this file. It is released with `com.ezoic.ads` at the same version: each `vX.Y.Z` tag of the
repository is split into the tag `cmp-sdk/vX.Y.Z` (and the branch `upm/cmp-sdk`), whose root is
this package.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.35.0] - 2026-12-23

### Changed
- Uses native Ezoic SDK 1.35.0 on Android and 1.35.1 on iOS, pinned exactly (was 1.33.3), alongside com.ezoic.ads 1.35.0. No CMP API changes. This package's 1.34.0 and 1.34.1 releases used native 1.33.1 and 1.33.3, not native 1.34.0.
- iOS (native 1.34.0): App Tracking Transparency and US state choices are separate. Denied or restricted tracking no longer creates or clears a US opt-out, and the US privacy notice and settings stay available; an opt-out stored earlier stays until the user changes it. In GDPR regions the CMP still rejects consent without a dialog while tracking is denied or restricted.

## [1.34.1] - 2026-12-18

### Changed
- Uses native Ezoic SDK 1.33.3 on Android and iOS, pinned exactly, alongside com.ezoic.ads 1.34.1.
- No CMP API changes. The ads startup and refresh improvements apply to the ads package; this standalone CMP remains mobile-only.

## [1.34.0] - 2026-12-18

Released alongside com.ezoic.ads WebGL support. This CMP package remains Android/iOS-only;
its API and native SDK pins stay at 1.33.1. WebGL consent is managed by the publisher page.

## [1.33.1] - 2026-12-18

### Changed
- Uses native SDK 1.33.1 on Android and iOS. Native pins: `com.ezoic.sdk:ezoic-cmp-sdk:1.33.1` and the `ezoic-swift-sdk-dist` Swift package exactly 1.33.1. No CMP API change. Native 1.33.1 adds InMobi to the ads SDK only: this package's `ezoic-cmp-sdk` and `EzoicCmpSDK` don't include it. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.33.1`.

## [1.29.0] - 2026-12-10

### Changed
- Uses native SDK 1.29.0 on Android and iOS. Native pins: `com.ezoic.sdk:ezoic-cmp-sdk:1.29.0` and the `ezoic-swift-sdk-dist` Swift package exactly 1.29.0. No CMP API change. Native 1.29.0 adds Meta Audience Network to the ads SDK only: this package's `ezoic-cmp-sdk` and `EzoicCmpSDK` don't include it. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.29.0`.

## [1.28.1] - 2026-12-10

### Changed
- Uses native SDK 1.28.1 on Android and iOS: the native CMP identifies itself with its own User-Agent, `EzoicAppSDK/<version> (Android|iOS <os>)`, on the requests it sends to Ezoic. Native pins: `com.ezoic.sdk:ezoic-cmp-sdk:1.28.1` and the `ezoic-swift-sdk-dist` Swift package exactly 1.28.1. No CMP API change. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.28.1`.

## [1.28.0] - 2026-12-09

### Changed
- Native pins: `com.ezoic.sdk:ezoic-cmp-sdk:1.28.0` and the `ezoic-swift-sdk-dist` Swift package **exactly** 1.28.0, instead of up to next major, so iOS builds use the native release this package was tested with, as Android does. If you add the Swift package in Xcode yourself, choose **Exact Version** 1.28.0. No API change.

### Fixed
- Android: the current Activity reference taken for each call is now released.

## [1.27.0] - 2026-12-01

### Changed
- iOS: if the user denied App Tracking Transparency, the Ezoic CMP now rejects consent automatically and shows no dialog; it asks again if the user later allows tracking. Uses native SDK 1.26.0 on Android and 1.27.0 on iOS. While tracking is denied (or restricted), `PresentConsentIfRequired` reports `Decided` with `RejectAll` (then `AlreadyDecided` once stored), `PresentConsentSettings` reports `Decided` with `RejectAll` without opening the dialog, and `IsPrivacyOptionsRequired` is `false`. The iOS `EzoicCmpSDK` Swift package pin moves to 1.27.0 (up to next major); Android stays on `com.ezoic.sdk:ezoic-cmp-sdk:1.26.0`. No CMP API change. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.27.0`.

## [1.26.0] - 2026-11-23

### Changed
- Pin Android `com.ezoic.sdk:ezoic-cmp-sdk` and the iOS `EzoicCmpSDK` Swift package to 1.26.0. No CMP API or behavior change. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.26.0`.

## [1.25.0] - 2026-11-19

### Changed
- Pin Android `com.ezoic.sdk:ezoic-cmp-sdk` and the iOS `EzoicCmpSDK` Swift package to 1.25.0. No CMP API or behavior change. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.25.0`.

## [1.24.0] - 2026-11-17

Released with `com.ezoic.ads` 1.24.0; the Android and iOS native SDKs share the version 1.24.0 again (there is no 1.23 of this package).

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-cmp-sdk:1.24.0` and the `EzoicCmpSDK` product of the `ezoic-swift-sdk-dist` Swift package 1.24.0 (up to next major). The consent types moved into the new native library `com.ezoic.sdk:ezoic-consent-core` / `EzoicConsentCore`, which the CMP library brings in. No API change and no change in how the CMP behaves. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.24.0`.
- This package needs the Ezoic CMP, so it can't be used in a project where `com.ezoic.ads` 1.24.0 has the new **Include Ezoic CMP** setting off: Android and iOS builds stop with an error.

## [1.22.3] - 2026-11-17

This package goes from 1.22.0 straight to 1.22.3: there is no 1.22.1 or 1.22.2. It is released with `com.ezoic.ads` 1.22.3. The Android and iOS native SDKs now have their own version numbers, and this package's version follows the Android one.

### Changed
- Native pins bumped to `com.ezoic.sdk:ezoic-cmp-sdk:1.22.3` and the `EzoicCmpSDK` product of the `ezoic-swift-sdk-dist` Swift package 1.23.2 (up to next major). The consent code in both native libraries is the same as in 1.22.0, so nothing changes in how the CMP behaves and there is no API change. Install with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.22.3`.

## [1.22.0] - 2026-11-11

### Added
- First release, installed with `https://github.com/ezoic/ezoic-unity-sdk.git#cmp-sdk/v1.22.0`. `EzoicCmp` (`Initialize`, `PresentConsentIfRequired`, `PresentConsentSettings`, `IsConsentRequired`, `IsPrivacyOptionsRequired`, `ResetConsent`), `EzoicCmpConfiguration` (`CmpEnabled`, `AutoReadConsent`, `DebugEnabled`, and `AutoPresentConsent`, default `true`, which asks for consent once right after `Initialize`) and the `ConsentResult` / `ConsentOutcome` / `ConsentDecision` types, for Ezoic publishers' apps that don't use `com.ezoic.ads`. Native `com.ezoic.sdk:ezoic-cmp-sdk:1.22.0` on Android and the `EzoicCmpSDK` product of the `ezoic-swift-sdk-dist` Swift package 1.22.0 (up to next major) on iOS, through `Editor/EzoicCmpDependencies.xml`.
- Covered US states: the CMP shows a privacy notice by itself and writes the `IABGPP_*` values; `PresentConsentSettings` opens the US privacy settings there.
- A **Basic Consent** sample.
