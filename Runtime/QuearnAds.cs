using System;
using System.Text.RegularExpressions;
using Quearn.Ads.Internal;
using UnityEngine;

namespace Quearn.Ads
{
    /// <summary>
    /// Start here: <c>QuearnAds.Initialize("qpub-…")</c> (or fill in Quearn → Ads Settings and skip the call).
    /// Then use <see cref="QuearnBanner"/>, <see cref="QuearnInterstitial"/> and <see cref="QuearnRewarded"/>.
    /// </summary>
    public static class QuearnAds
    {
        public const string SdkVersion = "1.0.1";
        public const string SdkName = "unity-" + SdkVersion;

        static readonly Regex PublisherRe = new Regex(@"^qpub-\d{16}$");

        static QuearnSettings settings;
        static bool? testOverride;
        static bool? reduceMotionOverride;
        static int fullScreenDepth;
        static float savedTimeScale = 1f;
        static bool savedAudioPause;

        public static bool IsInitialized { get; private set; }
        public static string PublisherId { get; private set; } = "";

        /// <summary>Runs when a full-screen ad is about to show. Set it to pause your game your own way; the default pauses time and audio.</summary>
        public static Action BeforeAd;

        /// <summary>Runs after a full-screen ad closes. Set it together with <see cref="BeforeAd"/>.</summary>
        public static Action AfterAd;

        /// <summary>
        /// Test ads are never counted or paid. On by default in the Editor and in Development Builds. Set true or false
        /// to override; set null to go back to the default.
        /// </summary>
        public static bool? TestModeOverride
        {
            get => testOverride;
            set => testOverride = value;
        }

        public static bool TestMode =>
            testOverride ?? (Application.isEditor || Debug.isDebugBuild || (Settings != null && Settings.testMode));

        /// <summary>Quearn's own switch for ad animations. It never reads the device setting.</summary>
        public static bool ReduceMotion
        {
            get => reduceMotionOverride ?? (Settings != null && Settings.reduceMotion);
            set => reduceMotionOverride = value;
        }

        /// <summary>Games made for children: no viewer id is kept and none is sent.</summary>
        public static bool ChildDirected { get; set; }

        internal static QuearnSettings Settings => settings != null ? settings : (settings = QuearnSettings.Load());

        internal static Consent Consent = new Consent();

        /// <summary>Call once at start-up. With no id, the id from Quearn → Ads Settings is used.</summary>
        public static bool Initialize(string publisherId = null, bool? testMode = null, bool? reduceMotion = null)
        {
            string id = (publisherId ?? "").Trim();
            if (id.Length == 0 && Settings != null) id = (Settings.publisherId ?? "").Trim();
            if (!PublisherRe.IsMatch(id))
            {
                Warn("Publisher id \"" + id + "\" is not valid. It looks like qpub-4821930475610283 (publisher account → Settings).");
                return false;
            }
            PublisherId = id;
            if (testMode.HasValue) testOverride = testMode;
            if (reduceMotion.HasValue) reduceMotionOverride = reduceMotion;
            if (Settings != null && Settings.childDirected) ChildDirected = true;
            if (!IsInitialized) Internal.Runner.Ensure();
            IsInitialized = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            Internal.WebGLBridge.Init(PublisherId, TestMode, ReduceMotion);
#endif
            return true;
        }

        /// <summary>
        /// Tell Quearn what your player agreed to. <paramref name="storage"/> false means no viewer id is kept.
        /// <paramref name="adsAllowed"/> false stops all ad requests.
        /// </summary>
        public static void SetConsent(bool? gdpr = null, string tcf = null, string usp = null, bool? storage = null, bool adsAllowed = true)
        {
            if (gdpr.HasValue) Consent.Gdpr = gdpr;
            if (tcf != null) Consent.Tcf = tcf.Length > 2000 ? tcf.Substring(0, 2000) : tcf;
            if (usp != null) Consent.Usp = usp.Length > 16 ? usp.Substring(0, 16) : usp;
            if (storage.HasValue) Consent.Storage = storage;
            Consent.AdsAllowed = adsAllowed;
#if UNITY_WEBGL && !UNITY_EDITOR
            Internal.WebGLBridge.SetConsent(Consent);
#endif
        }

        /// <summary>Starts from the settings asset when the game never called Initialize.</summary>
        internal static bool EnsureInitialized()
        {
            if (IsInitialized) return true;
            return Initialize();
        }

        internal static void Warn(string message) => Debug.LogWarning("[Quearn Ads] " + message);

        // Full-screen ads pause the game; nested calls are counted so the state is restored exactly once.
        internal static void BeginFullScreen()
        {
            if (fullScreenDepth++ > 0) return;
            try
            {
                if (BeforeAd != null) { BeforeAd(); return; }
            }
            catch (Exception e) { Debug.LogException(e); }
            savedTimeScale = Time.timeScale;
            savedAudioPause = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        internal static void EndFullScreen()
        {
            if (fullScreenDepth == 0) return;
            if (--fullScreenDepth > 0) return;
            try
            {
                if (AfterAd != null) { AfterAd(); return; }
            }
            catch (Exception e) { Debug.LogException(e); }
            Time.timeScale = savedTimeScale;
            AudioListener.pause = savedAudioPause;
        }

        /// <summary>A random id for this install, kept only when the player has not refused storage and the game is not for children.</summary>
        internal static string ViewerId()
        {
            if (ChildDirected || Consent.Storage == false) return null;
            const string key = "quearn.viewer";
            string v = PlayerPrefs.GetString(key, "");
            if (v.Length < 8)
            {
                v = Guid.NewGuid().ToString("N").Substring(0, 20);
                PlayerPrefs.SetString(key, v);
            }
            return v;
        }
    }

    internal sealed class Consent
    {
        public bool? Gdpr;
        public string Tcf;
        public string Usp;
        public bool? Storage;
        public bool AdsAllowed = true;
    }
}
