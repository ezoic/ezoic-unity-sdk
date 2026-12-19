using System;
using System.Globalization;

namespace Ezoic.Ads.WebGL
{
    [Serializable]
    internal sealed class GameSdkResult
    {
        public int id = 0;
        public string kind = null;
        public bool success = false;
        public bool rewarded = false;
        public bool watched = false;
        public string error = null;
        public string message = null;
        public string environment = null;
        public string mode = null;
        public bool adblock = false;

        public bool IsRewardGranted => success && rewarded;

        public void CompleteRewarded(Action grant, Action dismiss, Func<bool> isDestroyed)
        {
            if (!success || isDestroyed()) return;
            try { if (IsRewardGranted) grant(); }
            finally { if (!isDestroyed()) dismiss(); }
        }
        public string FailureCode => success ? null : string.IsNullOrEmpty(error) ? "internal" : error;

        public bool IsValidInitialization(bool testMode) =>
            success && mode == (testMode ? "test" : "live") &&
            (environment == "ezoic" || (testMode && environment == "local"));

        public static string BannerAnchor(BannerPosition position) =>
            position == BannerPosition.Top || position == BannerPosition.TopLeft ||
            position == BannerPosition.TopRight ? "top" : "bottom";

        public static bool ParseBannerSize(string size, out int width, out int height)
        {
            width = 320;
            height = 50;
            if (string.IsNullOrEmpty(size)) return true;
            var parts = size.Split('x');
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var w) ||
                !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var h) ||
                w <= 0 || h <= 0) return false;
            width = w;
            height = h;
            return true;
        }
    }
}
