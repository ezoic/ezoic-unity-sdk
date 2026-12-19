using System;
using System.Collections.Generic;
using Ezoic.Ads.WebGL;
using NUnit.Framework;

namespace Ezoic.Unity.Tests
{
    public class WebGLBannerTests
    {
        private sealed class Banner
        {
            public readonly WebGLBannerState State;
            public readonly Queue<Action<GameSdkResult>> Loads = new Queue<Action<GameSdkResult>>();
            public readonly Queue<Action<GameSdkResult>> Hides = new Queue<Action<GameSdkResult>>();
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> CleanupErrors = new List<string>();
            public int Loaded;
            public Banner(WebGLBannerSlot slot)
            {
                State = new WebGLBannerState(slot, done => Loads.Enqueue(done), done => Hides.Enqueue(done),
                    () => Loaded++, error => Errors.Add(error), error => CleanupErrors.Add(error));
            }
            public void Fill() => Loads.Dequeue()(new GameSdkResult { success = true });
            public void Hidden(bool success = true) => Hides.Dequeue()(new GameSdkResult { success = success, error = success ? null : "internal" });
        }

        [Test]
        public void HideDuringLoadHidesImmediatelyAndAgainAfterLateFill()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.State.Hide();
            Assert.That(banner.Hides.Count, Is.EqualTo(1));
            banner.Hidden();
            banner.Fill();
            Assert.That(banner.Hides.Count, Is.EqualTo(1));
            banner.Hidden();
            Assert.That(banner.Loaded, Is.EqualTo(1));
        }

        [Test]
        public void DestroyedBannerCannotEmitLateLoadOrHideNewOwner()
        {
            var slot = new WebGLBannerSlot();
            var first = new Banner(slot);
            var second = new Banner(slot);
            first.State.Load();
            first.State.Destroy();
            first.Hidden();
            second.State.Load();
            Assert.That(second.Errors, Is.EqualTo(new[] { "busy" }));
            first.Fill();
            Assert.That(first.Loaded, Is.Zero);
            first.Hidden();
            second.State.Load();
            second.Fill();
            first.State.Destroy();
            first.State.Hide();
            Assert.That(second.Loaded, Is.EqualTo(1));
            Assert.That(second.Hides.Count, Is.Zero);
            Assert.That(slot.Owner, Is.SameAs(second.State));
        }

        [Test]
        public void NonOwnerDestroyCannotHideOwnersBanner()
        {
            var slot = new WebGLBannerSlot();
            var first = new Banner(slot);
            var second = new Banner(slot);
            first.State.Load();
            first.Fill();
            second.State.Destroy();
            Assert.That(first.Hides.Count, Is.Zero);
            Assert.That(second.Hides.Count, Is.Zero);
            Assert.That(slot.Owner, Is.SameAs(first.State));
        }

        [Test]
        public void ShowWaitsForPendingHideThenLoadsOnce()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.Fill();
            banner.State.Hide();
            banner.State.Show();
            Assert.That(banner.Loads.Count, Is.Zero);
            banner.Hidden();
            Assert.That(banner.Loads.Count, Is.EqualTo(1));
            banner.Fill();
            Assert.That(banner.Loaded, Is.EqualTo(2));
        }

        [Test]
        public void ShowDuringHiddenLoadWaitsForBothLoadAndHide()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.State.Hide();
            banner.State.Show();
            banner.Fill();
            Assert.That(banner.Loads.Count, Is.Zero);
            banner.Hidden();
            Assert.That(banner.Loads.Count, Is.EqualTo(1));
        }

        [Test]
        public void DuplicateLoadFailsBusyWithoutReplacingPendingLoad()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.State.Load();
            Assert.That(banner.Errors, Is.EqualTo(new[] { "busy" }));
            Assert.That(banner.Loads.Count, Is.EqualTo(1));
            banner.Fill();
            Assert.That(banner.Loaded, Is.EqualTo(1));
        }

        [Test]
        public void NoFillReportsActualFailureAndAllowsReload()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.Loads.Dequeue()(new GameSdkResult { error = "unfilled" });
            Assert.That(banner.Errors, Is.EqualTo(new[] { "unfilled" }));
            banner.State.Load();
            banner.Fill();
            Assert.That(banner.Loaded, Is.EqualTo(1));
        }

        [Test]
        public void LoadDuringHideStillCompletesWhileRemainingHidden()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.Fill();
            banner.State.Hide();
            banner.State.Load();
            banner.Hidden();
            Assert.That(banner.Loads.Count, Is.EqualTo(1));
            banner.Fill();
            Assert.That(banner.Loaded, Is.EqualTo(2));
            Assert.That(banner.Hides.Count, Is.EqualTo(1));
            banner.Hidden();
            banner.State.Show();
            banner.Fill();
            Assert.That(banner.Loads.Count, Is.Zero);
        }

        [Test]
        public void RepeatedShowOfVisibleBannerDoesNotRequestAnotherAd()
        {
            var banner = new Banner(new WebGLBannerSlot());
            banner.State.Load();
            banner.Fill();
            banner.State.Show();
            banner.State.Show();
            Assert.That(banner.Loads.Count, Is.Zero);
            Assert.That(banner.Hides.Count, Is.Zero);
        }

        [Test]
        public void CleanupFailureIsReportedWithoutPermanentlyLockingSlot()
        {
            var slot = new WebGLBannerSlot();
            var banner = new Banner(slot);
            banner.State.Load();
            banner.Fill();
            banner.State.Destroy();
            banner.Hidden(false);
            Assert.That(banner.CleanupErrors, Is.EqualTo(new[] { "internal" }));
            Assert.That(slot.Owner, Is.Null);
        }
    }
}
