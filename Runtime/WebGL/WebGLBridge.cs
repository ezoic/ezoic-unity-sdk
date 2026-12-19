#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Ezoic.Ads.WebGL
{
    internal static class WebGLBridge
    {
        [DllImport("__Internal")] private static extern void EzoicWebGL_Init(string receiver, int mode, int cooldown, string url);
        [DllImport("__Internal")] private static extern void EzoicWebGL_CommercialBreak(int id, string position, string format);
        [DllImport("__Internal")] private static extern void EzoicWebGL_RewardedBreak(int id, string rewardName);
        [DllImport("__Internal")] private static extern void EzoicWebGL_ShowBanner(int id, int width, int height, string anchor);
        [DllImport("__Internal")] private static extern void EzoicWebGL_HideBanner(int id);
        [DllImport("__Internal")] private static extern void EzoicWebGL_GameplayStart();
        [DllImport("__Internal")] private static extern void EzoicWebGL_GameplayStop();
        [DllImport("__Internal")] private static extern void EzoicWebGL_HasAdBlock(int id);

        private static readonly WebGLRequests Requests = new WebGLRequests(
            () => AudioListener.pause, value => AudioListener.pause = value);
        private static GameObject _receiver;
        private static Action<GameSdkResult> _init;
        private static GameSdkResult _initResult;
        private static bool _initializing;
        private static bool _testMode;
        public static string Environment => _initResult?.environment;

        private static void EnsureReceiver()
        {
            EzoicMainThreadDispatcher.Init();
            if (_receiver != null) return;
            _receiver = new GameObject("EzoicWebGLReceiver") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(_receiver);
            _receiver.AddComponent<WebGLBridgeReceiver>();
        }

        public static void Initialize(EzoicConfiguration config, Action<GameSdkResult> callback)
        {
            EnsureReceiver();
            if ((_initializing || _initResult != null) && config.WebTestMode != _testMode)
            {
                EzoicMainThreadDispatcher.Enqueue(() => callback(new GameSdkResult { error = "internal", message = "Initialization mode cannot change" }));
                return;
            }
            if (_initResult != null)
            {
                EzoicMainThreadDispatcher.Enqueue(() => callback(_initResult));
                return;
            }
            _init += callback;
            if (_initializing) return;
            _initializing = true;
            _testMode = config.WebTestMode;
            try { EzoicWebGL_Init(_receiver.name, _testMode ? 1 : 0, config.WebBreakCooldownSeconds ?? -1, config.WebSdkUrl); }
            catch (Exception ex)
            {
                Receive(new GameSdkResult { kind = "init", error = "internal", message = ex.Message });
            }
        }

        internal static void Receive(GameSdkResult result)
        {
            if (result == null) return;
            if (result.kind == "init")
            {
                if (!_initializing) return;
                _initializing = false;
                _initResult = result;
                var callbacks = _init;
                _init = null;
                if (callbacks != null)
                    foreach (Action<GameSdkResult> callback in callbacks.GetInvocationList())
                        try { callback(result); } catch (Exception ex) { Debug.LogException(ex); }
                return;
            }
            if (result.id == -1)
            {
                if (!result.success) Debug.LogWarning("Ezoic WebGL: " + result.FailureCode + " " + result.message);
                return;
            }
            Requests.Receive(result);
        }

        private static int Call(Action<int> invoke, Action<GameSdkResult> done, Action started = null, bool audio = false)
        {
            EnsureReceiver();
            var id = Requests.Add(done, started, audio);
            try { invoke(id); }
            catch (Exception ex)
            {
                EzoicMainThreadDispatcher.Enqueue(() => Receive(new GameSdkResult { id = id, kind = "result", error = "internal", message = ex.Message }));
            }
            return id;
        }

        public static int Commercial(string position, string format, Action started, Action<GameSdkResult> done) =>
            Call(id => EzoicWebGL_CommercialBreak(id, position, format), done, started, true);
        public static int Rewarded(string name, Action started, Action<GameSdkResult> done) =>
            Call(id => EzoicWebGL_RewardedBreak(id, name), done, started, true);
        public static int ShowBanner(int width, int height, string anchor, Action<GameSdkResult> done) =>
            Call(id => EzoicWebGL_ShowBanner(id, width, height, anchor), done);
        public static void HideBanner(Action<GameSdkResult> done) => Call(EzoicWebGL_HideBanner, done);
        public static void Cancel(int id) => Requests.Cancel(id);
        public static void CheckAdBlock(Action<bool> done) =>
            Call(EzoicWebGL_HasAdBlock, result =>
            {
                if (!result.success) Debug.LogWarning("Ezoic WebGL: " + result.FailureCode);
                done?.Invoke(result.success && result.adblock);
            });
        public static void Gameplay(bool playing)
        {
            EnsureReceiver();
            try { if (playing) EzoicWebGL_GameplayStart(); else EzoicWebGL_GameplayStop(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
#endif
