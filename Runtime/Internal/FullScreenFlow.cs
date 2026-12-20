using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Quearn.Ads.Internal
{
    /// <summary>Interstitial and rewarded ads: full screen, close after 5 s (rewarded: "Leave without your reward?").</summary>
    internal static class FullScreenFlow
    {
        const float SkipSeconds = 5f;
        const int MinGapSeconds = 60;

        static bool busy;
        static readonly Dictionary<string, float> LastShown = new Dictionary<string, float>();
        static readonly Dictionary<string, int> UnitGap = new Dictionary<string, int>();

        sealed class View
        {
            public GameObject Root;
            public CanvasGroup Group;
            public RectTransform Full;
            public Button CloseButton;
            public Text CloseLabel;
            public Text Status;
            public GameObject Confirm;
            public Text SoundLabel;
            public RawImage Poster;
        }

        sealed class Session
        {
            public bool Closed, ConfirmOpen, Earned, Muted = true;
        }

        public static void Show(string unit, bool rewarded, Action<QuearnReward> onReward, Action<QuearnShowResult> done)
        {
            Runner.Run(Run(unit, rewarded, onReward, done));
        }

        static void Finish(Action<QuearnShowResult> done, QuearnShowResult r)
        {
            try { done?.Invoke(r); } catch (Exception e) { Debug.LogException(e); }
        }

        static IEnumerator Run(string unit, bool rewarded, Action<QuearnReward> onReward, Action<QuearnShowResult> done)
        {
            var res = new QuearnShowResult();
            if (!QuearnAds.EnsureInitialized()) { res.Reason = "not_initialized"; Finish(done, res); yield break; }
            if (!UnitCheck.Valid(unit)) { res.Reason = "unknown_unit"; Finish(done, res); yield break; }
            if (busy) { res.Reason = "busy"; Finish(done, res); yield break; }

            if (!rewarded && LastShown.TryGetValue(unit, out float last))
            {
                int gap = MinGapSeconds;
                var s = QuearnAds.Settings;
                if (s != null) gap = Mathf.Max(gap, s.interstitialGapSeconds);
                if (UnitGap.TryGetValue(unit, out int unitGap)) gap = Mathf.Max(gap, unitGap);
                if (Time.realtimeSinceStartup - last < gap) { res.Reason = "capped"; Finish(done, res); yield break; }
            }

            busy = true;
            try
            {
                ServeResult sr = null;
                yield return Net.Serve(unit, null, 0, 0, null, r => sr = r);
                if (sr.Ad == null) { res.Reason = sr.Reason; Finish(done, res); yield break; }
                var ad = sr.Ad;
                // A rewarded unit answers with a reward (its test ads come as format "native" with one); any other unit has none.
                bool rewardedAd = ad.HasReward || ad.Format == "rewarded";
                if (rewarded != rewardedAd || (rewarded && !ad.HasReward)) { res.Reason = "wrong_format"; Finish(done, res); yield break; }

                // Load the media first: nothing is drawn (and no impression sent) for an ad that cannot be shown.
                Texture2D poster = null, pic = null;
                VideoPlayer vp = null;
                RenderTexture rt = null;
                GameObject vgo = null;
                if (ad.PosterUrl.Length > 0) yield return Net.Texture(ad.PosterUrl, t => poster = t);
                if (ad.IsVideo && ad.MediaUrl.Length > 0)
                {
                    vgo = new GameObject("QuearnVideo") { hideFlags = HideFlags.HideAndDontSave };
                    if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(vgo);
                    vp = vgo.AddComponent<VideoPlayer>();
                    int rw = Mathf.Clamp(ad.MediaW > 0 ? ad.MediaW : 1280, 16, 1920);
                    int rh = Mathf.Clamp(ad.MediaH > 0 ? ad.MediaH : 720, 16, 1920);
                    rt = new RenderTexture(rw, rh, 0, RenderTextureFormat.ARGB32);
                    vp.playOnAwake = false;
                    vp.source = VideoSource.Url;
                    vp.url = ad.MediaUrl;
                    vp.renderMode = VideoRenderMode.RenderTexture;
                    vp.targetTexture = rt;
                    vp.audioOutputMode = VideoAudioOutputMode.Direct;
                    vp.isLooping = rewarded;
                    vp.skipOnDrop = true;
                    vp.timeReference = VideoTimeReference.Freerun; // plays on its own clock, so a paused game does not stop it
                    bool failed = false;
                    vp.errorReceived += (p, m) => failed = true;
                    vp.Prepare();
                    float until = Time.realtimeSinceStartup + 10f;
                    while (!vp.isPrepared && !failed && Time.realtimeSinceStartup < until) yield return null;
                    if (!vp.isPrepared)
                    {
                        UnityEngine.Object.Destroy(vgo);
                        rt.Release();
                        UnityEngine.Object.Destroy(rt);
                        vp = null; vgo = null; rt = null;
                    }
                }
                else if (ad.MediaUrl.Length > 0)
                {
                    yield return Net.Texture(ad.MediaUrl, t => pic = t);
                }
                if (pic == null && vp == null && poster != null) { pic = poster; poster = null; }
                if (pic == null && vp == null)
                {
                    // Unity reads PNG and JPEG only; a GIF or WebP with no poster cannot be drawn.
                    res.Reason = "media_failed";
                    Finish(done, res);
                    yield break;
                }

                QuearnAds.BeginFullScreen();
                View v = null;
                var session = new Session();
                bool earned = false, rewardPending = false;
                float visible = 0f, played = 0f;
                try
                {
                    v = Build(ad, rewarded, pic, poster, vp, rt, session);
                    Runner.Run(Ui.FadeIn(v.Group));
                    if (vp != null)
                    {
                        if (vp.audioTrackCount > 0) vp.SetDirectAudioMute(0, true);
                        vp.Play();
                    }
                    yield return null;
                    Net.Fire(ad, "impression");
                    res.Shown = true;

                    bool viewable = false, rewardSent = false, closeEnabled = rewarded;
                    var reward = new QuearnReward(ad.RewardAmount, ad.RewardLabel, ad.RewardSeconds);
                    while (!session.Closed)
                    {
                        yield return null;
                        float dt = Time.unscaledDeltaTime;
                        bool active = Application.isFocused && !session.ConfirmOpen;
                        if (active)
                        {
                            visible += dt;
                            if (vp == null || vp.isPlaying) played += dt;
                            if (v.Poster != null && vp != null && vp.frame > 1) v.Poster.gameObject.SetActive(false);
                        }

                        if (!viewable && (vp == null ? visible : played) * 1000f >= ad.ViewableMs)
                        {
                            viewable = true;
                            Net.Fire(ad, "viewable", Mathf.RoundToInt((vp == null ? visible : played) * 1000f));
                        }

                        if (!closeEnabled && visible >= SkipSeconds) closeEnabled = true;
                        v.CloseButton.interactable = closeEnabled;
                        v.CloseLabel.text = closeEnabled ? "X" : Mathf.CeilToInt(SkipSeconds - visible).ToString();

                        if (rewarded)
                        {
                            if (earned) v.Status.text = "Reward earned";
                            else if (rewardPending) v.Status.text = "Reward on its way...";
                            else v.Status.text = "Reward in " + Mathf.Max(0, Mathf.CeilToInt(ad.RewardSeconds - played)) + " s";

                            if (!rewardSent && played >= ad.RewardSeconds)
                            {
                                rewardSent = true;
                                rewardPending = true;
                                int ms = Mathf.RoundToInt(played * 1000f);
                                Runner.Run(Net.Event(ad, "reward", ms, a =>
                                {
                                    rewardPending = false;
                                    // Grant only when quearn.com says rewarded: true.
                                    if (!a.Rewarded || earned) return;
                                    earned = true;
                                    session.Earned = true;
                                    res.Rewarded = true;
                                    res.Reward = reward;
                                    try { onReward?.Invoke(reward); } catch (Exception e) { Debug.LogException(e); }
                                }));
                            }
                        }
                    }

                    // A reward answer still on its way is waited for, so a quick close never loses it.
                    float waitUntil = Time.realtimeSinceStartup + 3f;
                    while (rewardPending && Time.realtimeSinceStartup < waitUntil) yield return null;
                }
                finally
                {
                    if (vp != null) { vp.Stop(); }
                    if (vgo != null) UnityEngine.Object.Destroy(vgo);
                    if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
                    if (pic != null) UnityEngine.Object.Destroy(pic);
                    if (poster != null) UnityEngine.Object.Destroy(poster);
                    if (v != null) Ui.Destroy(v.Root);
                    QuearnAds.EndFullScreen();
                    LastShown[unit] = Time.realtimeSinceStartup;
                    UnitGap[unit] = ad.MinGapSec;
                }
                Finish(done, res);
            }
            finally
            {
                busy = false;
            }
        }

        static View Build(Ad ad, bool rewarded, Texture2D pic, Texture2D poster, VideoPlayer vp, RenderTexture rt, Session session)
        {
            var v = new View();
            v.Root = Ui.NewCanvas("QuearnFullScreenAd", 32000, out v.Full, out var safe, out v.Group);
            var bg = Ui.Box(v.Full, "Backdrop", Color.black, true);
            Ui.Stretch(bg.rectTransform);
            bg.transform.SetAsFirstSibling();

            // Media, fitted inside its area and never cropped.
            var holder = Ui.Child(safe, "Media");
            Ui.Anchor(holder, new Vector2(0.03f, 0.25f), new Vector2(0.97f, 0.9f));
            Texture main = vp != null ? (Texture)rt : pic;
            var media = Ui.Picture(holder, "Picture", false);
            media.texture = main;
            float aspect = 16f / 9f;
            if (vp != null && vp.width > 0 && vp.height > 0) aspect = (float)vp.width / vp.height;
            else if (pic != null && pic.height > 0) aspect = (float)pic.width / pic.height;
            var fit = media.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = aspect;
            if (poster != null && vp != null)
            {
                v.Poster = Ui.Picture(holder, "Poster", false);
                v.Poster.texture = poster;
                var pf = v.Poster.gameObject.AddComponent<AspectRatioFitter>();
                pf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                pf.aspectRatio = poster.height > 0 ? (float)poster.width / poster.height : aspect;
            }
            Ui.Hit(holder, "Hit", () => Runner.Run(Net.Click(ad)));

            if (vp != null)
            {
                Ui.MakeButton(holder, "Sound", rewarded ? "Sound on" : "Sound off", 11, Ui.Dim, Color.white, () =>
                {
                    session.Muted = !session.Muted;
                    if (vp.audioTrackCount > 0) vp.SetDirectAudioMute(0, session.Muted);
                    v.SoundLabel.text = session.Muted ? "Sound off" : "Sound on";
                }, out v.SoundLabel);
                var sound = (RectTransform)v.SoundLabel.transform.parent;
                sound.anchorMin = sound.anchorMax = new Vector2(1, 0);
                sound.pivot = new Vector2(1, 0);
                sound.sizeDelta = new Vector2(78, 26);
                sound.anchoredPosition = new Vector2(-6, 6);
                // Rewarded ads play with sound; interstitials start muted.
                session.Muted = !rewarded;
                v.SoundLabel.text = session.Muted ? "Sound off" : "Sound on";
            }

            // Top bar: "Ad" label, reward status, close.
            var top = Ui.Child(safe, "Top");
            Ui.Anchor(top, new Vector2(0, 1), new Vector2(1, 1));
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(0, 48);
            top.anchoredPosition = Vector2.zero;
            Ui.AdLabel(top);
            v.Status = Ui.Label(top, "Status", "", 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Anchor(v.Status.rectTransform, new Vector2(0.15f, 0), new Vector2(0.85f, 1));
            var close = Ui.MakeButton(top, "Close", rewarded ? "X" : "5", 18, Ui.Dim, Color.white, () => OnClose(v, vp, rewarded, session, ad), out v.CloseLabel);
            v.CloseButton = close;
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1, 0.5f);
            crt.pivot = new Vector2(1, 0.5f);
            crt.sizeDelta = new Vector2(40, 40);
            crt.anchoredPosition = new Vector2(-4, 0);

            // Bottom: headline, advertiser, button, "Ads by Quearn".
            var head = Ui.Label(safe, "Headline", ad.Headline, 18, Color.white, TextAnchor.LowerCenter, FontStyle.Bold);
            Ui.Anchor(head.rectTransform, new Vector2(0.05f, 0.15f), new Vector2(0.95f, 0.24f));
            var cta = Ui.MakeButton(safe, "Cta", string.IsNullOrEmpty(ad.Cta) ? "Learn more" : ad.Cta, 16, Ui.Accent, Color.white,
                () => Runner.Run(Net.Click(ad)), out _);
            Ui.Anchor((RectTransform)cta.transform, new Vector2(0.2f, 0.06f), new Vector2(0.8f, 0.14f));
            Ui.AboutLink(safe, () => Net.OpenAbout(ad), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), 10, 96, 18);

            // "Leave without your reward?" (rewarded only).
            var panel = Ui.Box(v.Full, "Confirm", Ui.Dim, true);
            Ui.Stretch(panel.rectTransform);
            v.Confirm = panel.gameObject;
            var card = Ui.Box(panel.transform, "Card", Ui.Paper, true);
            var cr = card.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(280, 150);
            var q = Ui.Label(card.transform, "Question", "Leave without your reward?", 18, Ui.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Anchor(q.rectTransform, new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.95f));
            var keep = Ui.MakeButton(card.transform, "Keep", "Keep watching", 14, Ui.Accent, Color.white, () => OnKeep(v, vp, session), out _);
            Ui.Anchor((RectTransform)keep.transform, new Vector2(0.06f, 0.1f), new Vector2(0.52f, 0.42f));
            var leave = Ui.MakeButton(card.transform, "Leave", "Leave", 14, new Color(0.85f, 0.86f, 0.9f), Ui.Ink, () => session.Closed = true, out _);
            Ui.Anchor((RectTransform)leave.transform, new Vector2(0.56f, 0.1f), new Vector2(0.94f, 0.42f));
            v.Confirm.SetActive(false);
            return v;
        }

        static void OnClose(View v, VideoPlayer vp, bool rewarded, Session session, Ad ad)
        {
            // An early close on a rewarded ad asks first; once the reward is earned (the label says so) it just closes.
            if (rewarded && !session.Earned)
            {
                session.ConfirmOpen = true;
                v.Confirm.SetActive(true);
                if (vp != null && vp.isPlaying) vp.Pause();
                return;
            }
            session.Closed = true;
        }

        static void OnKeep(View v, VideoPlayer vp, Session session)
        {
            session.ConfirmOpen = false;
            v.Confirm.SetActive(false);
            if (vp != null && vp.isPrepared) vp.Play();
        }
    }
}
