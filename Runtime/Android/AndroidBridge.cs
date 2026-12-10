#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ezoic.Ads.Android
{
    /// <summary>
    /// Shared JNI plumbing for the Android bridge: the current Activity, the cached native SDK
    /// singleton, a helper to run work on the Android UI thread, exact-signature calls for null
    /// arguments, error-message extraction, and strong-reference retention for proxies that have
    /// no long-lived C# owner (load listeners).
    /// </summary>
    internal static class AndroidBridge
    {
        private static readonly HashSet<object> Retained = new HashSet<object>();

        private static readonly object SdkLock = new object();
        private static AndroidJavaObject _sdk;

        /// <summary>
        /// The current Unity player Activity (also the Android <c>Context</c>), as a NEW JNI
        /// reference: the caller owns it and must dispose it (<c>using</c>). Fetched fresh on
        /// every access rather than cached: <c>UnityPlayer.currentActivity</c> can change out from
        /// under a cached reference if the player Activity is recreated (e.g. a configuration
        /// change), and operating on a stale Activity afterward would fail or misbehave silently.
        /// All access happens on the Unity main thread or the Android UI thread, both of which
        /// are attached to the JVM.
        /// </summary>
        internal static AndroidJavaObject Activity
        {
            get
            {
                using (var player = new AndroidJavaClass(JniNames.Framework.UnityPlayer))
                {
                    return player.GetStatic<AndroidJavaObject>(JniNames.Framework.currentActivity);
                }
            }
        }

        /// <summary>
        /// The native <c>EzoicAds</c> singleton (<c>EzoicAds.getInstance()</c>), looked up once and
        /// kept for the life of the process. <see cref="AndroidJavaObject"/> holds a JNI global
        /// reference, so the cached object is valid on every attached thread (the Unity main
        /// thread and the Android UI thread). Shared: callers must NOT dispose it.
        /// </summary>
        internal static AndroidJavaObject Sdk
        {
            get
            {
                lock (SdkLock)
                {
                    if (_sdk == null)
                    {
                        using (var sdkClass = new AndroidJavaClass(JniNames.EzoicAds.Class))
                        {
                            _sdk = sdkClass.CallStatic<AndroidJavaObject>(JniNames.EzoicAds.getInstance);
                        }
                    }

                    return _sdk;
                }
            }
        }

        /// <summary>
        /// Runs <paramref name="action"/> on the Android UI thread. Every native SDK and View
        /// call must go through here — the Unity main thread is not the Android UI thread.
        /// </summary>
        internal static void RunOnUiThread(Action action)
        {
            if (action == null)
            {
                return;
            }

            using (var activity = Activity)
            {
                activity.Call(JniNames.Framework.runOnUiThread, new AndroidJavaRunnable(action));
            }
        }

        /// <summary>
        /// Calls a void instance method by its exact JNI <paramref name="signature"/>, so a
        /// <c>null</c> argument reaches Java as a real <c>null</c>. <c>AndroidJavaObject.Call</c>
        /// picks the overload from the runtime types of its arguments, and a C# <c>null</c> has
        /// none, so Unity cannot always resolve the method (and the call throws before it
        /// reaches the SDK). Arguments may be <c>null</c>, <see cref="string"/>,
        /// <see cref="bool"/>, <see cref="int"/> or <see cref="AndroidJavaObject"/>; a lone
        /// <c>null</c> (which C# passes as a null array) is one null argument. Throws when the
        /// method is missing or Java throws.
        /// </summary>
        internal static void CallVoid(AndroidJavaObject target, string method, string signature, params object[] args)
        {
            args = args ?? new object[] { null };
            var jargs = new jvalue[args.Length];
            var localRefs = new List<IntPtr>();
            try
            {
                for (var i = 0; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case null:
                            jargs[i].l = IntPtr.Zero;
                            break;
                        case string text:
                            var jstring = AndroidJNI.NewStringUTF(text);
                            localRefs.Add(jstring);
                            jargs[i].l = jstring;
                            break;
                        case bool flag:
                            jargs[i].z = flag;
                            break;
                        case int number:
                            jargs[i].i = number;
                            break;
                        case AndroidJavaObject obj:
                            jargs[i].l = obj.GetRawObject();
                            break;
                        default:
                            throw new ArgumentException("Unsupported JNI argument type: " + args[i].GetType());
                    }
                }

                var methodId = AndroidJNI.GetMethodID(target.GetRawClass(), method, signature);
                ThrowIfJavaException(method + signature);
                AndroidJNI.CallVoidMethod(target.GetRawObject(), methodId, jargs);
                ThrowIfJavaException(method + signature);
            }
            finally
            {
                foreach (var localRef in localRefs)
                {
                    AndroidJNI.DeleteLocalRef(localRef);
                }
            }
        }

        /// <summary>Clears a pending Java exception and rethrows it as a managed exception.</summary>
        private static void ThrowIfJavaException(string context)
        {
            var throwable = AndroidJNI.ExceptionOccurred();
            if (throwable == IntPtr.Zero)
            {
                return;
            }

            AndroidJNI.ExceptionClear();
            var description = "Java exception";
            try
            {
                var throwableClass = AndroidJNI.GetObjectClass(throwable);
                try
                {
                    var toString = AndroidJNI.GetMethodID(throwableClass, JniNames.Framework.toString, JniNames.Signatures.toString);
                    description = AndroidJNI.CallStringMethod(throwable, toString, new jvalue[0]);
                }
                finally
                {
                    AndroidJNI.DeleteLocalRef(throwableClass);
                }
            }
            catch (Exception)
            {
                AndroidJNI.ExceptionClear();
            }
            finally
            {
                AndroidJNI.DeleteLocalRef(throwable);
            }

            throw new InvalidOperationException("Ezoic Ads: " + context + " failed: " + description);
        }

        /// <summary>
        /// Extracts a human-readable message from an <c>EzoicError</c> (a sealed Exception
        /// subclass). Falls back to the error's simple class name, then a generic string.
        /// Must be called while the passed reference is still valid (i.e. inside the proxy).
        /// </summary>
        internal static string ErrorMessage(AndroidJavaObject error)
        {
            if (error == null)
            {
                return "unknown error";
            }

            try
            {
                var message = error.Call<string>(JniNames.EzoicError.getMessage);
                if (!string.IsNullOrEmpty(message))
                {
                    return message;
                }
            }
            catch (Exception)
            {
                // Fall through to class-name based message.
            }

            try
            {
                using (var cls = error.Call<AndroidJavaObject>(JniNames.Framework.getClass))
                {
                    return cls.Call<string>(JniNames.Framework.getSimpleName);
                }
            }
            catch (Exception)
            {
                return "unknown error";
            }
        }

        /// <summary>
        /// Returns an <c>EzoicError</c>'s numeric code (e.g. 1002 for AlreadyInitialized), or -1
        /// when it cannot be read. Must be called while the passed reference is still valid.
        /// </summary>
        internal static int ErrorCode(AndroidJavaObject error)
        {
            if (error == null)
            {
                return -1;
            }

            try
            {
                return error.Call<int>(JniNames.EzoicError.getCode);
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>Roots an object so it is not garbage collected while native code holds it.</summary>
        internal static void Retain(object handle)
        {
            if (handle == null)
            {
                return;
            }

            lock (Retained)
            {
                Retained.Add(handle);
            }
        }

        /// <summary>Releases a previously <see cref="Retain"/>ed object.</summary>
        internal static void Release(object handle)
        {
            if (handle == null)
            {
                return;
            }

            lock (Retained)
            {
                Retained.Remove(handle);
            }
        }
    }
}
#endif
