using System;

namespace UnityEngine
{
    public static class Debug
    {
        // The wrapper logs exceptions instead of throwing them; a test must not pass over one.
        public static void LogException(Exception e) => throw new InvalidOperationException("Logged by the wrapper", e);
    }
}

namespace Ezoic.Ads
{
    internal static class EzoicMainThreadDispatcher
    {
        internal static void Init() { }
        internal static void Enqueue(Action action) => action();
    }
}
