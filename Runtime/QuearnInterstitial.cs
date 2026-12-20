using System;
using System.Threading.Tasks;
using Quearn.Ads.Internal;

namespace Quearn.Ads
{
    /// <summary>A full-screen ad for natural pauses (between levels). Close button after 5 seconds.</summary>
    public static class QuearnInterstitial
    {
        /// <summary>
        /// Shows an interstitial when one is ready and it is not too soon after the last one (at least 60 seconds
        /// apart). <paramref name="onClosed"/> runs every time, with or without an ad, so your game never gets stuck.
        /// </summary>
        public static void Show(string unit, Action onClosed = null, Action<string> onFailed = null)
        {
            Run(unit, r =>
            {
                if (!r.Shown) onFailed?.Invoke(r.Reason);
                onClosed?.Invoke();
            });
        }

        public static Task<QuearnShowResult> ShowAsync(string unit)
        {
            var tcs = new TaskCompletionSource<QuearnShowResult>();
            Run(unit, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        static void Run(string unit, Action<QuearnShowResult> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge.Show("interstitial", unit, null, done);
#else
            FullScreenFlow.Show(unit, false, null, done);
#endif
        }
    }
}
