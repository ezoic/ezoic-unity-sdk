namespace Ezoic.Ads.Android
{
    /// <summary>
    /// Every JNI class name and method/field name used by the Android bridge, in one place.
    /// The <c>tools~/audit-jni.py</c> script parses this file and verifies (via <c>javap</c>
    /// against the published AARs: <c>ezoic-ads-sdk</c> and, for the
    /// <c>com.ezoic.ads.sdk.privacy.cmp</c> consent types, <c>ezoic-consent-core</c>) that each
    /// Ezoic SDK class and member listed here actually exists. Nothing here may come from
    /// <c>ezoic-cmp-sdk</c>: with "Include Ezoic CMP" off the app doesn't have it (CI audits
    /// this file without that AAR). There must be no inline JNI-name string literals anywhere else in the bridge.
    ///
    /// Audit convention: each nested class whose <c>Class</c> constant starts with
    /// <c>com.ezoic</c> is audited; every other string constant in that nested class is treated
    /// as a member name that must exist on that class, except a constant named
    /// <c>&lt;member&gt;Signature</c>: its value is the JNI descriptor of <c>&lt;member&gt;</c>,
    /// checked against <c>javap -s</c>. The <see cref="Framework"/> and <see cref="Signatures"/>
    /// groups (Unity and Android platform names) have no <c>Class</c> constant and are
    /// intentionally not audited against the Ezoic AAR.
    /// </summary>
    internal static class JniNames
    {
        internal static class EzoicAds
        {
            internal const string Class = "com.ezoic.ads.sdk.core.EzoicAds";
            internal const string getInstance = "getInstance";
            internal const string initializeWithCallback = "initializeWithCallback";
            internal const string trackPageview = "trackPageview";
            internal const string setGDPRConsent = "setGDPRConsent";
            internal const string setGDPRConsentSignature = "(ZLjava/lang/String;)V";
            internal const string setGPPConsent = "setGPPConsent";
            internal const string setGPPConsentSignature = "(Ljava/lang/String;Ljava/lang/String;)V";
            internal const string setSubjectToCOPPA = "setSubjectToCOPPA";
            internal const string presentConsentIfRequiredWithListener = "presentConsentIfRequiredWithListener";
            internal const string presentConsentSettingsWithListener = "presentConsentSettingsWithListener";
            internal const string resetConsent = "resetConsent";
            internal const string isConsentRequired = "isConsentRequired";
            internal const string isPrivacyOptionsRequired = "isPrivacyOptionsRequired";
            internal const string isBuiltInCmpIncluded = "isBuiltInCmpIncluded";
            internal const string setAppContent = "setAppContent";
            internal const string setContentUrl = "setContentUrl";
            internal const string setContentUrlSignature = "(Ljava/lang/String;)V";
            internal const string VERSION = "VERSION";
        }

        internal static class EzoicConfigurationBuilder
        {
            internal const string Class = "com.ezoic.ads.sdk.core.EzoicConfiguration$Builder";
            internal const string domain = "domain";
            internal const string cmpEnabled = "cmpEnabled";
            internal const string appPaid = "appPaid";
            internal const string build = "build";
        }

        internal static class EzoicCallback
        {
            internal const string Class = "com.ezoic.ads.sdk.core.EzoicCallback";
            internal const string onSuccess = "onSuccess";
            internal const string onError = "onError";
        }

        internal static class EzoicError
        {
            internal const string Class = "com.ezoic.ads.sdk.core.EzoicError";
            internal const string getMessage = "getMessage";
            internal const string getCode = "getCode";
        }

        internal static class ConsentOutcomeListener
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcomeListener";
            internal const string onOutcome = "onOutcome";
        }

        // ConsentOutcome subclasses, matched against the delivered outcome's Class.getName().
        internal static class ConsentOutcomeNotRequired
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$NotRequired";
        }

        internal static class ConsentOutcomeAlreadyDecided
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$AlreadyDecided";
        }

        internal static class ConsentOutcomeDecided
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$Decided";
            internal const string getDecision = "getDecision";
        }

        internal static class ConsentOutcomeDismissed
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$Dismissed";
        }

        internal static class ConsentOutcomeAlreadyPresenting
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$AlreadyPresenting";
        }

        internal static class ConsentOutcomeFailed
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentOutcome$Failed";
            internal const string getError = "getError";
        }

        internal static class ConsentDecisionType
        {
            internal const string Class = "com.ezoic.ads.sdk.privacy.cmp.ConsentDecisionType";
            internal const string ACCEPT_ALL = "ACCEPT_ALL";
            internal const string REJECT_ALL = "REJECT_ALL";
            internal const string CUSTOM = "CUSTOM";
        }

        internal static class EzoicBannerView
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicBannerView";
            internal const string setListener = "setListener";
            internal const string setListenerSignature = "(Lcom/ezoic/ads/sdk/adunits/EzoicBannerViewListener;)V";
            internal const string setCollapseOnNoFill = "setCollapseOnNoFill";
            internal const string setLazyLoadEnabled = "setLazyLoadEnabled";
            internal const string setAutomaticSizesEnabled = "setAutomaticSizesEnabled";
            internal const string loadAd = "loadAd";
            internal const string stopLoading = "stopLoading";
            internal const string destroy = "destroy";
        }

        internal static class EzoicBannerViewListener
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicBannerViewListener";
            internal const string onBannerLoaded = "onBannerLoaded";
            internal const string onBannerLoadFailed = "onBannerLoadFailed";
            internal const string onBannerImpression = "onBannerImpression";
            internal const string onBannerClicked = "onBannerClicked";
            internal const string onBannerOpened = "onBannerOpened";
            internal const string onBannerClosed = "onBannerClosed";
            internal const string onBannerSizeChanged = "onBannerSizeChanged";
        }

        internal static class EzoicInterstitialAd
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicInterstitialAd";
            internal const string load = "load";
            internal const string show = "show";
            internal const string destroy = "destroy";
            internal const string isLoaded = "isLoaded";
            internal const string setListener = "setListener";
            internal const string setListenerSignature = "(Lcom/ezoic/ads/sdk/adunits/EzoicInterstitialAdListener;)V";
        }

        internal static class EzoicInterstitialAdLoadListener
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicInterstitialAdLoadListener";
            internal const string onInterstitialAdLoaded = "onInterstitialAdLoaded";
            internal const string onInterstitialAdFailedToLoad = "onInterstitialAdFailedToLoad";
        }

        internal static class EzoicInterstitialAdListener
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicInterstitialAdListener";
            internal const string onInterstitialAdShown = "onInterstitialAdShown";
            internal const string onInterstitialAdFailedToShow = "onInterstitialAdFailedToShow";
            internal const string onInterstitialAdImpression = "onInterstitialAdImpression";
            internal const string onInterstitialAdClicked = "onInterstitialAdClicked";
            internal const string onInterstitialAdDismissed = "onInterstitialAdDismissed";
        }

        internal static class EzoicRewardedAd
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicRewardedAd";
            internal const string load = "load";
            internal const string show = "show";
            internal const string destroy = "destroy";
            internal const string isLoaded = "isLoaded";
            internal const string setListener = "setListener";
            internal const string setListenerSignature = "(Lcom/ezoic/ads/sdk/adunits/EzoicRewardedAdListener;)V";
        }

        internal static class EzoicRewardedAdLoadListener
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicRewardedAdLoadListener";
            internal const string onRewardedAdLoaded = "onRewardedAdLoaded";
            internal const string onRewardedAdFailedToLoad = "onRewardedAdFailedToLoad";
        }

        internal static class EzoicRewardedAdListener
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicRewardedAdListener";
            internal const string onRewardedAdShown = "onRewardedAdShown";
            internal const string onRewardedAdFailedToShow = "onRewardedAdFailedToShow";
            internal const string onRewardedAdImpression = "onRewardedAdImpression";
            internal const string onRewardedAdClicked = "onRewardedAdClicked";
            internal const string onUserEarnedReward = "onUserEarnedReward";
            internal const string onRewardedAdDismissed = "onRewardedAdDismissed";
        }

        internal static class EzoicReward
        {
            internal const string Class = "com.ezoic.ads.sdk.adunits.EzoicReward";
            internal const string getType = "getType";
            internal const string getAmount = "getAmount";
        }

        /// <summary>
        /// Unity and Android platform JNI names. Not audited against the Ezoic AAR (these are
        /// guaranteed by the Unity player and the Android platform, not the Ezoic SDK).
        /// </summary>
        internal static class Framework
        {
            internal const string UnityPlayer = "com.unity3d.player.UnityPlayer";
            internal const string currentActivity = "currentActivity";
            internal const string getApplication = "getApplication";
            internal const string runOnUiThread = "runOnUiThread";
            internal const string addContentView = "addContentView";
            internal const string setVisibility = "setVisibility";
            internal const string getParent = "getParent";
            internal const string removeView = "removeView";
            internal const string getClass = "getClass";
            internal const string getName = "getName";
            internal const string getSimpleName = "getSimpleName";
            internal const string name = "name";
            internal const string booleanValue = "booleanValue";
            internal const string FrameLayout = "android.widget.FrameLayout";
            internal const string FrameLayoutLayoutParams = "android.widget.FrameLayout$LayoutParams";
            internal const string addView = "addView";
            internal const string getLayoutParams = "getLayoutParams";
            internal const string setLayoutParams = "setLayoutParams";
            internal const string setMargins = "setMargins";
            internal const string setOnApplyWindowInsetsListener = "setOnApplyWindowInsetsListener";
            internal const string requestApplyInsets = "requestApplyInsets";
            internal const string OnApplyWindowInsetsListener = "android.view.View$OnApplyWindowInsetsListener";
            internal const string getInsets = "getInsets";
            internal const string getSystemWindowInsetLeft = "getSystemWindowInsetLeft";
            internal const string getSystemWindowInsetTop = "getSystemWindowInsetTop";
            internal const string getSystemWindowInsetRight = "getSystemWindowInsetRight";
            internal const string getSystemWindowInsetBottom = "getSystemWindowInsetBottom";
            internal const string getDisplayCutout = "getDisplayCutout";
            internal const string getSafeInsetLeft = "getSafeInsetLeft";
            internal const string getSafeInsetTop = "getSafeInsetTop";
            internal const string getSafeInsetRight = "getSafeInsetRight";
            internal const string getSafeInsetBottom = "getSafeInsetBottom";
            internal const string WindowInsetsType = "android.view.WindowInsets$Type";
            internal const string systemBars = "systemBars";
            internal const string displayCutout = "displayCutout";
            internal const string left = "left";
            internal const string top = "top";
            internal const string right = "right";
            internal const string bottom = "bottom";
            internal const string BuildVersion = "android.os.Build$VERSION";
            internal const string SDK_INT = "SDK_INT";
            internal const string toString = "toString";
        }

        /// <summary>
        /// Exact JNI method descriptors for the calls made through
        /// <c>AndroidBridge.CallVoid</c> (a <c>null</c> argument has no runtime type, so the
        /// method is looked up by descriptor instead). Not audited by name (no <c>Class</c>
        /// constant); <c>tools~/audit-jni.py</c> checks every <c>…Signature</c> constant in the
        /// audited groups above against <c>javap -s</c> instead, so the descriptors live next to
        /// their classes there. This group holds only platform descriptors.
        /// </summary>
        internal static class Signatures
        {
            internal const string toString = "()Ljava/lang/String;";
            internal const string setOnApplyWindowInsetsListener = "(Landroid/view/View$OnApplyWindowInsetsListener;)V";
        }
    }
}
