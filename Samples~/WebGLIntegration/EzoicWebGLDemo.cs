using Ezoic.Ads;
using UnityEngine;

namespace Ezoic.Ads.Samples
{
    /// <summary>A tap game that offers explicit WebGL ad breaks through IMGUI.</summary>
    public sealed class EzoicWebGLDemo : MonoBehaviour
    {
        [SerializeField] private string domain = "example.com";
        [SerializeField] private bool testMode = true;
        [SerializeField] private int breakCooldownSeconds = 30;

        private EzoicInterstitialAd _interstitial;
        private EzoicRewardedAd _rewarded;
        private bool _disposed;
        private bool _modeLocked = false;
        private bool _initializing = false;
        private bool _initialized = false;
        private bool _busy;
        private bool _playing;
        private bool _adShown;
        private bool _resumeAfterAd;
        private bool _rewardGranted;
        private int _score;
        private string _status = "Choose a mode, then initialize. Tap Play to start.";
        private string _adBlock = "not checked";
        private Vector2 _scroll;

        private void OnGUI()
        {
            bool wasEnabled = GUI.enabled;
            GUILayout.BeginArea(new Rect(16, 16, Screen.width - 32, Screen.height - 32));
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("Ezoic WebGL tap game");
            GUILayout.Label(testMode ? "TEST — simulated ads; no live demand" : "LIVE — approved publisher host required");
            GUI.enabled = wasEnabled && !_modeLocked;
            testMode = GUILayout.Toggle(testMode, "Use TEST mode (reload the page to change after init)");
            GUI.enabled = wasEnabled;
            GUILayout.Label("Domain: " + domain);
            GUILayout.Label("Ad cooldown: " + Mathf.Max(0, breakCooldownSeconds) + " seconds");
            GUI.enabled = wasEnabled && !_modeLocked && !_initializing && !_initialized && !_disposed;
            if (GUILayout.Button(_initializing ? "Initializing..." : "Initialize ads", GUILayout.Height(40)))
                InitializeAds();

            GUI.enabled = wasEnabled && !_busy && !_disposed;
            if (GUILayout.Button(_playing ? "Pause game" : "Play game", GUILayout.Height(40)))
                SetPlaying(!_playing);
            GUILayout.Label("Score: " + _score + " | " + (_playing ? "playing" : "paused"));
            GUI.enabled = wasEnabled && _playing && !_busy && !_disposed;
            if (GUILayout.Button("Tap! +1 point", GUILayout.Height(64)))
                _score++;

            GUI.enabled = wasEnabled && _initialized && !_busy && !_disposed;
            if (GUILayout.Button("Take an ad break", GUILayout.Height(40)))
                RequestInterstitial();
            if (GUILayout.Button("Watch an ad for +10 points", GUILayout.Height(40)))
                RequestReward();
            GUI.enabled = wasEnabled;
            GUILayout.Label("Ad blocker: " + _adBlock);
            GUILayout.Label(_status);
            GUILayout.Label("No fill or an ad error returns control to the game.");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.enabled = wasEnabled;
        }

        private void InitializeAds()
        {
            if (_disposed || _modeLocked || _initializing || _initialized)
                return;
#if !UNITY_WEBGL || UNITY_EDITOR
            _status = "Build and run a WebGL player to test ads. The game also works in the Editor.";
#else
            _modeLocked = true;
            _initializing = true;
            _status = "Initializing " + (testMode ? "TEST" : "LIVE") + " ads...";
            var configuration = new EzoicConfiguration(domain)
            {
                WebTestMode = testMode,
                WebBreakCooldownSeconds = Mathf.Max(0, breakCooldownSeconds)
            };
            EzoicAds.Initialize(configuration, (success, error) =>
            {
                if (_disposed)
                    return;
                _initializing = false;
                _initialized = success && EzoicAds.IsInitialized;
                _status = _initialized ? "Ads ready. Choose a break when you want one." : "Init failed: " + error + ". Fix setup, then reload the page.";
                if (!_initialized)
                    return;
                if (_playing)
                    EzoicAds.GameplayStart();
                EzoicAds.CheckAdBlock(blocked =>
                {
                    if (!_disposed)
                        _adBlock = blocked ? "detected" : "not detected";
                });
            });
#endif
        }

        private void SetPlaying(bool playing)
        {
            _playing = playing;
            if (!_initialized)
                return;
            if (playing)
                EzoicAds.GameplayStart();
            else
                EzoicAds.GameplayStop();
        }

        private bool BeginRequest()
        {
            if (_disposed || !_initialized || _busy)
                return false;
            // Lock before Load: the WebGL handle callback may run synchronously.
            _busy = true;
            _adShown = false;
            _rewardGranted = false;
            _status = "Requesting a break. Load prepares a handle; Show asks for an ad.";
            return true;
        }

        private void RequestInterstitial()
        {
            if (!BeginRequest())
                return;
            EzoicInterstitialAd.Load(0, ad =>
            {
                if (_disposed)
                {
                    ad.Destroy();
                    return;
                }
                _interstitial = ad;
                ad.OnShown += AdShown;
                ad.OnFailedToShow += AdFailed;
                ad.OnDismissed += AdDismissed;
                ad.Show();
            }, AdFailed);
        }

        private void RequestReward()
        {
            if (!BeginRequest())
                return;
            EzoicRewardedAd.Load(0, ad =>
            {
                if (_disposed)
                {
                    ad.Destroy();
                    return;
                }
                _rewarded = ad;
                ad.OnShown += AdShown;
                ad.OnFailedToShow += AdFailed;
                ad.OnDismissed += AdDismissed;
                ad.OnUserEarnedReward += EarnReward;
                ad.Show();
            }, AdFailed);
        }

        private void AdShown()
        {
            if (_disposed || !_busy || _adShown)
                return;
            _adShown = true;
            _resumeAfterAd = _playing;
            SetPlaying(false);
            _status = "Ad playing. The SDK owns audio pause and restore.";
        }

        private void EarnReward(string rewardName, int amount)
        {
            if (_disposed || !_busy || _rewarded == null || _rewardGranted)
                return;
            // This game promises ten points, independent of the provider's reward unit.
            _rewardGranted = true;
            _score += 10;
            _status = "Reward earned: +10 points.";
        }

        private void AdDismissed()
        {
            EndRequest(_rewardGranted ? "Ad ended. You earned +10 points." : "Ad ended. Game ready.");
        }

        private void AdFailed(string error)
        {
            EndRequest("No ad completed: " + error + ". Game ready; no new reward.");
        }

        private void EndRequest(string status)
        {
            if (_disposed || !_busy)
                return;
            bool resume = _adShown && _resumeAfterAd;
            bool restore = _adShown;
            _busy = false;
            _adShown = false;
            _resumeAfterAd = false;
            ReleaseAds();
            if (restore)
                SetPlaying(resume);
            _status = status;
        }

        private void ReleaseAds()
        {
            if (_interstitial != null)
            {
                _interstitial.OnShown -= AdShown;
                _interstitial.OnFailedToShow -= AdFailed;
                _interstitial.OnDismissed -= AdDismissed;
                _interstitial.Destroy();
                _interstitial = null;
            }
            if (_rewarded != null)
            {
                _rewarded.OnShown -= AdShown;
                _rewarded.OnFailedToShow -= AdFailed;
                _rewarded.OnDismissed -= AdDismissed;
                _rewarded.OnUserEarnedReward -= EarnReward;
                _rewarded.Destroy();
                _rewarded = null;
            }
        }

        private void OnDestroy()
        {
            _disposed = true;
            if (_initialized)
                EzoicAds.GameplayStop();
            _playing = false;
            ReleaseAds();
        }
    }
}
