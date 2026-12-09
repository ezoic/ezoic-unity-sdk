namespace Ezoic.Ads
{
    /// <summary>
    /// Numeric codes of the native <c>EzoicError</c> values this package reacts to. Pure C#, so
    /// the unit tests compile it without Unity.
    /// </summary>
    internal static class EzoicErrorCodes
    {
        /// <summary>
        /// <c>EzoicError.LoadInProgress</c> / <c>.loadInProgress</c> (native 1.28.0+): another
        /// <c>loadAd()</c> was called while a load was in flight. The native SDK reports it
        /// asynchronously through the load-failed callback, while the load already in flight
        /// still reports its own result.
        /// </summary>
        internal const int LoadInProgress = 3007;

        /// <summary>
        /// Whether a banner load failure with this code should reach <c>OnLoadFailed</c>.
        /// <see cref="LoadInProgress"/> is not a failure of the banner: the running load
        /// reports its own result, so it is dropped (no event, no collapse, no teardown).
        /// </summary>
        internal static bool IsReportedLoadFailure(int code) => code != LoadInProgress;
    }
}
