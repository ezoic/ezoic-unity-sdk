using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Ezoic.Ads.Android;
#elif UNITY_IOS && !UNITY_EDITOR
using Ezoic.Ads.iOS;
#endif

namespace Ezoic.Ads
{
    /// <summary>
    /// Entry point for the Ezoic Ads SDK. Initialize once with your Ezoic domain, then create
    /// banner, interstitial, or rewarded ads. All members are safe to call from the Unity main
    /// thread; the first call lazily creates the main-thread dispatcher, so make it from the
    /// main thread.
    /// </summary>
    public static class EzoicAds
    {
        internal const string UnsupportedMessage =
            "Ezoic Ads: the current platform is not supported (Android and iOS only). Calls are no-ops.";

        /// <summary>The Web Game SDK environment, or null before initialization and off WebGL.</summary>
        public static string WebEnvironment
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return WebGL.WebGLBridge.Environment;
#else
                return null;
#endif
            }
        }

        /// <summary>Signals active gameplay to the Web Game SDK. No-op on other platforms.</summary>
        public static void GameplayStart()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGL.WebGLBridge.Gameplay(true);
#endif
        }

        /// <summary>Signals paused gameplay to the Web Game SDK. No-op on other platforms.</summary>
        public static void GameplayStop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGL.WebGLBridge.Gameplay(false);
#endif
        }

        /// <summary>Checks the browser ad blocker. Reports false on other platforms or on failure.</summary>
        public static void CheckAdBlock(Action<bool> onResult)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGL.WebGLBridge.CheckAdBlock(onResult);
#else
            onResult?.Invoke(false);
#endif
        }

        private const string EmptyDomainMessage = "Ezoic Ads: domain must not be empty.";

        /// <summary>
        /// Initializes the SDK for the given Ezoic domain (e.g. "example.com") with the default
        /// <see cref="EzoicConfiguration"/> (built-in consent dialog enabled).
        /// </summary>
        /// <param name="domain">Your Ezoic-registered domain.</param>
        /// <param name="onComplete">Optional result callback: <c>(success, error)</c>. On success
        /// <c>error</c> is null; on failure <c>success</c> is false and <c>error</c> describes it.</param>
        public static void Initialize(string domain, Action<bool, string> onComplete = null)
        {
            Initialize(new EzoicConfiguration(domain), onComplete);
        }

        /// <summary>
        /// Shows the built-in consent dialog if this user must decide (GDPR applies and no valid
        /// decision is stored). In GDPR regions ad loads wait for, then fail without, a decision,
        /// so call this once per app launch right after <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>
        /// (it waits for initialization to finish). Repeat calls are harmless; call it again when
        /// a previous request ended with <see cref="ConsentOutcome.Dismissed"/> or
        /// <see cref="ConsentOutcome.Failed"/>. Does nothing outside GDPR regions, when
        /// <see cref="EzoicConfiguration.CmpEnabled"/> is false, or after <see cref="SetGDPRConsent"/>.
        /// In covered US states it reports <see cref="ConsentOutcome.NotRequired"/>: the SDK shows
        /// its US privacy notice by itself, and ads never wait for it.
        /// </summary>
        /// <param name="onComplete">Optional result callback, delivered on the Unity main thread
        /// after the dialog (if any) has closed.</param>
        public static void PresentConsentIfRequired(Action<ConsentResult> onComplete = null)
        {
            PresentConsent(false, onComplete);
        }

        /// <summary>
        /// The "Privacy settings" entry point; show it unless <see cref="IsPrivacyOptionsRequired"/>
        /// is false (null means not known yet). In a GDPR region it reopens the consent dialog with the user's stored choices
        /// so they can change or withdraw consent (TCF policy requires an always-reachable entry
        /// point). In a covered US state it opens the US privacy settings: the result is
        /// <see cref="ConsentOutcome.Decided"/> with <see cref="ConsentDecision.AcceptAll"/> when
        /// saved not opted out, <see cref="ConsentDecision.RejectAll"/> when saved opted out ("Do
        /// Not Sell"), or <see cref="ConsentOutcome.Dismissed"/> when closed without saving.
        /// Reports <see cref="ConsentOutcome.NotRequired"/> elsewhere, when
        /// <see cref="EzoicConfiguration.CmpEnabled"/> is false, when another CMP is present, or
        /// after <see cref="SetGDPRConsent"/>.
        /// </summary>
        /// <param name="onComplete">Optional result callback, delivered on the Unity main thread.</param>
        public static void PresentConsentSettings(Action<ConsentResult> onComplete = null)
        {
            PresentConsent(true, onComplete);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // EzoicError.AlreadyInitialized.code
        private const int AlreadyInitializedErrorCode = 1002;

        private static EzoicCallbackProxy _initProxy;
        private static volatile bool _initialized;

        /// <summary>Initializes the SDK with the given configuration.</summary>
        /// <param name="configuration">Your Ezoic domain and SDK options.</param>
        /// <param name="onComplete">Optional result callback: <c>(success, error)</c>. On success
        /// <c>error</c> is null; on failure <c>success</c> is false and <c>error</c> describes it.</param>
        public static void Initialize(EzoicConfiguration configuration, Action<bool, string> onComplete = null)
        {
            EzoicMainThreadDispatcher.Init();

            var domain = configuration?.Domain;
            if (string.IsNullOrEmpty(domain))
            {
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, EmptyDomainMessage));
                return;
            }

            var cmpEnabled = configuration.CmpEnabled;
            var appPaid = configuration.AppPaid;
            Action onSuccess = () =>
            {
                _initialized = true;
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(true, null));
                _initProxy = null;
            };
            var proxy = _initProxy = new EzoicCallbackProxy(
                onSuccess,
                (code, error) =>
                {
                    // A repeat Initialize (e.g. after a scene reload) succeeds; the native SDK
                    // keeps the configuration from the first call.
                    if (code == AlreadyInitializedErrorCode)
                    {
                        onSuccess();
                        return;
                    }

                    EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, error));
                    _initProxy = null;
                });

            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    using (var activity = AndroidBridge.Activity)
                    using (var application = activity.Call<AndroidJavaObject>(JniNames.Framework.getApplication))
                    using (var nativeConfiguration = BuildConfiguration(domain, cmpEnabled, appPaid))
                    {
                        AndroidBridge.Sdk.Call(JniNames.EzoicAds.initializeWithCallback, application, nativeConfiguration, proxy);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, e.Message));
                }
            });
        }

        private static AndroidJavaObject BuildConfiguration(string domain, bool cmpEnabled, bool? appPaid)
        {
            using (var builder = new AndroidJavaObject(JniNames.EzoicConfigurationBuilder.Class))
            {
                // Each fluent call returns the builder again as a new JNI reference.
                builder.Call<AndroidJavaObject>(JniNames.EzoicConfigurationBuilder.domain, domain).Dispose();
                builder.Call<AndroidJavaObject>(JniNames.EzoicConfigurationBuilder.cmpEnabled, cmpEnabled).Dispose();
                // Unset stays unset: the native default sends no app.paid.
                if (appPaid.HasValue)
                {
                    builder.Call<AndroidJavaObject>(JniNames.EzoicConfigurationBuilder.appPaid, appPaid.Value).Dispose();
                }
                return builder.Call<AndroidJavaObject>(JniNames.EzoicConfigurationBuilder.build);
            }
        }

        /// <summary>True once initialization has completed successfully.</summary>
        public static bool IsInitialized => _initialized;

        private static void PresentConsent(bool settings, Action<ConsentResult> onComplete)
        {
            EzoicMainThreadDispatcher.Init();
            var listener = new ConsentOutcomeListenerProxy(onComplete);
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    using (var activity = AndroidBridge.Activity)
                    {
                        var method = settings
                            ? JniNames.EzoicAds.presentConsentSettingsWithListener
                            : JniNames.EzoicAds.presentConsentIfRequiredWithListener;
                        AndroidBridge.Sdk.Call(method, activity, listener);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    listener.Fail(e.Message);
                }
            });
        }

        /// <summary>
        /// Deletes the decision stored by the built-in consent dialog so it is shown again (ads
        /// re-gate until the user decides). Values written by another CMP are left alone.
        /// </summary>
        public static void ResetConsent()
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    AndroidBridge.Sdk.Call(JniNames.EzoicAds.resetConsent);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>
        /// Whether GDPR applies and the built-in consent dialog is in charge (true even after the
        /// user has decided). <c>null</c> until initialization completes, or when Ezoic sent no
        /// consent information. Use it to decide whether to show a "Privacy settings" button.
        /// </summary>
        public static bool? IsConsentRequired
        {
            get
            {
                // The native getter reads volatile state, so it does not need the UI thread.
                try
                {
                    using (var required = AndroidBridge.Sdk.Call<AndroidJavaObject>(JniNames.EzoicAds.isConsentRequired))
                    {
                        return required == null ? (bool?)null : required.Call<bool>(JniNames.Framework.booleanValue);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return null;
                }
            }
        }

        /// <summary>
        /// Whether to show a "Privacy choices" entry point that calls
        /// <see cref="PresentConsentSettings"/>: true in a GDPR region or a covered US state while
        /// the built-in consent management is in charge, false otherwise. <c>null</c> while
        /// unknown (until initialization and the US-state settings have loaded, or when Ezoic sent
        /// no consent information).
        /// </summary>
        public static bool? IsPrivacyOptionsRequired
        {
            get
            {
                // The native getter reads volatile state, so it does not need the UI thread.
                try
                {
                    using (var required = AndroidBridge.Sdk.Call<AndroidJavaObject>(JniNames.EzoicAds.isPrivacyOptionsRequired))
                    {
                        return required == null ? (bool?)null : required.Call<bool>(JniNames.Framework.booleanValue);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return null;
                }
            }
        }

        /// <summary>
        /// Whether the app contains the Ezoic CMP (the built-in consent dialog). <c>true</c> by
        /// default; <c>false</c> when the build left it out with <b>Include Ezoic CMP</b> off
        /// (Project Settings → Ezoic). Without it the SDK behaves as with
        /// <see cref="EzoicConfiguration.CmpEnabled"/> <c>false</c>: no consent dialog, and
        /// <see cref="PresentConsentIfRequired"/> / <see cref="PresentConsentSettings"/> report
        /// <see cref="ConsentOutcome.NotRequired"/>. Tells "removed" apart from "disabled"; it does
        /// not need <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static bool IsBuiltInCmpIncluded
        {
            get
            {
                // A constant of the linked native library; no UI thread needed.
                try
                {
                    return AndroidBridge.Sdk.Call<bool>(JniNames.EzoicAds.isBuiltInCmpIncluded);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
        }

        /// <summary>
        /// Describes the app's content to bidders (OpenRTB <c>app.content</c>), replacing any
        /// previous value; every later ad request carries it. <paramref name="language"/> is an
        /// ISO-639-1 two-letter code (<c>"en"</c>, <c>"de"</c>); other values are dropped with a
        /// native warning. <paramref name="genre"/> is free text (e.g. <c>"Puzzle"</c>). Null or
        /// blank values are omitted; null for both clears it. Can be called before
        /// <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static void SetAppContent(string language, string genre)
        {
            EzoicMainThreadDispatcher.Init();
            // The native SDK treats blank like null; passing "" keeps JNI from having to
            // resolve setAppContent from untyped null arguments.
            var lang = language ?? string.Empty;
            var gen = genre ?? string.Empty;
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    AndroidBridge.Sdk.Call(JniNames.EzoicAds.setAppContent, lang, gen);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>
        /// Sets the content URL sent with Google Ad Manager requests: the web page that matches what
        /// the current screen shows, so ads can match the content. It stays until the next call; call
        /// it again on each screen that has its own page. Null or blank goes back to the default, your
        /// site (<c>https://&lt;domain&gt;/</c>). It must be an absolute http(s) URL of at most 512
        /// characters; anything else is dropped with a native warning. Can be called before
        /// <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static void SetContentUrl(string url)
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    // By descriptor: Unity cannot pick the overload from a null argument.
                    AndroidBridge.CallVoid(AndroidBridge.Sdk, JniNames.EzoicAds.setContentUrl,
                        JniNames.EzoicAds.setContentUrlSignature, url);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>Tracks a pageview (Ezoic session/analytics signal).</summary>
        public static void TrackPageview()
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    AndroidBridge.Sdk.Call(JniNames.EzoicAds.trackPageview);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>
        /// Sets GDPR consent manually. The SDK writes the values to <c>IABTCF_gdprApplies</c> and
        /// <c>IABTCF_TCString</c>, and while in effect the built-in consent dialog stands down (no
        /// gating, no dialog, no writes of its own). It lasts for the current app launch only:
        /// call it before <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/> on
        /// every launch, or set <see cref="EzoicConfiguration.CmpEnabled"/> to false.
        /// </summary>
        /// <param name="applies">Whether GDPR applies to this user.</param>
        /// <param name="consentString">IAB TCF consent string.</param>
        public static void SetGDPRConsent(bool applies, string consentString)
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    // By descriptor: a null consentString must reach the SDK as null (it removes
                    // IABTCF_TCString; "" would store an empty string), and Unity cannot pick the
                    // overload from a null argument.
                    AndroidBridge.CallVoid(AndroidBridge.Sdk, JniNames.EzoicAds.setGDPRConsent,
                        JniNames.EzoicAds.setGDPRConsentSignature, applies, consentString);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>
        /// Sets GPP (Global Privacy Platform) consent. The built-in CMP then leaves the
        /// <c>IABGPP_*</c> values to your app.
        /// </summary>
        /// <param name="gppString">GPP string, e.g. <c>"DBABBg~BVoAAACA.QA"</c>.</param>
        /// <param name="sectionIds">Applicable GPP section IDs, e.g. <c>"8"</c> (California);
        /// they depend on the user's state.</param>
        public static void SetGPPConsent(string gppString, string sectionIds)
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    // By descriptor, like SetGDPRConsent: null removes the IABGPP_* value, unlike "".
                    AndroidBridge.CallVoid(AndroidBridge.Sdk, JniNames.EzoicAds.setGPPConsent,
                        JniNames.EzoicAds.setGPPConsentSignature, gppString, sectionIds);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>Flags whether the user is subject to COPPA (child-directed treatment).</summary>
        public static void SetSubjectToCOPPA(bool subject)
        {
            EzoicMainThreadDispatcher.Init();
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    AndroidBridge.Sdk.Call(JniNames.EzoicAds.setSubjectToCOPPA, subject);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        private static string _version;

        /// <summary>Native Ezoic Ads SDK version. Empty string on unsupported platforms.</summary>
        public static string Version
        {
            get
            {
                // A static final String constant of the linked library: read it once. Reading it
                // via JNI is thread-safe from any attached thread (no View or lifecycle work), so
                // it does not need the UI thread.
                if (_version != null)
                {
                    return _version;
                }

                try
                {
                    using (var sdkClass = new AndroidJavaClass(JniNames.EzoicAds.Class))
                    {
                        return _version = sdkClass.GetStatic<string>(JniNames.EzoicAds.VERSION) ?? string.Empty;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return string.Empty;
                }
            }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        private static volatile bool _initialized;

        /// <summary>Initializes the SDK with the given configuration.</summary>
        /// <param name="configuration">Your Ezoic domain and SDK options.</param>
        /// <param name="onComplete">Optional result callback: <c>(success, error)</c>. On success
        /// <c>error</c> is null; on failure <c>success</c> is false and <c>error</c> describes it.</param>
        public static void Initialize(EzoicConfiguration configuration, Action<bool, string> onComplete = null)
        {
            EzoicMainThreadDispatcher.Init();

            var domain = configuration?.Domain;
            if (string.IsNullOrEmpty(domain))
            {
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, EmptyDomainMessage));
                return;
            }

            try
            {
                // IosBridge delivers both completions on the Unity main thread (its trampolines
                // enqueue to EzoicMainThreadDispatcher), so we update state and invoke onComplete
                // directly from these lambdas.
                IosBridge.Initialize(
                    domain,
                    configuration.CmpEnabled,
                    configuration.AppPaid,
                    () =>
                    {
                        _initialized = true;
                        onComplete?.Invoke(true, null);
                    },
                    error => onComplete?.Invoke(false, error));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, e.Message));
            }
        }

        /// <summary>True once initialization has completed successfully.</summary>
        public static bool IsInitialized => _initialized;

        private static void PresentConsent(bool settings, Action<ConsentResult> onComplete)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.PresentConsent(settings, onComplete);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EzoicMainThreadDispatcher.Enqueue(() =>
                    onComplete?.Invoke(new ConsentResult(ConsentOutcome.Failed, ConsentDecision.None, e.Message)));
            }
        }

        /// <summary>
        /// Deletes the decision stored by the built-in consent dialog so it is shown again (ads
        /// re-gate until the user decides). Values written by another CMP are left alone.
        /// </summary>
        public static void ResetConsent()
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.ResetConsent();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// Whether GDPR applies and the built-in consent dialog is in charge (true even after the
        /// user has decided). <c>null</c> until initialization completes, or when Ezoic sent no
        /// consent information. Use it to decide whether to show a "Privacy settings" button.
        /// </summary>
        public static bool? IsConsentRequired
        {
            get
            {
                try
                {
                    return IosBridge.IsConsentRequired();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return null;
                }
            }
        }

        /// <summary>
        /// Whether to show a "Privacy choices" entry point that calls
        /// <see cref="PresentConsentSettings"/>: true in a GDPR region or a covered US state while
        /// the built-in consent management is in charge, false otherwise. <c>null</c> while
        /// unknown (until initialization and the US-state settings have loaded, or when Ezoic sent
        /// no consent information).
        /// </summary>
        public static bool? IsPrivacyOptionsRequired
        {
            get
            {
                try
                {
                    return IosBridge.IsPrivacyOptionsRequired();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return null;
                }
            }
        }

        /// <summary>
        /// Whether the app contains the Ezoic CMP (the built-in consent dialog). <c>true</c> by
        /// default; <c>false</c> when the build left it out with <b>Include Ezoic CMP</b> off
        /// (Project Settings → Ezoic). Without it the SDK behaves as with
        /// <see cref="EzoicConfiguration.CmpEnabled"/> <c>false</c>: no consent dialog, and
        /// <see cref="PresentConsentIfRequired"/> / <see cref="PresentConsentSettings"/> report
        /// <see cref="ConsentOutcome.NotRequired"/>. Tells "removed" apart from "disabled"; it does
        /// not need <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static bool IsBuiltInCmpIncluded
        {
            get
            {
                try
                {
                    return IosBridge.IsBuiltInCmpIncluded();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
        }

        /// <summary>
        /// Describes the app's content to bidders (OpenRTB <c>app.content</c>), replacing any
        /// previous value; every later ad request carries it. <paramref name="language"/> is an
        /// ISO-639-1 two-letter code (<c>"en"</c>, <c>"de"</c>); other values are dropped with a
        /// native warning. <paramref name="genre"/> is free text (e.g. <c>"Puzzle"</c>). Null or
        /// blank values are omitted; null for both clears it. Can be called before
        /// <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static void SetAppContent(string language, string genre)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.SetAppContent(language, genre);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// Sets the content URL sent with Google Ad Manager requests: the web page that matches what
        /// the current screen shows, so ads can match the content. It stays until the next call; call
        /// it again on each screen that has its own page. Null or blank goes back to the default, your
        /// site (<c>https://&lt;domain&gt;/</c>). It must be an absolute http(s) URL of at most 512
        /// characters; anything else is dropped with a native warning. Can be called before
        /// <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/>.
        /// </summary>
        public static void SetContentUrl(string url)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.SetContentUrl(url);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Tracks a pageview (Ezoic session/analytics signal).</summary>
        public static void TrackPageview()
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.TrackPageview();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// Sets GDPR consent manually. The SDK writes the values to <c>IABTCF_gdprApplies</c> and
        /// <c>IABTCF_TCString</c>, and while in effect the built-in consent dialog stands down (no
        /// gating, no dialog, no writes of its own). It lasts for the current app launch only:
        /// call it before <see cref="Initialize(EzoicConfiguration, Action{bool, string})"/> on
        /// every launch, or set <see cref="EzoicConfiguration.CmpEnabled"/> to false.
        /// </summary>
        /// <param name="applies">Whether GDPR applies to this user.</param>
        /// <param name="consentString">IAB TCF consent string.</param>
        public static void SetGDPRConsent(bool applies, string consentString)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.SetGDPRConsent(applies, consentString);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// Sets GPP (Global Privacy Platform) consent. The built-in CMP then leaves the
        /// <c>IABGPP_*</c> values to your app.
        /// </summary>
        /// <param name="gppString">GPP string, e.g. <c>"DBABBg~BVoAAACA.QA"</c>.</param>
        /// <param name="sectionIds">Applicable GPP section IDs, e.g. <c>"8"</c> (California);
        /// they depend on the user's state.</param>
        public static void SetGPPConsent(string gppString, string sectionIds)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.SetGPPConsent(gppString, sectionIds);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Flags whether the user is subject to COPPA (child-directed treatment).</summary>
        public static void SetSubjectToCOPPA(bool subject)
        {
            EzoicMainThreadDispatcher.Init();
            try
            {
                IosBridge.SetSubjectToCOPPA(subject);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Native Ezoic Ads SDK version. Empty string on unsupported platforms.</summary>
        public static string Version
        {
            get
            {
                try
                {
                    return IosBridge.GetVersion();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return string.Empty;
                }
            }
        }
#elif UNITY_WEBGL && !UNITY_EDITOR
        private static bool _initialized;
        private static bool _webWarning;
        public static bool IsInitialized => _initialized;
        public static bool? IsConsentRequired => null;
        public static bool? IsPrivacyOptionsRequired => null;
        public static bool IsBuiltInCmpIncluded => false;
        public static string Version => string.Empty;

        public static void Initialize(EzoicConfiguration configuration, Action<bool, string> onComplete = null)
        {
            EzoicMainThreadDispatcher.Init();
            if (string.IsNullOrEmpty(configuration?.Domain))
            {
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, EmptyDomainMessage));
                return;
            }
            if (string.IsNullOrEmpty(configuration.WebSdkUrl) || configuration.WebBreakCooldownSeconds < 0)
            {
                EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, "Invalid WebGL configuration"));
                return;
            }
            var testMode = configuration.WebTestMode;
            WebGL.WebGLBridge.Initialize(configuration, result =>
            {
                var success = result.IsValidInitialization(testMode);
                if (success) _initialized = true;
                onComplete?.Invoke(success, success ? null : result.FailureCode ?? "internal");
            });
        }

        private static void WarnWebOnce()
        {
            if (_webWarning) return;
            _webWarning = true;
            Debug.Log("Ezoic WebGL: privacy and content settings belong to the host page.");
        }
        private static void PresentConsent(bool settings, Action<ConsentResult> onComplete)
        {
            EzoicMainThreadDispatcher.Init();
            WarnWebOnce();
            EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(
                new ConsentResult(ConsentOutcome.NotRequired, ConsentDecision.None, null)));
        }
        public static void ResetConsent() => WarnWebOnce();
        public static void SetAppContent(string language, string genre) => WarnWebOnce();
        public static void SetContentUrl(string url) => WarnWebOnce();
        public static void TrackPageview() => WarnWebOnce();
        public static void SetGDPRConsent(bool applies, string consentString) => WarnWebOnce();
        public static void SetGPPConsent(string gppString, string sectionIds) => WarnWebOnce();
        public static void SetSubjectToCOPPA(bool subject) => WarnWebOnce();
#else
        private static bool _warned;

        private static void WarnOnce()
        {
            if (_warned)
            {
                return;
            }

            _warned = true;
            Debug.LogWarning(UnsupportedMessage);
        }

        /// <summary>Fails <paramref name="onComplete"/> asynchronously on unsupported platforms.</summary>
        public static void Initialize(EzoicConfiguration configuration, Action<bool, string> onComplete = null)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
            EzoicMainThreadDispatcher.Enqueue(() => onComplete?.Invoke(false, UnsupportedMessage));
        }

        /// <summary>Always false on unsupported platforms.</summary>
        public static bool IsInitialized => false;

        private static void PresentConsent(bool settings, Action<ConsentResult> onComplete)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
            EzoicMainThreadDispatcher.Enqueue(() =>
                onComplete?.Invoke(new ConsentResult(ConsentOutcome.Failed, ConsentDecision.None, UnsupportedMessage)));
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void ResetConsent()
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>Always null on unsupported platforms.</summary>
        public static bool? IsConsentRequired => null;

        /// <summary>Always null on unsupported platforms.</summary>
        public static bool? IsPrivacyOptionsRequired => null;

        /// <summary>Always false on unsupported platforms (no native SDK).</summary>
        public static bool IsBuiltInCmpIncluded => false;

        /// <summary>No-op on unsupported platforms.</summary>
        public static void SetAppContent(string language, string genre)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void SetContentUrl(string url)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void TrackPageview()
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void SetGDPRConsent(bool applies, string consentString)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void SetGPPConsent(string gppString, string sectionIds)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public static void SetSubjectToCOPPA(bool subject)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
        }

        /// <summary>Empty string on unsupported platforms.</summary>
        public static string Version => string.Empty;
#endif
    }
}
