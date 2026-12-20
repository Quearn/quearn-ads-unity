using System;
using UnityEngine;

namespace Quearn.Ads
{
    /// <summary>Banner sizes, in dp. They match the sizes you can pick for a banner unit in your publisher account.</summary>
    public enum QuearnAdSize
    {
        Banner320x50,
        Banner320x100,
        Banner300x250,
        Banner728x90,
        Banner300x600,
        Banner970x250,
    }

    public enum QuearnBannerPosition
    {
        Bottom,
        Top,
    }

    /// <summary>The reward a rewarded unit pays out (set on the unit in your publisher account).</summary>
    public readonly struct QuearnReward
    {
        public readonly int Amount;
        public readonly string Label;
        public readonly int Seconds;

        public QuearnReward(int amount, string label, int seconds)
        {
            Amount = amount;
            Label = label ?? "";
            Seconds = seconds;
        }
    }

    /// <summary>What happened to one show call. Returned by every ShowAsync.</summary>
    public sealed class QuearnShowResult
    {
        /// <summary>An ad was put on screen.</summary>
        public bool Shown;
        /// <summary>The reward was confirmed by quearn.com (rewarded units only).</summary>
        public bool Rewarded;
        public QuearnReward Reward;
        /// <summary>Why nothing was shown: no_fill, capped, slow_down, network_error, not_initialized, unknown_unit, ... Empty when shown.</summary>
        public string Reason = "";
    }

    /// <summary>Picks the ad unit id for the platform the game runs on (one unit per platform).</summary>
    public static class QuearnUnit
    {
        public static string Select(string android = null, string ios = null, string webgl = null)
        {
            string pick;
#if UNITY_EDITOR
            // The Editor serves test ads for the store platform of the build target; WebGL builds fall back to Android.
            switch (UnityEditor.EditorUserBuildSettings.activeBuildTarget)
            {
                case UnityEditor.BuildTarget.iOS: pick = Or(ios, android); break;
                case UnityEditor.BuildTarget.WebGL: pick = Or(webgl, Or(android, ios)); break;
                default: pick = Or(android, ios); break;
            }
#elif UNITY_ANDROID
            pick = Or(android, null);
#elif UNITY_IOS
            pick = Or(ios, null);
#elif UNITY_WEBGL
            pick = Or(webgl, null);
#else
            pick = Or(android, Or(ios, webgl));
#endif
            return pick ?? "";
        }

        static string Or(string a, string b) => string.IsNullOrWhiteSpace(a) ? (string.IsNullOrWhiteSpace(b) ? null : b.Trim()) : a.Trim();
    }
}
