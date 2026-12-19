#if EZOIC_WEBGL_SAMPLE_TESTS
using System;
using System.Reflection;
using Ezoic.Ads;
using Ezoic.Ads.Samples;

internal static class SampleTests
{
    private static void Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);
    private static T Get<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    private static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    private static EzoicWebGLDemo Game(bool playing)
    {
        EzoicAds.InitCallback = null;
        EzoicRewardedAd.Pending = null;
        EzoicInterstitialAd.Pending = null;
        var game = new EzoicWebGLDemo();
        Call(game, "InitializeAds");
        EzoicAds.InitCallback(true, null);
        Call(game, "SetPlaying", playing);
        return game;
    }
    private static void Main()
    {
        var game = Game(true);
        Call(game, "RequestReward");
        Call(game, "RequestInterstitial");
        Check(EzoicInterstitialAd.Pending == null, "pending reward blocks duplicate request");
        var reward = new EzoicRewardedAd();
        EzoicRewardedAd.Pending(reward);
        Check(Get<int>(game, "_score") == 0, "show request grants no points");
        reward.Shown();
        Check(!Get<bool>(game, "_playing"), "shown ad pauses playing game");
        reward.Earned();
        reward.Earned();
        Check(Get<int>(game, "_score") == 10, "earned event grants exactly ten points once");
        reward.Dismissed();
        Check(Get<bool>(game, "_playing") && !Get<bool>(game, "_busy"),
            "dismissal restores playing state and frees request");
        Check(reward.Destroyed, "terminal result releases handle");

        game = Game(false);
        Call(game, "RequestReward");
        reward = new EzoicRewardedAd();
        EzoicRewardedAd.Pending(reward);
        reward.Shown();
        reward.Failed("timeout");
        Check(!Get<bool>(game, "_playing") && !Get<bool>(game, "_busy") &&
            Get<int>(game, "_score") == 0, "failed shown ad preserves paused state without reward");

        game = Game(true);
        Call(game, "RequestInterstitial");
        EzoicInterstitialAd.FailLoad("unfilled");
        Check(Get<bool>(game, "_playing") && !Get<bool>(game, "_busy"),
            "load failure preserves play and unlocks controls");
        Call(game, "RequestInterstitial");
        var interstitial = new EzoicInterstitialAd();
        EzoicInterstitialAd.Pending(interstitial);
        interstitial.Failed("adblock");
        Check(Get<bool>(game, "_playing") && !Get<bool>(game, "_busy"),
            "failure before shown preserves playing state");
        Call(game, "RequestInterstitial");
        interstitial = new EzoicInterstitialAd();
        EzoicInterstitialAd.Pending(interstitial);
        interstitial.Shown();
        interstitial.Failed("timeout");
        Check(Get<bool>(game, "_playing") && !Get<bool>(game, "_busy"),
            "failure after shown restores playing state");

        game = Game(true);
        Call(game, "RequestReward");
        reward = new EzoicRewardedAd();
        EzoicRewardedAd.Pending(reward);
        var lateReward = reward.OnUserEarnedReward;
        var lateShown = reward.OnShown;
        Call(game, "OnDestroy");
        lateReward("points", 10);
        lateShown();
        Check(Get<int>(game, "_score") == 0 && !Get<bool>(game, "_playing") &&
            reward.Destroyed && reward.OnUserEarnedReward == null && reward.OnShown == null,
            "destroy detaches events and ignores captured late callbacks");

        game = Game(true);
        Call(game, "RequestReward");
        var pendingLoad = EzoicRewardedAd.Pending;
        Call(game, "OnDestroy");
        reward = new EzoicRewardedAd();
        pendingLoad(reward);
        Check(reward.Destroyed && Get<int>(game, "_score") == 0,
            "late load releases returned handle after destruction");

        game = new EzoicWebGLDemo();
        Call(game, "InitializeAds");
        var lateInit = EzoicAds.InitCallback;
        Call(game, "OnDestroy");
        lateInit(true, null);
        Check(!Get<bool>(game, "_initialized"), "late initialization cannot revive destroyed game");
    }
}

// These small platform doubles let the real sample run outside the Unity player.
// Assertions above check game behavior, rather than the doubles' call counts.
namespace Ezoic.Ads
{
    public sealed class EzoicConfiguration
    {
        public EzoicConfiguration(string domain) { }
        public bool WebTestMode;
        public int? WebBreakCooldownSeconds;
    }
    public static class EzoicAds
    {
        public static bool IsInitialized = true;
        public static Action<bool, string> InitCallback;
        public static void Initialize(EzoicConfiguration config, Action<bool, string> callback) => InitCallback = callback;
        public static void GameplayStart() { }
        public static void GameplayStop() { }
        public static void CheckAdBlock(Action<bool> callback) => callback(false);
    }
    public class Ad
    {
        public Action OnShown, OnDismissed;
        public Action<string> OnFailedToShow;
        public bool Destroyed;
        public void Show() { }
        public void Destroy() => Destroyed = true;
        public void Shown() => OnShown?.Invoke();
        public void Dismissed() => OnDismissed?.Invoke();
        public void Failed(string error) => OnFailedToShow?.Invoke(error);
    }
    public sealed class EzoicRewardedAd : Ad
    {
        public static Action<EzoicRewardedAd> Pending;
        public Action<string, int> OnUserEarnedReward;
        public static void Load(int id, Action<EzoicRewardedAd> loaded, Action<string> failed) => Pending = loaded;
        public void Earned() => OnUserEarnedReward?.Invoke("points", 1);
    }
    public sealed class EzoicInterstitialAd : Ad
    {
        public static Action<EzoicInterstitialAd> Pending;
        public static Action<string> FailLoad;
        public static void Load(int id, Action<EzoicInterstitialAd> loaded, Action<string> failed)
        {
            Pending = loaded;
            FailLoad = failed;
        }
    }
}

namespace UnityEngine
{
    public class MonoBehaviour { }
    public class SerializeField : Attribute { }
    public struct Vector2 { }
    public struct Rect { public Rect(float x, float y, float width, float height) { } }
    public static class Screen { public static int width = 640, height = 480; }
    public static class GUI { public static bool enabled = true; }
    public static class Mathf { public static int Max(int a, int b) => Math.Max(a, b); }
    public static class GUILayout
    {
        public static void BeginArea(Rect rect) { }
        public static void EndArea() { }
        public static Vector2 BeginScrollView(Vector2 scroll) => scroll;
        public static void EndScrollView() { }
        public static void Label(string text) { }
        public static bool Toggle(bool value, string text) => value;
        public static object Height(float value) => null;
        public static bool Button(string text, params object[] options) => false;
    }
}
#endif
