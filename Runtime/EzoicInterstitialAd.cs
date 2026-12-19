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
    /// A full-screen interstitial ad. Call the static <see cref="Load"/> to fetch one; the
    /// <c>onLoaded</c> callback delivers a ready instance you can <see cref="Show"/>. Subscribe to
    /// the presentation events before showing. All methods are no-ops after <see cref="Destroy"/>,
    /// which runs by itself once the ad is dismissed (or fails to show before it was shown).
    /// </summary>
    public sealed class EzoicInterstitialAd
    {
        /// <summary>Raised when the ad begins presenting.</summary>
        public event Action OnShown;

        /// <summary>Raised when presentation fails; the argument is an error message.</summary>
        public event Action<string> OnFailedToShow;

        /// <summary>Raised when the ad is dismissed and control returns to the game.</summary>
        public event Action OnDismissed;

        /// <summary>Raised when the ad records an impression.</summary>
        public event Action OnImpression;

        /// <summary>Raised when the ad is clicked.</summary>
        public event Action OnClicked;

        /// <summary>Browser break position: midgame (default) or preroll. Ignored on mobile.</summary>
        public string WebBreakPosition { get; set; } = "midgame";

        /// <summary>Browser ad format: auto (default), display, or video. Ignored on mobile.</summary>
        public string WebBreakFormat { get; set; } = "auto";

        internal void RaiseShown() => OnShown?.Invoke();

        internal void RaiseFailedToShow(string error) => OnFailedToShow?.Invoke(error);

        internal void RaiseDismissed() => OnDismissed?.Invoke();

        internal void RaiseImpression() => OnImpression?.Invoke();

        internal void RaiseClicked() => OnClicked?.Invoke();

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _ad;
        private InterstitialAdListenerProxy _proxy;
        private volatile bool _destroyed;
        private volatile bool _shown;

        // Presentation events from the listener proxy, on the Unity main thread. The ad is
        // single-use: after OnDismissed, or OnFailedToShow before it was ever shown, it is
        // destroyed here (after the event), as the other Ezoic wrappers do. A failure after it
        // was shown is a repeat Show(); its dismissal releases it.
        internal void HandleShown()
        {
            _shown = true;
            RaiseShown();
        }

        internal void HandleFailedToShow(string error)
        {
            try
            {
                RaiseFailedToShow(error);
            }
            finally
            {
                if (!_shown)
                {
                    Destroy();
                }
            }
        }

        internal void HandleDismissed()
        {
            try
            {
                RaiseDismissed();
            }
            finally
            {
                Destroy();
            }
        }

        internal EzoicInterstitialAd(AndroidJavaObject ad)
        {
            _ad = ad;
            _proxy = new InterstitialAdListenerProxy(this);
            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed || _ad == null)
                {
                    return;
                }

                try
                {
                    _ad.Call(JniNames.EzoicInterstitialAd.setListener, _proxy);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>Loads an interstitial ad for <paramref name="adUnitId"/>.</summary>
        /// <param name="adUnitId">Ezoic ad unit identifier.</param>
        /// <param name="onLoaded">Invoked with a ready ad instance on success.</param>
        /// <param name="onFailed">Invoked with an error message on failure.</param>
        public static void Load(int adUnitId, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)
        {
            EzoicMainThreadDispatcher.Init();
            var listener = new InterstitialLoadListenerProxy(onLoaded, onFailed);
            AndroidBridge.RunOnUiThread(() =>
            {
                try
                {
                    using (var adClass = new AndroidJavaClass(JniNames.EzoicInterstitialAd.Class))
                    using (var activity = AndroidBridge.Activity)
                    {
                        adClass.CallStatic(JniNames.EzoicInterstitialAd.load, activity, adUnitId, listener);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EzoicMainThreadDispatcher.Enqueue(() => onFailed?.Invoke(e.Message));
                }
            });
        }

        /// <summary>True while the ad is loaded and ready to show.</summary>
        public bool IsLoaded
        {
            get
            {
                // Calling a plain boolean JNI getter is thread-safe from any attached thread (no
                // View or lifecycle work), so it does not need the UI thread.
                if (_destroyed || _ad == null)
                {
                    return false;
                }

                try
                {
                    return _ad.Call<bool>(JniNames.EzoicInterstitialAd.isLoaded);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
        }

        /// <summary>Presents the ad. No-op after <see cref="Destroy"/>.</summary>
        public void Show()
        {
            if (_destroyed)
            {
                return;
            }

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed || _ad == null)
                {
                    return;
                }

                try
                {
                    using (var activity = AndroidBridge.Activity)
                    {
                        _ad.Call(JniNames.EzoicInterstitialAd.show, activity);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EzoicMainThreadDispatcher.Enqueue(() => HandleFailedToShow(e.Message));
                }
            });
        }

        /// <summary>
        /// Destroys the ad and releases native resources. Called for you after
        /// <see cref="OnDismissed"/> (or <see cref="OnFailedToShow"/> before the ad was shown);
        /// call it yourself for an ad you never show. Repeat calls do nothing.
        /// </summary>
        public void Destroy()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_ad == null)
                {
                    return;
                }

                // Drop the listener first, so no late callback reaches this destroyed wrapper and
                // Java releases the proxy. By descriptor: Unity cannot resolve setListener(null).
                try
                {
                    AndroidBridge.CallVoid(_ad, JniNames.EzoicInterstitialAd.setListener,
                        JniNames.EzoicInterstitialAd.setListenerSignature, null);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }

                try { _ad.Call(JniNames.EzoicInterstitialAd.destroy); } catch (Exception e) { Debug.LogException(e); }

                _ad.Dispose();
                _ad = null;
                _proxy = null;
            });
        }
#elif UNITY_IOS && !UNITY_EDITOR
        private readonly int _id;
        private Action<EzoicInterstitialAd> _onLoaded;
        private Action<string> _onFailed;
        private volatile bool _loaded;
        private volatile bool _destroyed;
        private volatile bool _shown;

        private EzoicInterstitialAd(int id, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)
        {
            _id = id;
            _onLoaded = onLoaded;
            _onFailed = onFailed;
        }

        /// <summary>Loads an interstitial ad for <paramref name="adUnitId"/>.</summary>
        /// <param name="adUnitId">Ezoic ad unit identifier.</param>
        /// <param name="onLoaded">Invoked with a ready ad instance on success.</param>
        /// <param name="onFailed">Invoked with an error message on failure.</param>
        public static void Load(int adUnitId, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)
        {
            EzoicMainThreadDispatcher.Init();
            var id = IosBridge.NextId();
            var ad = new EzoicInterstitialAd(id, onLoaded, onFailed);
            // Register before the native load so the load callbacks resolve the instance.
            // Removed again on terminal load failure (HandleLoadFailed) or Destroy.
            IosBridge.RegisterInterstitial(id, ad);
            try
            {
                IosBridge.InterstitialLoad(id, adUnitId);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                IosBridge.UnregisterInterstitial(id);
                EzoicMainThreadDispatcher.Enqueue(() => onFailed?.Invoke(e.Message));
            }
        }

        // Native -> managed delivery, invoked on the Unity main thread by IosBridge.
        internal void HandleLoaded()
        {
            _loaded = true;
            var cb = _onLoaded;
            _onLoaded = null;
            _onFailed = null;
            cb?.Invoke(this);
        }

        internal void HandleLoadFailed(string error)
        {
            _loaded = false;
            _destroyed = true; // terminal: native stored no ad for this id
            var cb = _onFailed;
            _onLoaded = null;
            _onFailed = null;
            IosBridge.UnregisterInterstitial(_id);
            cb?.Invoke(error);
        }

        internal void HandleShown()
        {
            _loaded = false; // presented -> consumed
            _shown = true;
            RaiseShown();
        }

        // The ad is single-use: after OnDismissed, or OnFailedToShow before it was ever shown,
        // it is destroyed (after the event), as the other Ezoic wrappers do; the Swift bridge
        // releases its native ad at the same point. A failure after it was shown is a repeat
        // Show(); its dismissal releases it.
        internal void HandleFailedToShow(string error)
        {
            _loaded = false;
            try
            {
                RaiseFailedToShow(error);
            }
            finally
            {
                if (!_shown)
                {
                    Destroy();
                }
            }
        }

        internal void HandleDismissed()
        {
            _loaded = false;
            try
            {
                RaiseDismissed();
            }
            finally
            {
                Destroy();
            }
        }

        internal void HandleImpression() => RaiseImpression();
        internal void HandleClicked() => RaiseClicked();

        /// <summary>True while the ad is loaded and ready to show.</summary>
        public bool IsLoaded => _loaded && !_destroyed;

        /// <summary>Presents the ad. No-op after <see cref="Destroy"/>; fires OnFailedToShow if never loaded.</summary>
        public void Show()
        {
            if (_destroyed)
            {
                return;
            }

            try
            {
                IosBridge.InterstitialShow(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EzoicMainThreadDispatcher.Enqueue(() => HandleFailedToShow(e.Message));
            }
        }

        /// <summary>
        /// Destroys the ad and releases native resources. Called for you after
        /// <see cref="OnDismissed"/> (or <see cref="OnFailedToShow"/> before the ad was shown);
        /// call it yourself for an ad you never show. Repeat calls do nothing.
        /// </summary>
        public void Destroy()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;
            _loaded = false;
            IosBridge.UnregisterInterstitial(_id);
            try
            {
                IosBridge.InterstitialDestroy(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
#elif UNITY_WEBGL && !UNITY_EDITOR
        private bool _destroyed;
        private bool _loaded = true;
        private bool _showing;
        private int _request;
        internal EzoicInterstitialAd() { }

        public static void Load(int adUnitId, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)
        {
            EzoicMainThreadDispatcher.Init();
            EzoicMainThreadDispatcher.Enqueue(() =>
            {
                if (EzoicAds.IsInitialized) onLoaded?.Invoke(new EzoicInterstitialAd());
                else onFailed?.Invoke("not initialized");
            });
        }

        public bool IsLoaded => _loaded && !_destroyed;
        public void Show()
        {
            if (_destroyed) return;
            if (_showing) { RaiseFailedToShow("busy"); return; }
            if (!_loaded) { RaiseFailedToShow("not loaded"); return; }
            _loaded = false;
            _showing = true;
            _request = WebGL.WebGLBridge.Commercial(WebBreakPosition ?? "midgame", WebBreakFormat ?? "auto",
                () => { if (!_destroyed) RaiseShown(); },
                result =>
                {
                    _showing = false;
                    if (_destroyed) return;
                    try
                    {
                        if (!result.success) RaiseFailedToShow(result.FailureCode);
                        else
                        {
                            RaiseDismissed();
                        }
                    }
                    finally { Destroy(); }
                });
        }

        public void Destroy()
        {
            if (_destroyed) return;
            _destroyed = true;
            _loaded = false;
            WebGL.WebGLBridge.Cancel(_request);
        }
#else
        private static bool _warned;

        private static void WarnOnce()
        {
            if (_warned)
            {
                return;
            }

            _warned = true;
            Debug.LogWarning(EzoicAds.UnsupportedMessage);
        }

        internal EzoicInterstitialAd()
        {
        }

        /// <inheritdoc cref="Load(int, Action{EzoicInterstitialAd}, Action{string})"/>
        public static void Load(int adUnitId, Action<EzoicInterstitialAd> onLoaded, Action<string> onFailed)
        {
            EzoicMainThreadDispatcher.Init();
            WarnOnce();
            EzoicMainThreadDispatcher.Enqueue(() => onFailed?.Invoke(EzoicAds.UnsupportedMessage));
        }

        /// <summary>Always false on unsupported platforms.</summary>
        public bool IsLoaded => false;

        /// <summary>Fires <see cref="OnFailedToShow"/> asynchronously on unsupported platforms.</summary>
        public void Show()
        {
            WarnOnce();
            EzoicMainThreadDispatcher.Enqueue(() => RaiseFailedToShow(EzoicAds.UnsupportedMessage));
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public void Destroy()
        {
        }
#endif
    }
}
