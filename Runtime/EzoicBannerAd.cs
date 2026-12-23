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
    /// A banner ad anchored to a screen position. Construct it, subscribe to events, then call
    /// <see cref="Load"/>. Use <see cref="Show"/>/<see cref="Hide"/> to toggle visibility and
    /// <see cref="Destroy"/> to release it. All methods are no-ops after <see cref="Destroy"/>
    /// and never throw.
    /// </summary>
    public sealed class EzoicBannerAd
    {
        /// <summary>Raised when the banner successfully loads an ad.</summary>
        public event Action OnLoaded;

        /// <summary>Raised when the banner fails to load; the argument is an error message.</summary>
        public event Action<string> OnLoadFailed;

        /// <summary>Raised when the banner is clicked.</summary>
        public event Action OnClicked;

        /// <summary>Raised when the banner records an impression.</summary>
        public event Action OnImpression;

        /// <summary>
        /// Raised when the displayed ad size changes: creative size in dp/pt after a successful
        /// load, or <c>(0, 0)</c> when the view collapses after a terminal no-fill.
        /// </summary>
        public event Action<int, int> OnSizeChanged;

        /// <summary>
        /// When true (the default), the banner collapses after a terminal no-fill if nothing is
        /// displayed. When false, the view keeps its last allocated size.
        /// </summary>
        public bool CollapseOnNoFill
        {
            get => _collapseOnNoFill;
            set
            {
                _collapseOnNoFill = value;
                ApplyCollapseOnNoFill(value);
            }
        }

        /// <summary>
        /// When false (the default), <see cref="Load"/> requests an ad right away, also while the
        /// banner is hidden, so a game can load a banner first and <see cref="Show"/> it later.
        /// When true, the request waits until the banner is on screen and the app is in the
        /// foreground; no event is raised while it waits. Set it before <see cref="Load"/>.
        /// No effect on WebGL.
        /// </summary>
        public bool LazyLoadEnabled
        {
            get => _lazyLoadEnabled;
            set
            {
                _lazyLoadEnabled = value;
                ApplyLazyLoadEnabled(value);
            }
        }

        /// <summary>
        /// When true (the default), smaller standard sizes that fit in the requested (or adaptive)
        /// size can fill too; <see cref="OnSizeChanged"/> reports the size that did. When false,
        /// only that one size is requested. Set it before <see cref="Load"/>. No effect on WebGL.
        /// </summary>
        public bool AutomaticSizesEnabled
        {
            get => _automaticSizesEnabled;
            set
            {
                _automaticSizesEnabled = value;
                ApplyAutomaticSizesEnabled(value);
            }
        }

        internal void RaiseLoaded() => OnLoaded?.Invoke();

        internal void RaiseLoadFailed(string error) => OnLoadFailed?.Invoke(error);

        internal void RaiseClicked() => OnClicked?.Invoke();

        internal void RaiseImpression() => OnImpression?.Invoke();

        internal void RaiseSizeChanged(int width, int height) => OnSizeChanged?.Invoke(width, height);

        private bool _collapseOnNoFill = true;

        // The native default is true, which would hold the load of a hidden banner until Show().
        private bool _lazyLoadEnabled;
        private bool _automaticSizesEnabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        // android.view.View visibility constants.
        private const int VisibilityVisible = 0; // View.VISIBLE
        private const int VisibilityGone = 8;    // View.GONE

        // android.view.ViewGroup.LayoutParams.WRAP_CONTENT.
        private const int WrapContent = -2;

        private readonly int _adUnitId;
        private readonly BannerPosition _position;
        private readonly string _size;

        // The banner lives in a container this wrapper owns, and Show()/Hide() toggle only the
        // container. The EzoicBannerView's own visibility belongs to the native SDK: it hides a
        // banner that would cover the US privacy notice card (and restores it), collapses it after
        // a no-fill, and makes it VISIBLE when a load fills. Setting it here would undo the first
        // and let the last undo Hide(). The container stays visible around a collapsed banner (it
        // wraps to zero size): the SDK holds lazy loads and no-fill retries under a hidden parent.
        private AndroidJavaObject _container;
        private AndroidJavaObject _view;
        private BannerListenerProxy _proxy;
        private WindowInsetsListenerProxy _insetsProxy;
        private volatile bool _destroyed;
        private volatile bool _createFailed;
        private volatile bool _userHidden;

        // Last margins applied from the window insets (UI thread only).
        private int _marginLeft = -1, _marginTop = -1, _marginRight = -1, _marginBottom = -1;

        /// <summary>Creates a banner and adds it to the Activity content view at <paramref name="position"/>.</summary>
        /// <param name="adUnitId">Ezoic ad unit identifier.</param>
        /// <param name="position">Screen anchor position.</param>
        /// <param name="size">Optional size string such as "320x50"; null requests an adaptive banner.</param>
        public EzoicBannerAd(int adUnitId, BannerPosition position, string size = null)
        {
            _adUnitId = adUnitId;
            _position = position;
            _size = size;

            EzoicMainThreadDispatcher.Init();
            _proxy = new BannerListenerProxy(this);
            _insetsProxy = new WindowInsetsListenerProxy(ApplyInsets);

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed)
                {
                    return;
                }

                try
                {
                    using (var activity = AndroidBridge.Activity)
                    {
                        _container = new AndroidJavaObject(JniNames.Framework.FrameLayout, activity);
                        _view = new AndroidJavaObject(JniNames.EzoicBannerView.Class, activity, _adUnitId);
                        _view.Call(JniNames.EzoicBannerView.setListener, _proxy);
                        _view.Call(JniNames.EzoicBannerView.setCollapseOnNoFill, _collapseOnNoFill);
                        _view.Call(JniNames.EzoicBannerView.setLazyLoadEnabled, _lazyLoadEnabled);
                        _view.Call(JniNames.EzoicBannerView.setAutomaticSizesEnabled, _automaticSizesEnabled);

                        using (var bannerParams = new AndroidJavaObject(JniNames.Framework.FrameLayoutLayoutParams, WrapContent, WrapContent))
                        {
                            _container.Call(JniNames.Framework.addView, _view, bannerParams);
                        }

                        _container.Call(JniNames.Framework.setVisibility, ContainerVisibility());
                        _container.Call(JniNames.Framework.setOnApplyWindowInsetsListener, _insetsProxy);

                        using (var containerParams = new AndroidJavaObject(JniNames.Framework.FrameLayoutLayoutParams, WrapContent, WrapContent, GravityFor(_position)))
                        {
                            activity.Call(JniNames.Framework.addContentView, _container, containerParams);
                        }

                        _container.Call(JniNames.Framework.requestApplyInsets);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    _createFailed = true;
                }
            });
        }

        /// <summary>Requests an ad. No-op after <see cref="Destroy"/>.</summary>
        public void Load()
        {
            if (_destroyed)
            {
                return;
            }

            if (_createFailed)
            {
                EzoicMainThreadDispatcher.Enqueue(() => RaiseLoadFailed("Ezoic Ads: banner view creation failed; see earlier exception."));
                return;
            }

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed)
                {
                    return;
                }

                if (_view == null)
                {
                    EzoicMainThreadDispatcher.Enqueue(() => RaiseLoadFailed("Ezoic Ads: banner view creation failed; see earlier exception."));
                    return;
                }

                try
                {
                    if (string.IsNullOrEmpty(_size))
                    {
                        _view.Call(JniNames.EzoicBannerView.loadAd);
                    }
                    else
                    {
                        _view.Call(JniNames.EzoicBannerView.loadAd, _size);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>Makes the banner visible. No-op after <see cref="Destroy"/>.</summary>
        public void Show()
        {
            _userHidden = false;
            ApplyContainerVisibility();
        }

        /// <summary>
        /// Hides the banner without destroying it, including from a load still in flight. No-op
        /// after <see cref="Destroy"/>.
        /// </summary>
        public void Hide()
        {
            _userHidden = true;
            ApplyContainerVisibility();
        }

        private void ApplyCollapseOnNoFill(bool value) => ApplySetting(JniNames.EzoicBannerView.setCollapseOnNoFill, value);

        private void ApplyLazyLoadEnabled(bool value) => ApplySetting(JniNames.EzoicBannerView.setLazyLoadEnabled, value);

        private void ApplyAutomaticSizesEnabled(bool value) => ApplySetting(JniNames.EzoicBannerView.setAutomaticSizesEnabled, value);

        private void ApplySetting(string setter, bool value)
        {
            if (_destroyed)
            {
                return;
            }

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed || _view == null)
                {
                    return;
                }

                try
                {
                    _view.Call(setter, value);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        /// <summary>Stops loading, destroys the native view, and removes it from the view tree.</summary>
        public void Destroy()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_view != null)
                {
                    try { _view.Call(JniNames.EzoicBannerView.stopLoading); } catch (Exception e) { Debug.LogException(e); }
                    // Drop the listener first so no late callback reaches this destroyed wrapper,
                    // and Java releases the proxy.
                    try
                    {
                        AndroidBridge.CallVoid(_view, JniNames.EzoicBannerView.setListener,
                            JniNames.EzoicBannerView.setListenerSignature, null);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                    }

                    try { _view.Call(JniNames.EzoicBannerView.destroy); } catch (Exception e) { Debug.LogException(e); }
                }

                if (_container != null)
                {
                    try
                    {
                        AndroidBridge.CallVoid(_container, JniNames.Framework.setOnApplyWindowInsetsListener,
                            JniNames.Signatures.setOnApplyWindowInsetsListener, null);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                    }

                    try
                    {
                        using (var parent = _container.Call<AndroidJavaObject>(JniNames.Framework.getParent))
                        {
                            if (parent != null)
                            {
                                parent.Call(JniNames.Framework.removeView, _container);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                    }
                }

                _view?.Dispose();
                _view = null;
                _container?.Dispose();
                _container = null;
                _proxy = null;
                _insetsProxy = null;
            });
        }

        private int ContainerVisibility() => _userHidden ? VisibilityGone : VisibilityVisible;

        // Reads the flags when it runs on the UI thread, not when it is queued, so the last
        // Show()/Hide() wins whatever order the UI-thread work lands in.
        private void ApplyContainerVisibility()
        {
            if (_destroyed)
            {
                return;
            }

            AndroidBridge.RunOnUiThread(() =>
            {
                if (_destroyed || _container == null)
                {
                    return;
                }

                try
                {
                    _container.Call(JniNames.Framework.setVisibility, ContainerVisibility());
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            });
        }

        // Window insets (px) -> container margins on the anchored edges, so the banner stays in
        // the safe area like iOS' safeAreaLayoutGuide. A centered axis gets half of each side's
        // inset: FrameLayout shifts a centered child by (start margin - end margin), so this
        // centers it in the safe area. Runs on the UI thread (WindowInsetsListenerProxy).
        private void ApplyInsets(int left, int top, int right, int bottom)
        {
            if (_destroyed || _container == null)
            {
                return;
            }

            int marginLeft, marginRight, marginTop, marginBottom;
            switch (_position)
            {
                case BannerPosition.TopLeft:
                case BannerPosition.BottomLeft:
                    marginLeft = left;
                    marginRight = 0;
                    break;
                case BannerPosition.TopRight:
                case BannerPosition.BottomRight:
                    marginLeft = 0;
                    marginRight = right;
                    break;
                default:
                    marginLeft = left / 2;
                    marginRight = right / 2;
                    break;
            }

            switch (_position)
            {
                case BannerPosition.Top:
                case BannerPosition.TopLeft:
                case BannerPosition.TopRight:
                    marginTop = top;
                    marginBottom = 0;
                    break;
                case BannerPosition.Center:
                    marginTop = top / 2;
                    marginBottom = bottom / 2;
                    break;
                default:
                    marginTop = 0;
                    marginBottom = bottom;
                    break;
            }

            if (marginLeft == _marginLeft && marginTop == _marginTop && marginRight == _marginRight && marginBottom == _marginBottom)
            {
                return;
            }

            _marginLeft = marginLeft;
            _marginTop = marginTop;
            _marginRight = marginRight;
            _marginBottom = marginBottom;
            using (var layoutParams = _container.Call<AndroidJavaObject>(JniNames.Framework.getLayoutParams))
            {
                if (layoutParams == null)
                {
                    return;
                }

                layoutParams.Call(JniNames.Framework.setMargins, marginLeft, marginTop, marginRight, marginBottom);
                _container.Call(JniNames.Framework.setLayoutParams, layoutParams);
            }
        }

        // Composed android.view.Gravity constants (stable platform values).
        private static int GravityFor(BannerPosition position)
        {
            const int top = 48;      // Gravity.TOP
            const int bottom = 80;   // Gravity.BOTTOM
            const int left = 3;      // Gravity.LEFT
            const int right = 5;     // Gravity.RIGHT
            const int centerH = 1;   // Gravity.CENTER_HORIZONTAL
            const int center = 17;   // Gravity.CENTER

            switch (position)
            {
                case BannerPosition.Top: return top | centerH;
                case BannerPosition.Bottom: return bottom | centerH;
                case BannerPosition.TopLeft: return top | left;
                case BannerPosition.TopRight: return top | right;
                case BannerPosition.BottomLeft: return bottom | left;
                case BannerPosition.BottomRight: return bottom | right;
                case BannerPosition.Center: return center;
                default: return bottom | centerH;
            }
        }
#elif UNITY_IOS && !UNITY_EDITOR
        private readonly int _id;
        private volatile bool _destroyed;

        // Native -> managed event delivery. IosBridge invokes these on the Unity main thread
        // (inside an EzoicMainThreadDispatcher-enqueued action), so they raise the public events
        // directly. Banner load failure is NOT terminal — the host can call Load() again — so the
        // instance stays registered until Destroy().
        internal void HandleLoaded() => RaiseLoaded();
        internal void HandleLoadFailed(string error) => RaiseLoadFailed(error);
        internal void HandleClicked() => RaiseClicked();
        internal void HandleImpression() => RaiseImpression();

        internal void HandleSizeChanged(int width, int height) => RaiseSizeChanged(width, height);

        /// <summary>Creates a banner and adds it to the key window's root view at <paramref name="position"/>.</summary>
        /// <param name="adUnitId">Ezoic ad unit identifier.</param>
        /// <param name="position">Screen anchor position.</param>
        /// <param name="size">Optional size string such as "320x50"; null requests an adaptive banner.</param>
        public EzoicBannerAd(int adUnitId, BannerPosition position, string size = null)
        {
            EzoicMainThreadDispatcher.Init();
            _id = IosBridge.NextId();
            IosBridge.RegisterBanner(_id, this);
            try
            {
                IosBridge.BannerCreate(_id, adUnitId, (int)position, size);
                IosBridge.BannerSetLazyLoadEnabled(_id, _lazyLoadEnabled);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Requests an ad. No-op after <see cref="Destroy"/>.</summary>
        public void Load()
        {
            if (_destroyed)
            {
                return;
            }

            try
            {
                IosBridge.BannerLoad(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Makes the banner visible. No-op after <see cref="Destroy"/>.</summary>
        public void Show()
        {
            if (_destroyed)
            {
                return;
            }

            try
            {
                IosBridge.BannerShow(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Hides the banner without destroying it. No-op after <see cref="Destroy"/>.</summary>
        public void Hide()
        {
            if (_destroyed)
            {
                return;
            }

            try
            {
                IosBridge.BannerHide(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void ApplyCollapseOnNoFill(bool value) => ApplySetting(IosBridge.BannerSetCollapseOnNoFill, value);

        private void ApplyLazyLoadEnabled(bool value) => ApplySetting(IosBridge.BannerSetLazyLoadEnabled, value);

        private void ApplyAutomaticSizesEnabled(bool value) => ApplySetting(IosBridge.BannerSetAutomaticSizesEnabled, value);

        private void ApplySetting(Action<int, bool> setter, bool value)
        {
            if (_destroyed)
            {
                return;
            }

            try
            {
                setter(_id, value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Stops loading, destroys the native view, and removes it from the view tree.</summary>
        public void Destroy()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;
            IosBridge.UnregisterBanner(_id);
            try
            {
                IosBridge.BannerDestroy(_id);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
#elif UNITY_WEBGL && !UNITY_EDITOR
        private static readonly WebGL.WebGLBannerSlot WebSlot = new WebGL.WebGLBannerSlot();
        private readonly WebGL.WebGLBannerState _web;
        private readonly bool _validSize;
        private readonly int _width;
        private readonly int _height;
        private bool _destroyed;

        public EzoicBannerAd(int adUnitId, BannerPosition position, string size = null)
        {
            EzoicMainThreadDispatcher.Init();
            _validSize = WebGL.GameSdkResult.ParseBannerSize(size, out _width, out _height);
            _web = new WebGL.WebGLBannerState(WebSlot,
                done => WebGL.WebGLBridge.ShowBanner(_width, _height, WebGL.GameSdkResult.BannerAnchor(position), done),
                WebGL.WebGLBridge.HideBanner,
                () =>
                {
                    try { RaiseLoaded(); }
                    finally { if (!_destroyed) RaiseSizeChanged(_width, _height); }
                },
                error =>
                {
                    try { RaiseLoadFailed(error); }
                    finally { if (!_destroyed && CollapseOnNoFill && error == "unfilled") RaiseSizeChanged(0, 0); }
                },
                error => Debug.LogWarning("Ezoic WebGL banner cleanup: " + error));
        }

        public void Load()
        {
            if (_destroyed) return;
            if (!EzoicAds.IsInitialized || !_validSize)
            {
                EzoicMainThreadDispatcher.Enqueue(() =>
                {
                    if (!_destroyed) RaiseLoadFailed(_validSize ? "not initialized" : "invalid size");
                });
                return;
            }
            _web.Load();
        }
        public void Show()
        {
            if (_destroyed) return;
            if (!EzoicAds.IsInitialized || !_validSize) { Load(); return; }
            _web.Show();
        }
        public void Hide() { if (!_destroyed) _web.Hide(); }
        public void Destroy()
        {
            if (_destroyed) return;
            _destroyed = true;
            _web.Destroy();
        }
        private void ApplyCollapseOnNoFill(bool value) { }
        private void ApplyLazyLoadEnabled(bool value) { }
        private void ApplyAutomaticSizesEnabled(bool value) { }
#else
        private bool _warned;

        /// <inheritdoc cref="EzoicBannerAd(int, BannerPosition, string)"/>
        public EzoicBannerAd(int adUnitId, BannerPosition position, string size = null)
        {
            EzoicMainThreadDispatcher.Init();
            if (!_warned)
            {
                _warned = true;
                Debug.LogWarning(EzoicAds.UnsupportedMessage);
            }
        }

        /// <summary>Fires <see cref="OnLoadFailed"/> asynchronously on unsupported platforms.</summary>
        public void Load()
        {
            EzoicMainThreadDispatcher.Enqueue(() => RaiseLoadFailed(EzoicAds.UnsupportedMessage));
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public void Show()
        {
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public void Hide()
        {
        }

        /// <summary>No-op on unsupported platforms.</summary>
        public void Destroy()
        {
        }

        private void ApplyCollapseOnNoFill(bool value)
        {
            _ = value;
        }

        private void ApplyLazyLoadEnabled(bool value)
        {
            _ = value;
        }

        private void ApplyAutomaticSizesEnabled(bool value)
        {
            _ = value;
        }
#endif
    }
}
