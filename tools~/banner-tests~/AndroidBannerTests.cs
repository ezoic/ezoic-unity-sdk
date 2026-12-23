using Ezoic.Ads;
using Ezoic.Ads.Android;
using NUnit.Framework;
using UnityEngine;

namespace Ezoic.Unity.Tests
{
    public class AndroidBannerTests
    {
        private const int Visible = 0;
        private const int Gone = 8;

        private static AndroidJavaObject View => AndroidJavaObject.Last(JniNames.EzoicBannerView.Class);
        private static object ContainerVisibility =>
            AndroidJavaObject.Last(JniNames.Framework.FrameLayout).LastCall[JniNames.Framework.setVisibility][0];

        [Test]
        public void HiddenBannerLoadsWithoutWaitingForShow()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom);
            banner.Hide();
            banner.Load();

            Assert.That(View.AtLoad, Is.Not.Null);
            Assert.That(View.AtLoad[JniNames.EzoicBannerView.setLazyLoadEnabled], Is.EqualTo(new object[] { false }));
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

            Assert.That(View.AtLoad[JniNames.EzoicBannerView.setLazyLoadEnabled], Is.EqualTo(new object[] { true }));
            Assert.That(View.AtLoad[JniNames.EzoicBannerView.setAutomaticSizesEnabled], Is.EqualTo(new object[] { false }));
        }

        // The native SDK holds lazy loads and no-fill retries while the banner's parent is hidden.
        [Test]
        public void CollapsedBannerKeepsItsContainerVisible()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom);
            new BannerListenerProxy(banner).onBannerSizeChanged(View, 0, 0);

            Assert.That(ContainerVisibility, Is.EqualTo(Visible));
        }

        [Test]
        public void BannerHiddenDuringALoadStaysHiddenWhenItFills()
        {
            var banner = new EzoicBannerAd(1, BannerPosition.Bottom);
            banner.Load();
            banner.Hide();
            new BannerListenerProxy(banner).onBannerSizeChanged(View, 320, 50);
            Assert.That(ContainerVisibility, Is.EqualTo(Gone));

            banner.Show();
            Assert.That(ContainerVisibility, Is.EqualTo(Visible));
        }
    }
}
