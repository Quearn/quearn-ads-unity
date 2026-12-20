using UnityEngine;

namespace Quearn.Ads
{
    /// <summary>
    /// Written by the "Quearn → Ads Settings" window to Assets/Resources/QuearnAdsSettings.asset and read at start-up.
    /// </summary>
    public sealed class QuearnSettings : ScriptableObject
    {
        public const string ResourceName = "QuearnAdsSettings";

        [Tooltip("Your publisher id, like qpub-4821930475610283 (publisher account → Settings).")]
        public string publisherId = "";

        [Tooltip("Always ask for test ads. Test ads are also used in the Editor and in Development Builds.")]
        public bool testMode = false;

        [Tooltip("Plays no fade or slide animations on ads. This is Quearn's own switch; it does not read the device setting.")]
        public bool reduceMotion = false;

        [Tooltip("Turn on for games made for children: no viewer id is kept.")]
        public bool childDirected = false;

        [Tooltip("Least seconds between two interstitials (60 or more).")]
        public int interstitialGapSeconds = 60;

        internal static QuearnSettings Load() => Resources.Load<QuearnSettings>(ResourceName);
    }
}
