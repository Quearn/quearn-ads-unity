using System;
using System.Threading.Tasks;
using Quearn.Ads.Internal;

namespace Quearn.Ads
{
    /// <summary>One banner at the top or bottom of the screen, refreshed every 60 seconds while it is shown.</summary>
    public static class QuearnBanner
    {
        /// <summary>
        /// Shows a banner. <paramref name="onFailed"/> gets the reason (no_fill, slow_down, ...) when the first request
        /// returns nothing; the banner keeps trying on its own unless the reason is final (a paused unit, say).
        /// </summary>
        public static void Show(string unit, QuearnAdSize size = QuearnAdSize.Banner320x50, QuearnBannerPosition position = QuearnBannerPosition.Bottom,
            Action onShown = null, Action<string> onFailed = null)
        {
            Run(unit, size, position, r =>
            {
                if (r.Shown) onShown?.Invoke();
                else onFailed?.Invoke(r.Reason);
            });
        }

        /// <summary>Completes when the first ad is on screen, or the first request came back empty.</summary>
        public static Task<QuearnShowResult> ShowAsync(string unit, QuearnAdSize size = QuearnAdSize.Banner320x50,
            QuearnBannerPosition position = QuearnBannerPosition.Bottom)
        {
            var tcs = new TaskCompletionSource<QuearnShowResult>();
            Run(unit, size, position, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        public static void Hide()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge.HideBanner();
#else
            BannerFlow.Hide();
#endif
        }

        static void Run(string unit, QuearnAdSize size, QuearnBannerPosition position, Action<QuearnShowResult> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge.ShowBanner(unit, BannerFlow.Wire(size), position, done);
#else
            BannerFlow.Show(unit, size, position, done);
#endif
        }
    }
}
