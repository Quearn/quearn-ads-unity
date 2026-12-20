using System;
using System.Threading.Tasks;
using Quearn.Ads.Internal;

namespace Quearn.Ads
{
    /// <summary>A video the player chooses to watch for a reward. The reward is given only when quearn.com confirms it.</summary>
    public static class QuearnRewarded
    {
        /// <summary>
        /// <paramref name="onReward"/> runs once, only after the ad played for the unit's time and quearn.com confirmed it.
        /// Leaving early asks "Leave without your reward?" and gives nothing. <paramref name="onClosed"/> runs every time.
        /// </summary>
        public static void Show(string unit, Action<QuearnReward> onReward, Action onClosed = null, Action<string> onFailed = null)
        {
            Run(unit, onReward, r =>
            {
                if (!r.Shown) onFailed?.Invoke(r.Reason);
                onClosed?.Invoke();
            });
        }

        /// <summary>Completes when the ad closes. Check <see cref="QuearnShowResult.Rewarded"/> before you grant anything.</summary>
        public static Task<QuearnShowResult> ShowAsync(string unit)
        {
            var tcs = new TaskCompletionSource<QuearnShowResult>();
            Run(unit, null, r => tcs.TrySetResult(r));
            return tcs.Task;
        }

        static void Run(string unit, Action<QuearnReward> onReward, Action<QuearnShowResult> done)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLBridge.Show("rewarded", unit, onReward, done);
#else
            FullScreenFlow.Show(unit, true, onReward, done);
#endif
        }
    }
}
