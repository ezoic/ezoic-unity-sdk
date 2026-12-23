using Ezoic.Ads;
using Ezoic.Ads.iOS;
using NUnit.Framework;

namespace Ezoic.Ads.iOS
{
    /// <summary>Stands in for the P/Invoke bridge: holds what the native banner was last told.</summary>
    internal static class IosBridge
    {
        // Native defaults (1.34.0+), and the values in force when the load started.
        internal static bool Lazy, AutomaticSizes, Hidden;
        internal static (bool Lazy, bool AutomaticSizes)? AtLoad;

        internal static int NextId() => 1;
        internal static void RegisterBanner(int id, EzoicBannerAd ad) { }
        internal static void UnregisterBanner(int id) { }
        internal static void BannerCreate(int id, int adUnitId, int position, string size)
        {
            Lazy = AutomaticSizes = true;
            Hidden = false;
            AtLoad = null;
        }
        internal static void BannerLoad(int id) => AtLoad = (Lazy, AutomaticSizes);
        internal static void BannerShow(int id) => Hidden = false;
        internal static void BannerHide(int id) => Hidden = true;
        internal static void BannerDestroy(int id) { }
        internal static void BannerSetCollapseOnNoFill(int id, bool collapse) { }
        internal static void BannerSetLazyLoadEnabled(int id, bool enabled) => Lazy = enabled;
        internal static void BannerSetAutomaticSizesEnabled(int id, bool enabled) => AutomaticSizes = enabled;
    }
}

namespace Ezoic.Unity.Tests
{
    public class IosBannerTests
    {
        [Test]
        public void HiddenBannerLoadsWithoutWaitingForShow()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom);
            banner.Hide();
            banner.Load();

            Assert.That(IosBridge.AtLoad, Is.EqualTo((false, true)));
        }

        [Test]
        public void SettingsReachTheNativeBannerBeforeItsLoad()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom, "300x250")
            {
                LazyLoadEnabled = true,
                AutomaticSizesEnabled = false
            };
            banner.Load();

            Assert.That(IosBridge.AtLoad, Is.EqualTo((true, false)));
        }

        // Show() used to be dropped while the banner was collapsed, which left it hidden natively.
        [Test]
        public void ShowReachesTheNativeBannerWhileItIsCollapsed()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom);
            banner.Hide();
            banner.HandleSizeChanged(0, 0);
            banner.Show();

            Assert.That(IosBridge.Hidden, Is.False);
        }
    }
}
