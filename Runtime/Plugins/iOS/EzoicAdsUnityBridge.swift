//
//  EzoicAdsUnityBridge.swift
//  Ezoic Ads SDK for Unity — iOS native bridge
//
//  C-ABI shim between the Unity C# runtime (Runtime/iOS/IosBridge.cs) and the
//  published EzoicAdsSDK xcframework. Every export is prefixed
//  `ezoic_unity_` and declared `@_cdecl` so IL2CPP can bind it via
//  [DllImport("__Internal")]. The C# extern set and this export set are kept in
//  lockstep by tools~/audit-extern.py (name + parameter-count equality, both
//  directions).
//
//  ==========================================================================
//  THREADING INVARIANT — READ BEFORE EDITING
//  --------------------------------------------------------------------------
//  Every @_cdecl entry point hops to DispatchQueue.main before it touches a
//  registry, a callback pointer, or any UIKit object. The SDK delivers its
//  delegate callbacks on the main thread, and the init / load completions are
//  re-dispatched to main here. Therefore ALL registry access and ALL C
//  function-pointer invocations happen on the main thread only — no locking is
//  used or needed. Do not call these exports off-main and do not add
//  background work that reads or mutates the registries or callback globals.
//
//  C-STRING ABI
//  --------------------------------------------------------------------------
//  Strings passed C#→Swift arrive as UnsafePointer<CChar>? and are copied into
//  a Swift String immediately (String(cString:)). Strings passed Swift→C# are
//  handed to the callback as a temporary C string that is valid ONLY for the
//  synchronous duration of the call (`message.withCString { cb($0) }`); the C#
//  trampoline copies it immediately (Marshal.PtrToStringUTF8). The only
//  heap-allocated string that crosses the boundary is ezoic_unity_version()
//  (strdup); C# frees it with ezoic_unity_free_string().
//
//  NO-THROW ABI
//  --------------------------------------------------------------------------
//  Nothing here is `throws`; the SDK calls used below are non-throwing. Do not
//  introduce a throwing call inside an @_cdecl body without wrapping it.
//  ==========================================================================

import Foundation
import UIKit
// The prebuilt XCFramework's module is EzoicAdsSDKBinary (a hand-vendored or
// CocoaPods-style install); the Swift package's products EzoicAdsSDK and
// EzoicAdsSDKWithoutCMP both import it as EzoicAdsSDK. Both re-export the
// consent core (EzoicConsentCore), where ConsentOutcome, ConsentDecisionType and
// EzoicErrorCode live from native 1.24.0. This bridge uses no CMP-only type
// (EzoicCmp, CmpError, ...), so it compiles and links without the CMP module,
// which EzoicAdsSDKWithoutCMP leaves out ("Include Ezoic CMP" off).
#if canImport(EzoicAdsSDKBinary)
import EzoicAdsSDKBinary
#else
import EzoicAdsSDK
#endif

// MARK: - Callback function-pointer types (kept comma-free so the extern audit
// can count parameters by top-level commas alone).

// Public because the public @_cdecl set_callbacks functions take them as
// parameters (a public function cannot use a less-accessible type).
public typealias IdCallback = @convention(c) (Int32) -> Void
public typealias IdMessageCallback = @convention(c) (Int32, UnsafePointer<CChar>?) -> Void
public typealias IdSizeCallback = @convention(c) (Int32, Int32, Int32) -> Void
public typealias IdRewardCallback = @convention(c) (Int32, UnsafePointer<CChar>?, Int32) -> Void
public typealias IdConsentCallback = @convention(c) (Int32, Int32, Int32, UnsafePointer<CChar>?) -> Void

// MARK: - Stored callbacks (main-thread only; see threading invariant).

// Init completions carry the C#-allocated call id so concurrent Initialize calls
// settle their own completion (see IosBridge._pendingInit). success -> IdCallback,
// failure -> IdMessageCallback.
private var initSuccessCb: IdCallback?
private var initFailureCb: IdMessageCallback?

// Consent-dialog completions carry the C#-allocated call id (see IosBridge._pendingConsent).
private var consentResultCb: IdConsentCallback?

private var bannerLoadedCb: IdCallback?
/// `EzoicError.loadInProgress.code` (native 1.28.0+). See EzoicErrorCodes.cs.
private let ezoicLoadInProgressCode = 3007

private var bannerLoadFailedCb: IdMessageCallback?
private var bannerClickedCb: IdCallback?
private var bannerImpressionCb: IdCallback?
private var bannerSizeChangedCb: IdSizeCallback?

private var interstitialLoadedCb: IdCallback?
private var interstitialLoadFailedCb: IdMessageCallback?
private var interstitialShownCb: IdCallback?
private var interstitialFailedToShowCb: IdMessageCallback?
private var interstitialDismissedCb: IdCallback?
private var interstitialImpressionCb: IdCallback?
private var interstitialClickedCb: IdCallback?

private var rewardedLoadedCb: IdCallback?
private var rewardedLoadFailedCb: IdMessageCallback?
private var rewardedShownCb: IdCallback?
private var rewardedFailedToShowCb: IdMessageCallback?
private var rewardedDismissedCb: IdCallback?
private var rewardedImpressionCb: IdCallback?
private var rewardedClickedCb: IdCallback?
private var rewardedUserEarnedRewardCb: IdRewardCallback?

// MARK: - Registries (main-thread only). Each entry strongly holds both the ad
// and its delegate adapter; the SDK holds the adapter only weakly, so the entry
// is what keeps the adapter alive. Destroy removes the entry, releasing both.

/// The banner sits in `container`, a plain view this bridge owns, and the bridge
/// positions, sizes and shows/hides only the container. The banner view's own
/// `isHidden` belongs to the native SDK: it hides a banner that would cover the
/// US privacy notice card and restores it afterwards, and it un-hides a banner
/// when a load fills. Setting `isHidden` on the banner here would undo the first
/// (the banner covers the card's buttons) and let the second undo Hide().
private final class BannerEntry {
    let view: EzoicBannerView
    let container: UIView
    let adapter: BannerDelegateAdapter
    let size: String?
    let position: Int32
    var widthConstraint: NSLayoutConstraint?
    var heightConstraint: NSLayoutConstraint?
    var userHidden: Bool = false
    var collapsed: Bool = false
    init(view: EzoicBannerView, adapter: BannerDelegateAdapter, size: String?, position: Int32) {
        self.view = view
        self.container = UIView()
        self.adapter = adapter
        self.size = size
        self.position = position
    }

    /// Visible iff the game has not hidden it and it is not collapsed (height 0).
    func applyVisibility() {
        container.isHidden = userHidden || collapsed
    }
}

private final class InterstitialEntry {
    let ad: EzoicInterstitialAd
    let adapter: InterstitialDelegateAdapter
    /// Presented at least once; a later failed-to-show is a repeat show() of a spent ad.
    var shown = false
    init(ad: EzoicInterstitialAd, adapter: InterstitialDelegateAdapter) {
        self.ad = ad
        self.adapter = adapter
    }
}

private final class RewardedEntry {
    let ad: EzoicRewardedAd
    let adapter: RewardedDelegateAdapter
    /// Presented at least once; a later failed-to-show is a repeat show() of a spent ad.
    var shown = false
    init(ad: EzoicRewardedAd, adapter: RewardedDelegateAdapter) {
        self.ad = ad
        self.adapter = adapter
    }
}

private var bannerRegistry: [Int32: BannerEntry] = [:]
private var interstitialRegistry: [Int32: InterstitialEntry] = [:]
private var rewardedRegistry: [Int32: RewardedEntry] = [:]

// MARK: - Destroy-mid-load tombstones (main-thread only, same invariant as the
// registries). If C# Destroy() runs while a load is still in flight there is no
// registry entry to remove, so the id is recorded here; the load completion then
// destroys the freshly-loaded ad instead of registering it (which would leak the
// native ad and fire loadedCb for an id C# already dropped). Only ids whose load
// is in flight (the loading sets) are tombstoned, so a Destroy() after the ad was
// already released (auto-destroyed after dismissal) leaves nothing behind.

private var loadingInterstitialIds: Set<Int32> = []
private var loadingRewardedIds: Set<Int32> = []
private var destroyedPendingInterstitialIds: Set<Int32> = []
private var destroyedPendingRewardedIds: Set<Int32> = []

// MARK: - Auto-destroy (main-thread only). A full-screen ad is single-use: once it
// is dismissed, or fails to show before it was ever shown, the bridge destroys it
// and drops its entry, as the other Ezoic wrappers do, so a spent ad never stays in
// the registry. Deferred one main-queue turn so the SDK finishes the delegate call
// that triggered it first. C#'s own Destroy() then finds no entry and does nothing.

private func releaseInterstitial(_ id: Int32) {
    DispatchQueue.main.async {
        interstitialRegistry.removeValue(forKey: id)?.ad.destroy()
    }
}

private func releaseRewarded(_ id: Int32) {
    DispatchQueue.main.async {
        rewardedRegistry.removeValue(forKey: id)?.ad.destroy()
    }
}

// MARK: - Small helpers.

/// Invokes an id+message callback with a temporary C string valid only for the
/// synchronous call. See the C-string ABI note above.
private func fire(_ cb: IdMessageCallback?, _ id: Int32, _ message: String) {
    guard let cb = cb else { return }
    message.withCString { cb(id, $0) }
}

/// Forwards a consent outcome to C#. The ints match Ezoic.Ads.ConsentOutcome
/// (NotRequired=0, AlreadyDecided=1, Decided=2, Dismissed=3, AlreadyPresenting=4,
/// Failed=5) and Ezoic.Ads.ConsentDecision (None=0, AcceptAll=1, RejectAll=2, Custom=3).
private func fireConsent(_ callId: Int32, _ outcome: ConsentOutcome) {
    guard let cb = consentResultCb else { return }
    var decision: Int32 = 0
    var error: String?
    let code: Int32
    switch outcome {
    case .notRequired:
        code = 0
    case .alreadyDecided:
        code = 1
    case .decided(let type):
        code = 2
        switch type {
        case .acceptAll: decision = 1
        case .rejectAll: decision = 2
        case .custom: decision = 3
        @unknown default: decision = 0
        }
    case .dismissed:
        code = 3
    case .alreadyPresenting:
        code = 4
    case .failed(let failure):
        code = 5
        error = failure.localizedDescription
    @unknown default:
        // An outcome added by a newer native SDK: closed without a known choice.
        code = 3
    }
    if let error = error {
        error.withCString { cb(callId, code, decision, $0) }
    } else {
        cb(callId, code, decision, nil)
    }
}

/// Resolves the current key window's root view controller at call time (never
/// cached — the root VC can change across scene/window transitions).
private func currentRootViewController() -> UIViewController? {
    for scene in UIApplication.shared.connectedScenes {
        guard let windowScene = scene as? UIWindowScene else { continue }
        let window = windowScene.windows.first(where: { $0.isKeyWindow }) ?? windowScene.windows.first
        if let root = window?.rootViewController {
            return root
        }
    }
    // Fallback for hosts without an active UIWindowScene yet (UnityAppController
    // exposes its window through the app delegate).
    return UIApplication.shared.delegate?.window??.rootViewController
}

/// Resolves the point width to pin the banner container to before the first fill.
/// The container starts at height 0 (mirroring Android's WRAP_CONTENT overlay, which
/// measures 0 until a creative is added) and is resized from
/// `bannerView(_:didChangeSize:)` once the SDK reports the displayed creative size, so
/// an unfilled or not-yet-filled banner never reserves (or intercepts taps in) a blank
/// strip. Parses the stored "320x50"-style size when present; otherwise mirrors
/// EzoicBannerView's private adaptiveSize().
private func bannerSize(from size: String?) -> CGSize {
    if let size = size, !size.isEmpty {
        let parts = size.split(separator: "x")
        if parts.count == 2, let w = Int(parts[0]), let h = Int(parts[1]) {
            return CGSize(width: w, height: h)
        }
    }
    let width = UIScreen.main.bounds.width
    if width >= 728 { return CGSize(width: 728, height: 90) }
    if width >= 468 { return CGSize(width: 468, height: 60) }
    return CGSize(width: 320, height: 50)
}

/// Adds the banner's container to the current root view with safe-area position
/// constraints, an explicit width (see bannerSize) and a zero height that the
/// size-changed delegate expands on fill, and pins the banner to the container's
/// edges, if the container is not already in the view tree.
/// Idempotent; resolves the host view at call time. Position ints match
/// Ezoic.Ads.BannerPosition:
/// Top=0, Bottom=1, TopLeft=2, TopRight=3, BottomLeft=4, BottomRight=5, Center=6.
private func attachBannerIfNeeded(_ entry: BannerEntry) {
    let view = entry.container
    guard view.superview == nil else { return }
    guard let host = currentRootViewController()?.view else { return }

    let banner = entry.view
    if banner.superview !== view {
        banner.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(banner)
        NSLayoutConstraint.activate([
            banner.topAnchor.constraint(equalTo: view.topAnchor),
            banner.bottomAnchor.constraint(equalTo: view.bottomAnchor),
            banner.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            banner.trailingAnchor.constraint(equalTo: view.trailingAnchor)
        ])
    }

    view.translatesAutoresizingMaskIntoConstraints = false
    entry.applyVisibility()
    host.addSubview(view)

    let guide = host.safeAreaLayoutGuide
    let positionConstraints: [NSLayoutConstraint]
    switch entry.position {
    case 0: // Top
        positionConstraints = [view.topAnchor.constraint(equalTo: guide.topAnchor),
                               view.centerXAnchor.constraint(equalTo: guide.centerXAnchor)]
    case 2: // TopLeft
        positionConstraints = [view.topAnchor.constraint(equalTo: guide.topAnchor),
                               view.leadingAnchor.constraint(equalTo: guide.leadingAnchor)]
    case 3: // TopRight
        positionConstraints = [view.topAnchor.constraint(equalTo: guide.topAnchor),
                               view.trailingAnchor.constraint(equalTo: guide.trailingAnchor)]
    case 4: // BottomLeft
        positionConstraints = [view.bottomAnchor.constraint(equalTo: guide.bottomAnchor),
                               view.leadingAnchor.constraint(equalTo: guide.leadingAnchor)]
    case 5: // BottomRight
        positionConstraints = [view.bottomAnchor.constraint(equalTo: guide.bottomAnchor),
                               view.trailingAnchor.constraint(equalTo: guide.trailingAnchor)]
    case 6: // Center
        positionConstraints = [view.centerXAnchor.constraint(equalTo: guide.centerXAnchor),
                               view.centerYAnchor.constraint(equalTo: guide.centerYAnchor)]
    default: // Bottom (case 1) and any unknown value — matches the C# default.
        positionConstraints = [view.bottomAnchor.constraint(equalTo: guide.bottomAnchor),
                               view.centerXAnchor.constraint(equalTo: guide.centerXAnchor)]
    }

    let dimensions = bannerSize(from: entry.size)
    let widthConstraint = view.widthAnchor.constraint(equalToConstant: dimensions.width)
    // Height 0 until the SDK reports a displayed creative via didChangeSize.
    let heightConstraint = view.heightAnchor.constraint(equalToConstant: 0)
    entry.widthConstraint = widthConstraint
    entry.heightConstraint = heightConstraint
    NSLayoutConstraint.activate(positionConstraints + [widthConstraint, heightConstraint])
}

// MARK: - Delegate adapters. Each holds only the Int32 instance id; the entry in
// the registry keeps the adapter alive. Every method just forwards to the stored
// C callback with the id (and message/reward). All fire on the main thread.

private final class BannerDelegateAdapter: EzoicBannerViewDelegate {
    let id: Int32
    init(id: Int32) { self.id = id }

    func bannerViewDidLoad(_ bannerView: EzoicBannerView) {
        bannerLoadedCb?(id)
    }

    func bannerView(_ bannerView: EzoicBannerView, didFailToLoadWithError error: EzoicError) {
        // A second loadAd() while one is in flight gets .loadInProgress (3007, native
        // 1.28.0+); the running load still reports its own result, so it is not a failure
        // of the banner. Compared by code so the bridge also builds against older SDKs.
        if error.code == ezoicLoadInProgressCode { return }
        fire(bannerLoadFailedCb, id, error.localizedDescription)
    }

    func bannerViewDidRecordImpression(_ bannerView: EzoicBannerView) {
        bannerImpressionCb?(id)
    }

    func bannerViewDidRecordClick(_ bannerView: EzoicBannerView) {
        bannerClickedCb?(id)
    }

    func bannerView(_ bannerView: EzoicBannerView, didChangeSize size: CGSize) {
        if let entry = bannerRegistry[id] {
            entry.widthConstraint?.constant = size.width
            entry.heightConstraint?.constant = size.height
            // Only the container: see BannerEntry.
            entry.collapsed = size.height == 0
            entry.applyVisibility()
        }
        bannerSizeChangedCb?(id, Int32(size.width.rounded()), Int32(size.height.rounded()))
    }
}

private final class InterstitialDelegateAdapter: EzoicInterstitialAdDelegate {
    let id: Int32
    init(id: Int32) { self.id = id }

    func interstitialAdDidPresent(_ interstitialAd: EzoicInterstitialAd) {
        interstitialRegistry[id]?.shown = true
        interstitialShownCb?(id)
    }

    func interstitialAd(_ interstitialAd: EzoicInterstitialAd, didFailToPresentWithError error: EzoicError) {
        fire(interstitialFailedToShowCb, id, error.localizedDescription)
        // Never shown: spent. Shown: a repeat show(); dismissal releases it.
        if interstitialRegistry[id]?.shown == false { releaseInterstitial(id) }
    }

    func interstitialAdDidRecordImpression(_ interstitialAd: EzoicInterstitialAd) {
        interstitialImpressionCb?(id)
    }

    func interstitialAdDidRecordClick(_ interstitialAd: EzoicInterstitialAd) {
        interstitialClickedCb?(id)
    }

    func interstitialAdDidDismiss(_ interstitialAd: EzoicInterstitialAd) {
        interstitialDismissedCb?(id)
        releaseInterstitial(id)
    }
}

private final class RewardedDelegateAdapter: EzoicRewardedAdDelegate {
    let id: Int32
    init(id: Int32) { self.id = id }

    func rewardedAdDidPresent(_ rewardedAd: EzoicRewardedAd) {
        rewardedRegistry[id]?.shown = true
        rewardedShownCb?(id)
    }

    func rewardedAd(_ rewardedAd: EzoicRewardedAd, didFailToPresentWithError error: EzoicError) {
        fire(rewardedFailedToShowCb, id, error.localizedDescription)
        // Never shown: spent. Shown: a repeat show(); dismissal releases it.
        if rewardedRegistry[id]?.shown == false { releaseRewarded(id) }
    }

    func rewardedAdDidRecordImpression(_ rewardedAd: EzoicRewardedAd) {
        rewardedImpressionCb?(id)
    }

    func rewardedAdDidRecordClick(_ rewardedAd: EzoicRewardedAd) {
        rewardedClickedCb?(id)
    }

    func rewardedAd(_ rewardedAd: EzoicRewardedAd, userDidEarn reward: EzoicReward) {
        guard let cb = rewardedUserEarnedRewardCb else { return }
        reward.type.withCString { cb(id, $0, Int32(reward.amount)) }
    }

    func rewardedAdDidDismiss(_ rewardedAd: EzoicRewardedAd) {
        rewardedDismissedCb?(id)
        releaseRewarded(id)
    }
}

// MARK: - Callback registration (called once from the C# static initializer).

@_cdecl("ezoic_unity_init_set_callbacks")
public func ezoic_unity_init_set_callbacks(_ onSuccess: IdCallback?, _ onFailure: IdMessageCallback?) {
    initSuccessCb = onSuccess
    initFailureCb = onFailure
}

@_cdecl("ezoic_unity_consent_set_callbacks")
public func ezoic_unity_consent_set_callbacks(_ onResult: IdConsentCallback?) {
    consentResultCb = onResult
}

@_cdecl("ezoic_unity_banner_set_callbacks")
public func ezoic_unity_banner_set_callbacks(_ onLoaded: IdCallback?,
                                             _ onLoadFailed: IdMessageCallback?,
                                             _ onClicked: IdCallback?,
                                             _ onImpression: IdCallback?,
                                             _ onSizeChanged: IdSizeCallback?) {
    bannerLoadedCb = onLoaded
    bannerLoadFailedCb = onLoadFailed
    bannerClickedCb = onClicked
    bannerImpressionCb = onImpression
    bannerSizeChangedCb = onSizeChanged
}

@_cdecl("ezoic_unity_interstitial_set_callbacks")
public func ezoic_unity_interstitial_set_callbacks(_ onLoaded: IdCallback?,
                                                   _ onLoadFailed: IdMessageCallback?,
                                                   _ onShown: IdCallback?,
                                                   _ onFailedToShow: IdMessageCallback?,
                                                   _ onDismissed: IdCallback?,
                                                   _ onImpression: IdCallback?,
                                                   _ onClicked: IdCallback?) {
    interstitialLoadedCb = onLoaded
    interstitialLoadFailedCb = onLoadFailed
    interstitialShownCb = onShown
    interstitialFailedToShowCb = onFailedToShow
    interstitialDismissedCb = onDismissed
    interstitialImpressionCb = onImpression
    interstitialClickedCb = onClicked
}

@_cdecl("ezoic_unity_rewarded_set_callbacks")
public func ezoic_unity_rewarded_set_callbacks(_ onLoaded: IdCallback?,
                                               _ onLoadFailed: IdMessageCallback?,
                                               _ onShown: IdCallback?,
                                               _ onFailedToShow: IdMessageCallback?,
                                               _ onDismissed: IdCallback?,
                                               _ onImpression: IdCallback?,
                                               _ onClicked: IdCallback?,
                                               _ onUserEarnedReward: IdRewardCallback?) {
    rewardedLoadedCb = onLoaded
    rewardedLoadFailedCb = onLoadFailed
    rewardedShownCb = onShown
    rewardedFailedToShowCb = onFailedToShow
    rewardedDismissedCb = onDismissed
    rewardedImpressionCb = onImpression
    rewardedClickedCb = onClicked
    rewardedUserEarnedRewardCb = onUserEarnedReward
}

// MARK: - SDK lifecycle / global.

/// `appPaid` is a tri-state: -1 unset (nothing sent), 0 free, 1 paid.
@_cdecl("ezoic_unity_init")
public func ezoic_unity_init(_ callId: Int32, _ domain: UnsafePointer<CChar>?, _ cmpEnabled: Int32, _ appPaid: Int32) {
    let domainString = domain.map { String(cString: $0) } ?? ""
    let paid: Bool? = appPaid < 0 ? nil : appPaid != 0
    DispatchQueue.main.async {
        let configuration = EzoicConfiguration(domain: domainString, cmpEnabled: cmpEnabled != 0, appPaid: paid)
        EzoicAds.shared.initialize(with: configuration) { result in
            // The SDK may complete off the main thread; re-hop so the callback
            // fires under the threading invariant.
            DispatchQueue.main.async {
                switch result {
                // A repeat Initialize (e.g. after a scene reload) succeeds; the
                // native SDK keeps the configuration from the first call.
                case .success, .failure(.alreadyInitialized):
                    initSuccessCb?(callId)
                case .failure(let error):
                    fire(initFailureCb, callId, error.localizedDescription)
                }
            }
        }
    }
}

@_cdecl("ezoic_unity_track_pageview")
public func ezoic_unity_track_pageview() {
    DispatchQueue.main.async {
        EzoicAds.shared.trackPageview(completion: nil)
    }
}

@_cdecl("ezoic_unity_set_gdpr_consent")
public func ezoic_unity_set_gdpr_consent(_ applies: Int32, _ consentString: UnsafePointer<CChar>?) {
    let consent = consentString.map { String(cString: $0) }
    DispatchQueue.main.async {
        EzoicAds.shared.setGDPRConsent(applies: applies != 0, consentString: consent)
    }
}

@_cdecl("ezoic_unity_set_gpp_consent")
public func ezoic_unity_set_gpp_consent(_ gppString: UnsafePointer<CChar>?, _ sectionIds: UnsafePointer<CChar>?) {
    let gpp = gppString.map { String(cString: $0) }
    let sections = sectionIds.map { String(cString: $0) }
    DispatchQueue.main.async {
        EzoicAds.shared.setGPPConsent(gppString: gpp, sectionIds: sections)
    }
}

@_cdecl("ezoic_unity_set_app_content")
public func ezoic_unity_set_app_content(_ language: UnsafePointer<CChar>?, _ genre: UnsafePointer<CChar>?) {
    let languageString = language.map { String(cString: $0) }
    let genreString = genre.map { String(cString: $0) }
    DispatchQueue.main.async {
        EzoicAds.shared.setAppContent(language: languageString, genre: genreString)
    }
}

@_cdecl("ezoic_unity_set_content_url")
public func ezoic_unity_set_content_url(_ url: UnsafePointer<CChar>?) {
    let urlString = url.map { String(cString: $0) }
    DispatchQueue.main.async {
        EzoicAds.shared.setContentUrl(urlString)
    }
}

@_cdecl("ezoic_unity_set_subject_to_coppa")
public func ezoic_unity_set_subject_to_coppa(_ subject: Int32) {
    DispatchQueue.main.async {
        EzoicAds.shared.setSubjectToCOPPA(subject != 0)
    }
}

// MARK: - Consent (built-in TCF CMP).

private func presentConsentDialog(_ callId: Int32, reopen: Bool) {
    DispatchQueue.main.async {
        // The SDK moves the dialog to the key window's top-most view controller if
        // this one is presenting something else by the time the dialog is ready.
        guard let host = currentRootViewController() else {
            // ConsentOutcome.failed carries `Error` from native 1.22.0, so name the type.
            fireConsent(callId, .failed(EzoicError.noRootViewController))
            return
        }
        let completion: (ConsentOutcome) -> Void = { outcome in fireConsent(callId, outcome) }
        if reopen {
            EzoicAds.shared.presentConsentSettings(from: host, completion: completion)
        } else {
            EzoicAds.shared.presentConsentIfRequired(from: host, completion: completion)
        }
    }
}

@_cdecl("ezoic_unity_present_consent_if_required")
public func ezoic_unity_present_consent_if_required(_ callId: Int32) {
    presentConsentDialog(callId, reopen: false)
}

@_cdecl("ezoic_unity_present_consent_settings")
public func ezoic_unity_present_consent_settings(_ callId: Int32) {
    presentConsentDialog(callId, reopen: true)
}

@_cdecl("ezoic_unity_reset_consent")
public func ezoic_unity_reset_consent() {
    DispatchQueue.main.async {
        EzoicAds.shared.resetConsent()
    }
}

/// Synchronous tri-state read (-1 unknown, 0 false, 1 true). Touches no registry,
/// callback, or UIKit object, and the SDK guards this state with its own lock.
@_cdecl("ezoic_unity_is_consent_required")
public func ezoic_unity_is_consent_required() -> Int32 {
    guard let required = EzoicAds.shared.isConsentRequired else { return -1 }
    return required ? 1 : 0
}

/// Synchronous tri-state read (-1 unknown, 0 false, 1 true), like
/// ezoic_unity_is_consent_required.
@_cdecl("ezoic_unity_is_privacy_options_required")
public func ezoic_unity_is_privacy_options_required() -> Int32 {
    guard let required = EzoicAds.shared.isPrivacyOptionsRequired else { return -1 }
    return required ? 1 : 0
}

/// 1 when the app links the built-in Ezoic CMP (product EzoicAdsSDK), 0 when it
/// was left out (EzoicAdsSDKWithoutCMP). A constant of the linked binary; touches
/// no registry, callback, or UIKit object.
@_cdecl("ezoic_unity_is_built_in_cmp_included")
public func ezoic_unity_is_built_in_cmp_included() -> Int32 {
    return EzoicAds.isBuiltInCmpIncluded ? 1 : 0
}

/// Returns a heap-allocated (strdup) UTF-8 copy of the SDK version. The caller
/// (C#) must free it with ezoic_unity_free_string.
@_cdecl("ezoic_unity_version")
public func ezoic_unity_version() -> UnsafeMutablePointer<CChar>? {
    return strdup(EzoicAds.version)
}

@_cdecl("ezoic_unity_free_string")
public func ezoic_unity_free_string(_ pointer: UnsafeMutablePointer<CChar>?) {
    free(pointer)
}

// MARK: - Banner.

@_cdecl("ezoic_unity_banner_create")
public func ezoic_unity_banner_create(_ id: Int32,
                                      _ adUnitId: Int32,
                                      _ position: Int32,
                                      _ size: UnsafePointer<CChar>?) {
    let sizeString = size.map { String(cString: $0) }
    DispatchQueue.main.async {
        guard bannerRegistry[id] == nil else { return }
        let view = EzoicBannerView(adUnitIdentifier: Int(adUnitId))
        let adapter = BannerDelegateAdapter(id: id)
        view.delegate = adapter
        let entry = BannerEntry(view: view, adapter: adapter, size: sizeString, position: position)
        bannerRegistry[id] = entry
        attachBannerIfNeeded(entry)
    }
}

@_cdecl("ezoic_unity_banner_load")
public func ezoic_unity_banner_load(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = bannerRegistry[id] else {
            fire(bannerLoadFailedCb, id, "Ezoic Ads: banner instance is not available (never created or already destroyed).")
            return
        }
        // The key window's root VC may not have existed at create time; attach
        // now if still detached. attachBannerIfNeeded is idempotent and a no-op
        // once the view is in the hierarchy.
        attachBannerIfNeeded(entry)
        // If no root VC was available the view is still detached; loading would
        // succeed with nothing on screen. Report a non-terminal load failure and
        // keep the instance registered so a later Load() can retry once a root VC
        // exists (matches the Android OnLoadFailed-when-unattached path).
        guard entry.container.superview != nil else {
            fire(bannerLoadFailedCb, id, "Ezoic Ads: no root view controller available to attach the banner.")
            return
        }
        if let size = entry.size, !size.isEmpty {
            entry.view.loadAd(size: size)
        } else {
            entry.view.loadAd()
        }
    }
}

@_cdecl("ezoic_unity_banner_show")
public func ezoic_unity_banner_show(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = bannerRegistry[id] else { return }
        entry.userHidden = false
        // A collapsed banner stays hidden; the native SDK's own hiding (US notice card)
        // stays in force because only the container is touched.
        entry.applyVisibility()
    }
}

@_cdecl("ezoic_unity_banner_hide")
public func ezoic_unity_banner_hide(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = bannerRegistry[id] else { return }
        entry.userHidden = true
        entry.applyVisibility()
    }
}

@_cdecl("ezoic_unity_banner_set_collapse_on_no_fill")
public func ezoic_unity_banner_set_collapse_on_no_fill(_ id: Int32, _ collapse: Int32) {
    DispatchQueue.main.async {
        bannerRegistry[id]?.view.collapseOnNoFill = collapse != 0
    }
}

@_cdecl("ezoic_unity_banner_destroy")
public func ezoic_unity_banner_destroy(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = bannerRegistry.removeValue(forKey: id) else { return }
        entry.view.stopLoading()
        entry.view.destroy()
        entry.view.delegate = nil
        entry.container.removeFromSuperview()
    }
}

// MARK: - Interstitial.

@_cdecl("ezoic_unity_interstitial_load")
public func ezoic_unity_interstitial_load(_ id: Int32, _ adUnitId: Int32) {
    DispatchQueue.main.async {
        guard interstitialRegistry[id] == nil, !loadingInterstitialIds.contains(id) else {
            fire(interstitialLoadFailedCb, id, "Ezoic Ads: interstitial instance id is already in use.")
            return
        }
        loadingInterstitialIds.insert(id)
        EzoicInterstitialAd.load(adUnitIdentifier: Int(adUnitId)) { result in
            DispatchQueue.main.async {
                loadingInterstitialIds.remove(id)
                switch result {
                case .success(let ad):
                    // Destroy() ran mid-load: discard the tombstone and the ad
                    // without registering it or firing loadedCb for a dead id.
                    if destroyedPendingInterstitialIds.remove(id) != nil {
                        ad.destroy()
                        return
                    }
                    let adapter = InterstitialDelegateAdapter(id: id)
                    ad.delegate = adapter
                    interstitialRegistry[id] = InterstitialEntry(ad: ad, adapter: adapter)
                    interstitialLoadedCb?(id)
                case .failure(let error):
                    // Discard any tombstone so the set can't grow; the failure
                    // event is harmless (C# already dropped the instance).
                    destroyedPendingInterstitialIds.remove(id)
                    fire(interstitialLoadFailedCb, id, error.localizedDescription)
                }
            }
        }
    }
}

@_cdecl("ezoic_unity_interstitial_show")
public func ezoic_unity_interstitial_show(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = interstitialRegistry[id] else {
            fire(interstitialFailedToShowCb, id, "Ezoic Ads: interstitial ad is not available to present (never loaded or already destroyed).")
            return
        }
        entry.ad.show(from: nil)
    }
}

@_cdecl("ezoic_unity_interstitial_destroy")
public func ezoic_unity_interstitial_destroy(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = interstitialRegistry.removeValue(forKey: id) else {
            // No entry: if its load is in flight, tombstone the id so the
            // completion destroys the ad instead of registering it. Otherwise the
            // ad is already gone (failed load, or released after dismissal).
            if loadingInterstitialIds.contains(id) { destroyedPendingInterstitialIds.insert(id) }
            return
        }
        entry.ad.destroy()
    }
}

// MARK: - Rewarded.

@_cdecl("ezoic_unity_rewarded_load")
public func ezoic_unity_rewarded_load(_ id: Int32, _ adUnitId: Int32) {
    DispatchQueue.main.async {
        guard rewardedRegistry[id] == nil, !loadingRewardedIds.contains(id) else {
            fire(rewardedLoadFailedCb, id, "Ezoic Ads: rewarded instance id is already in use.")
            return
        }
        loadingRewardedIds.insert(id)
        EzoicRewardedAd.load(adUnitIdentifier: Int(adUnitId)) { result in
            DispatchQueue.main.async {
                loadingRewardedIds.remove(id)
                switch result {
                case .success(let ad):
                    // Destroy() ran mid-load: discard the tombstone and the ad
                    // without registering it or firing loadedCb for a dead id.
                    if destroyedPendingRewardedIds.remove(id) != nil {
                        ad.destroy()
                        return
                    }
                    let adapter = RewardedDelegateAdapter(id: id)
                    ad.delegate = adapter
                    rewardedRegistry[id] = RewardedEntry(ad: ad, adapter: adapter)
                    rewardedLoadedCb?(id)
                case .failure(let error):
                    // Discard any tombstone so the set can't grow; the failure
                    // event is harmless (C# already dropped the instance).
                    destroyedPendingRewardedIds.remove(id)
                    fire(rewardedLoadFailedCb, id, error.localizedDescription)
                }
            }
        }
    }
}

@_cdecl("ezoic_unity_rewarded_show")
public func ezoic_unity_rewarded_show(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = rewardedRegistry[id] else {
            fire(rewardedFailedToShowCb, id, "Ezoic Ads: rewarded ad is not available to present (never loaded or already destroyed).")
            return
        }
        entry.ad.show(from: nil)
    }
}

@_cdecl("ezoic_unity_rewarded_destroy")
public func ezoic_unity_rewarded_destroy(_ id: Int32) {
    DispatchQueue.main.async {
        guard let entry = rewardedRegistry.removeValue(forKey: id) else {
            // No entry: if its load is in flight, tombstone the id so the
            // completion destroys the ad instead of registering it. Otherwise the
            // ad is already gone (failed load, or released after dismissal).
            if loadingRewardedIds.contains(id) { destroyedPendingRewardedIds.insert(id) }
            return
        }
        entry.ad.destroy()
    }
}
