using System;
using System.Collections.Generic;
using Ezoic.Ads;
using Ezoic.Ads.WebGL;
using NUnit.Framework;

namespace Ezoic.Unity.Tests
{
    public class WebGLResultTests
    {
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true)]
        public void RewardRequiresBothFlags(bool success, bool rewarded, bool expected)
        {
            Assert.That(new GameSdkResult { success = success, rewarded = rewarded }.IsRewardGranted, Is.EqualTo(expected));
        }

        [TestCase(null, "internal")]
        [TestCase("", "internal")]
        [TestCase("unfilled", "unfilled")]
        [TestCase("busy", "busy")]
        public void FailedResultHasUsableCode(string error, string expected)
        {
            Assert.That(new GameSdkResult { error = error }.FailureCode, Is.EqualTo(expected));
            Assert.That(new GameSdkResult { success = true, error = error }.FailureCode, Is.Null);
        }

        [TestCase("live", "ezoic", false, true)]
        [TestCase("test", "local", true, true)]
        [TestCase("test", "ezoic", true, true)]
        [TestCase("live", "local", false, false)]
        [TestCase(null, "ezoic", false, false)]
        [TestCase("test", "local", false, false)]
        [TestCase("live", "ezoic", true, false)]
        [TestCase("live", "unavailable", false, false)]
        public void InitializationRequiresModeAndEnvironment(string mode, string environment, bool testMode, bool expected)
        {
            var result = new GameSdkResult { success = true, mode = mode, environment = environment };
            Assert.That(result.IsValidInitialization(testMode), Is.EqualTo(expected));
            result.success = false;
            Assert.That(result.IsValidInitialization(testMode), Is.False);
        }

        [TestCase(null, true, 320, 50)]
        [TestCase("", true, 320, 50)]
        [TestCase("728x90", true, 728, 90)]
        [TestCase("0x50", false, 320, 50)]
        [TestCase("-1x50", false, 320, 50)]
        [TestCase("320x0", false, 320, 50)]
        [TestCase("320x50x1", false, 320, 50)]
        [TestCase("320x50junk", false, 320, 50)]
        [TestCase(" 320x50", false, 320, 50)]
        [TestCase("2147483648x50", false, 320, 50)]
        public void BannerSizeRejectsMalformedOrNonpositiveValues(string input, bool valid, int width, int height)
        {
            Assert.That(GameSdkResult.ParseBannerSize(input, out var w, out var h), Is.EqualTo(valid));
            Assert.That((w, h), Is.EqualTo((width, height)));
        }

        [TestCase(BannerPosition.Top, "top")]
        [TestCase(BannerPosition.TopLeft, "top")]
        [TestCase(BannerPosition.TopRight, "top")]
        [TestCase(BannerPosition.Bottom, "bottom")]
        [TestCase(BannerPosition.BottomLeft, "bottom")]
        [TestCase(BannerPosition.BottomRight, "bottom")]
        [TestCase(BannerPosition.Center, "bottom")]
        public void BannerAnchorsMapToSupportedEdges(BannerPosition position, string expected) =>
            Assert.That(GameSdkResult.BannerAnchor(position), Is.EqualTo(expected));

        [Test]
        public void RewardComesBeforeDismissalEvenWhenRewardCallbackThrows()
        {
            var calls = new List<string>();
            var result = new GameSdkResult { success = true, rewarded = true };
            Assert.Throws<InvalidOperationException>(() => result.CompleteRewarded(
                () => { calls.Add("reward"); throw new InvalidOperationException(); },
                () => calls.Add("dismiss"), () => false));
            Assert.That(calls, Is.EqualTo(new[] { "reward", "dismiss" }));
        }

        [Test]
        public void DestroyDuringRewardSuppressesLaterDismissal()
        {
            bool destroyed = false, dismissed = false;
            new GameSdkResult { success = true, rewarded = true }.CompleteRewarded(
                () => destroyed = true, () => dismissed = true, () => destroyed);
            Assert.That(dismissed, Is.False);
        }

        [TestCase(true, false, 0, 1)]
        [TestCase(false, true, 0, 0)]
        [TestCase(true, true, 1, 1)]
        public void RewardDeliveryFollowsTheActualResult(bool success, bool rewarded, int rewards, int dismissals)
        {
            int granted = 0, dismissed = 0;
            new GameSdkResult { success = success, rewarded = rewarded }.CompleteRewarded(
                () => granted++, () => dismissed++, () => false);
            Assert.That((granted, dismissed), Is.EqualTo((rewards, dismissals)));
        }
    }

    public class WebGLRequestTests
    {
        private static GameSdkResult Start(int id) => new GameSdkResult { id = id, kind = "start" };
        private static GameSdkResult End(int id, bool success = true) =>
            new GameSdkResult { id = id, kind = "result", success = success, rewarded = success };

        [Test]
        public void DuplicateStartsAndResultsDeliverOnceAndRestoreAudio()
        {
            bool paused = false;
            int starts = 0, results = 0;
            var writes = new List<bool>();
            var requests = new WebGLRequests(() => paused, value => { paused = value; writes.Add(value); });
            var id = requests.Add(_ => results++, () => starts++, true);
            requests.Receive(Start(id));
            requests.Receive(Start(id));
            Assert.That(paused, Is.True);
            requests.Receive(End(id));
            requests.Receive(End(id));
            requests.Receive(Start(id));
            Assert.That((starts, results), Is.EqualTo((1, 1)));
            Assert.That(writes, Is.EqualTo(new[] { true, false }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DestroyKeepsAudioCleanupButSuppressesLateRewardAndEvents(bool cancelBeforeStart)
        {
            bool paused = false;
            int starts = 0, rewards = 0;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var id = requests.Add(result => { if (result.IsRewardGranted) rewards++; }, () => starts++, true);
            if (cancelBeforeStart) requests.Cancel(id);
            requests.Receive(Start(id));
            requests.Cancel(id);
            Assert.That(paused, Is.True);
            requests.Receive(End(id));
            Assert.That(paused, Is.False);
            Assert.That(rewards, Is.Zero);
            Assert.That(starts, Is.EqualTo(cancelBeforeStart ? 0 : 1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoFillRestoresOriginalAudioState(bool initialPause)
        {
            bool paused = initialPause;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var id = requests.Add(_ => { }, null, true);
            requests.Receive(Start(id));
            requests.Receive(End(id, false));
            Assert.That(paused, Is.EqualTo(initialPause));
        }

        [Test]
        public void BusyFailureAndNonAdResultsCannotResumeActiveAd()
        {
            bool paused = false;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var active = requests.Add(_ => { }, null, true);
            var busy = requests.Add(_ => { }, null, true);
            var banner = requests.Add(_ => { });
            requests.Receive(Start(active));
            requests.Receive(End(busy, false));
            requests.Receive(End(banner));
            Assert.That(paused, Is.True);
            requests.Receive(End(active));
            Assert.That(paused, Is.False);
        }

        [Test]
        public void OverlappingStartsKeepAudioPausedUntilLastAdEnds()
        {
            bool paused = false;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var first = requests.Add(_ => { }, null, true);
            var second = requests.Add(_ => { }, null, true);
            requests.Receive(Start(first));
            requests.Receive(Start(second));
            requests.Receive(End(first));
            Assert.That(paused, Is.True);
            requests.Receive(End(second));
            Assert.That(paused, Is.False);
        }

        [Test]
        public void ThrowingStartCallbackStillAllowsTerminalCleanup()
        {
            bool paused = false;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var id = requests.Add(_ => { }, () => throw new InvalidOperationException(), true);
            Assert.Throws<InvalidOperationException>(() => requests.Receive(Start(id)));
            Assert.That(paused, Is.True);
            requests.Receive(End(id));
            Assert.That(paused, Is.False);
        }

        [Test]
        public void ThrowingTerminalCallbackRunsAfterAudioCleanupAndCannotRunTwice()
        {
            bool paused = false;
            int calls = 0;
            var requests = new WebGLRequests(() => paused, value => paused = value);
            var id = requests.Add(_ => { calls++; throw new InvalidOperationException(); }, null, true);
            requests.Receive(Start(id));
            Assert.Throws<InvalidOperationException>(() => requests.Receive(End(id)));
            Assert.That(paused, Is.False);
            requests.Receive(End(id));
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void ResultWithoutStartDoesNotOverwriteGamesAudioState()
        {
            bool paused = false;
            int writes = 0;
            var requests = new WebGLRequests(() => paused, value => { paused = value; writes++; });
            var id = requests.Add(_ => { }, null, true);
            paused = true;
            requests.Receive(End(id, false));
            Assert.That(paused, Is.True);
            Assert.That(writes, Is.Zero);
        }
    }
}
