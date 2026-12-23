using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    /// <summary>A Java object that remembers the last arguments of every method called on it.</summary>
    public class AndroidJavaObject : IDisposable
    {
        public static readonly List<AndroidJavaObject> Created = new List<AndroidJavaObject>();

        public readonly string ClassName;
        public readonly Dictionary<string, object[]> LastCall = new Dictionary<string, object[]>();

        /// <summary>LastCall as it was when loadAd was called; null before that.</summary>
        public Dictionary<string, object[]> AtLoad;

        public AndroidJavaObject(string className, params object[] args)
        {
            ClassName = className;
            Created.Add(this);
        }

        public static AndroidJavaObject Last(string className) => Created.Last(o => o.ClassName == className);

        public void Call(string method, params object[] args)
        {
            LastCall[method] = args;
            if (method == "loadAd")
            {
                AtLoad = new Dictionary<string, object[]>(LastCall);
            }
        }

        public T Call<T>(string method, params object[] args) => default;

        public void Dispose() { }
    }

    public class AndroidJavaProxy
    {
        public AndroidJavaProxy(string javaInterface) { }
    }
}

namespace Ezoic.Ads.Android
{
    using UnityEngine;

    internal static class AndroidBridge
    {
        internal static AndroidJavaObject Activity => new AndroidJavaObject("android.app.Activity");
        internal static void RunOnUiThread(Action action) => action();
        internal static void CallVoid(AndroidJavaObject target, string method, string signature, params object[] args) =>
            target.Call(method, args);
        internal static int ErrorCode(AndroidJavaObject error) => -1;
        internal static string ErrorMessage(AndroidJavaObject error) => "error";
    }

    internal sealed class WindowInsetsListenerProxy : AndroidJavaProxy
    {
        internal WindowInsetsListenerProxy(Action<int, int, int, int> onInsets) : base("") { }
    }
}
