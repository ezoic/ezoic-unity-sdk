#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace Ezoic.Ads.WebGL
{
    [Preserve]
    internal sealed class WebGLBridgeReceiver : MonoBehaviour
    {
        [Preserve]
        public void OnEzoicWebMessage(string json)
        {
            GameSdkResult result;
            try
            {
                result = JsonUtility.FromJson<GameSdkResult>(json);
                if (result == null || (result.kind != "init" && result.kind != "start" && result.kind != "result"))
                    throw new ArgumentException("Invalid game SDK result");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return;
            }
            EzoicMainThreadDispatcher.Enqueue(() => WebGLBridge.Receive(result));
        }
    }
}
#endif
