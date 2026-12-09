#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

namespace Ezoic.Ads.Android
{
    /// <summary>
    /// <c>AndroidJavaProxy</c> for <c>android.view.View.OnApplyWindowInsetsListener</c>, set on a
    /// banner's container. Reads the system-bar and display-cutout insets the container receives
    /// and hands them to the owner, which turns them into margins, so a top or bottom banner stays
    /// clear of the status bar, the navigation bar and a notch when the game draws edge-to-edge
    /// (the default from Android 15 with Target API Level 35+). When the window already keeps the
    /// content out of the bars, the insets dispatched to the content are zero and nothing moves.
    /// Called by Android on the UI thread; never throws into Java.
    /// </summary>
    internal sealed class WindowInsetsListenerProxy : AndroidJavaProxy
    {
        // android.os.Build.VERSION_CODES.R / P.
        private const int ApiR = 30;
        private const int ApiP = 28;

        private static int _sdkInt = -1;

        private readonly Action<int, int, int, int> _onInsets;

        internal WindowInsetsListenerProxy(Action<int, int, int, int> onInsets)
            : base(JniNames.Framework.OnApplyWindowInsetsListener)
        {
            _onInsets = onInsets;
        }

        // Returns the insets unchanged: the container only reads them, and its child (the banner)
        // still receives them.
        public AndroidJavaObject onApplyWindowInsets(AndroidJavaObject view, AndroidJavaObject insets)
        {
            try
            {
                int left, top, right, bottom;
                Read(insets, out left, out top, out right, out bottom);
                _onInsets(left, top, right, bottom);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            return insets;
        }

        private static void Read(AndroidJavaObject insets, out int left, out int top, out int right, out int bottom)
        {
            left = top = right = bottom = 0;
            if (insets == null)
            {
                return;
            }

            var sdkInt = SdkInt;
            if (sdkInt >= ApiR)
            {
                // WindowInsets.getInsets(Type.systemBars() | Type.displayCutout()): bars that are
                // hidden (immersive mode) report 0, so the banner then sits at the edge.
                int mask;
                using (var type = new AndroidJavaClass(JniNames.Framework.WindowInsetsType))
                {
                    mask = type.CallStatic<int>(JniNames.Framework.systemBars)
                        | type.CallStatic<int>(JniNames.Framework.displayCutout);
                }

                using (var value = insets.Call<AndroidJavaObject>(JniNames.Framework.getInsets, mask))
                {
                    left = value.Get<int>(JniNames.Framework.left);
                    top = value.Get<int>(JniNames.Framework.top);
                    right = value.Get<int>(JniNames.Framework.right);
                    bottom = value.Get<int>(JniNames.Framework.bottom);
                }

                return;
            }

            left = insets.Call<int>(JniNames.Framework.getSystemWindowInsetLeft);
            top = insets.Call<int>(JniNames.Framework.getSystemWindowInsetTop);
            right = insets.Call<int>(JniNames.Framework.getSystemWindowInsetRight);
            bottom = insets.Call<int>(JniNames.Framework.getSystemWindowInsetBottom);
            if (sdkInt < ApiP)
            {
                return;
            }

            using (var cutout = insets.Call<AndroidJavaObject>(JniNames.Framework.getDisplayCutout))
            {
                if (cutout == null)
                {
                    return;
                }

                left = Math.Max(left, cutout.Call<int>(JniNames.Framework.getSafeInsetLeft));
                top = Math.Max(top, cutout.Call<int>(JniNames.Framework.getSafeInsetTop));
                right = Math.Max(right, cutout.Call<int>(JniNames.Framework.getSafeInsetRight));
                bottom = Math.Max(bottom, cutout.Call<int>(JniNames.Framework.getSafeInsetBottom));
            }
        }

        private static int SdkInt
        {
            get
            {
                if (_sdkInt < 0)
                {
                    using (var version = new AndroidJavaClass(JniNames.Framework.BuildVersion))
                    {
                        _sdkInt = version.GetStatic<int>(JniNames.Framework.SDK_INT);
                    }
                }

                return _sdkInt;
            }
        }
    }
}
#endif
