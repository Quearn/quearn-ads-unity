using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Quearn.Ads.Internal
{
    /// <summary>One banner at a time: top or bottom of the safe area, refreshed every 60 s while it is shown.</summary>
    internal static class BannerFlow
    {
        const float RefreshSeconds = 60f;
        const float NoFillSeconds = 30f;

        static int generation;
        static Coroutine routine;
        static GameObject view;
        static Texture2D texture;

        // Answers that will not change by asking again: stop and report them.
        internal static bool IsFinal(string reason)
        {
            switch (reason)
            {
                case "unknown_unit": case "unit_paused": case "property_off": case "publisher_off": case "wrong_site":
                case "wrong_app": case "wrong_format": case "blocked": case "network_off": case "property_pending":
                case "bad_request": case "ads_not_allowed":
                    return true;
                default:
                    return false;
            }
        }

        internal static string Wire(QuearnAdSize s)
        {
            switch (s)
            {
                case QuearnAdSize.Banner320x100: return "320x100";
                case QuearnAdSize.Banner300x250: return "300x250";
                case QuearnAdSize.Banner728x90: return "728x90";
                case QuearnAdSize.Banner300x600: return "300x600";
                case QuearnAdSize.Banner970x250: return "970x250";
                default: return "320x50";
            }
        }

        public static void Show(string unit, QuearnAdSize size, QuearnBannerPosition position, Action<QuearnShowResult> first)
        {
            Hide();
            if (!QuearnAds.EnsureInitialized()) { first?.Invoke(new QuearnShowResult { Reason = "not_initialized" }); return; }
            if (!UnitCheck.Valid(unit)) { first?.Invoke(new QuearnShowResult { Reason = "unknown_unit" }); return; }
            int gen = ++generation;
            routine = Runner.Run(Loop(unit, size, position, first, gen));
        }

        public static void Hide()
        {
            generation++;
            Runner.Stop(routine);
            routine = null;
            Clear();
        }

        static void Clear()
        {
            Ui.Destroy(view);
            view = null;
            if (texture != null) { UnityEngine.Object.Destroy(texture); texture = null; }
        }

        static IEnumerator Loop(string unit, QuearnAdSize size, QuearnBannerPosition position, Action<QuearnShowResult> first, int gen)
        {
            var seen = new List<string>();
            bool reported = false;
            string wire = Wire(size);
            var parts = wire.Split('x');
            int w = int.Parse(parts[0]), h = int.Parse(parts[1]);

            void Report(QuearnShowResult r)
            {
                if (reported) return;
                reported = true;
                try { first?.Invoke(r); } catch (Exception e) { Debug.LogException(e); }
            }

            while (gen == generation)
            {
                ServeResult sr = null;
                yield return Net.Serve(unit, wire, w, h, seen, r => sr = r);
                if (gen != generation) yield break;

                if (sr.Ad == null)
                {
                    Report(new QuearnShowResult { Reason = sr.Reason });
                    if (IsFinal(sr.Reason)) yield break;
                    float wait = sr.Reason == "slow_down" && sr.RetryAfter > 0 ? sr.RetryAfter : NoFillSeconds;
                    yield return new WaitForSecondsRealtime(wait);
                    continue;
                }

                var ad = sr.Ad;
                bool picture = ad.MediaUrl.Length > 0 && (ad.Format == "banner" || ad.Format == "image" || ad.Format == "animated");
                Texture2D tex = null;
                if (picture)
                {
                    yield return Net.Texture(ad.MediaUrl, t => tex = t);
                    if (gen != generation) { if (tex != null) UnityEngine.Object.Destroy(tex); yield break; }
                    if (tex == null)
                    {
                        // Unity cannot read this picture type (for example a GIF): ask again later, with this ad skipped.
                        seen.Add(ad.Id);
                        Report(new QuearnShowResult { Reason = "media_failed" });
                        yield return new WaitForSecondsRealtime(NoFillSeconds);
                        continue;
                    }
                }

                Clear();
                texture = tex;
                view = Draw(ad, tex, w, h, position, gen);
                seen.Add(ad.Id);
                if (seen.Count > 12) seen.RemoveAt(0);
                Runner.Run(Ui.FadeIn(view.GetComponent<CanvasGroup>()));
                yield return null;
                Net.Fire(ad, "impression");
                Report(new QuearnShowResult { Shown = true });

                // Only time on screen counts: a paused or backgrounded game neither refreshes nor counts as viewable.
                float visible = 0f;
                bool viewable = false;
                while (visible < RefreshSeconds)
                {
                    yield return null;
                    if (gen != generation) yield break;
                    if (!Application.isFocused) continue;
                    visible += Time.unscaledDeltaTime;
                    if (!viewable && visible * 1000f >= ad.ViewableMs)
                    {
                        viewable = true;
                        Net.Fire(ad, "viewable", Mathf.RoundToInt(visible * 1000f));
                    }
                }
            }
        }

        static GameObject Draw(Ad ad, Texture2D tex, int w, int h, QuearnBannerPosition position, int gen)
        {
            var go = Ui.NewCanvas("QuearnBanner", 30000, out _, out var safe, out _);
            bool top = position == QuearnBannerPosition.Top;
            var box = Ui.Child(safe, "Banner");
            float y = top ? 1f : 0f;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, y);
            box.pivot = new Vector2(0.5f, y);
            box.sizeDelta = new Vector2(w, h);
            box.anchoredPosition = Vector2.zero;
            float availableDp = Screen.safeArea.width / Ui.DpScale();
            float fit = Mathf.Min(1f, availableDp / w);
            box.localScale = new Vector3(fit, fit, 1f);

            if (tex != null)
            {
                var pic = Ui.Picture(box, "Picture", true);
                Ui.Stretch(pic.rectTransform);
                pic.texture = tex;
                Ui.Hit(box, "Hit", () => Runner.Run(Net.Click(ad)));
            }
            else
            {
                // Text bar for native and anchor ads: headline, advertiser and a button.
                var bg = Ui.Box(box, "Bar", Ui.Ink, true);
                Ui.Stretch(bg.rectTransform);
                float pad = 8f;
                var head = Ui.Label(box, "Headline", ad.Headline, Mathf.Clamp(h / 4, 11, 16), Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Anchor(head.rectTransform, new Vector2(0, 0.3f), new Vector2(0.72f, 0.9f));
                head.rectTransform.offsetMin = new Vector2(pad + 22f, 0);
                var who = Ui.Label(box, "Advertiser", ad.AdvertiserName, 10, new Color(1, 1, 1, 0.65f), TextAnchor.MiddleLeft);
                Ui.Anchor(who.rectTransform, new Vector2(0, 0.08f), new Vector2(0.72f, 0.34f));
                who.rectTransform.offsetMin = new Vector2(pad + 22f, 0);
                var cta = Ui.MakeButton(box, "Cta", string.IsNullOrEmpty(ad.Cta) ? "Learn more" : ad.Cta, 12, Ui.Accent, Color.white,
                    () => Runner.Run(Net.Click(ad)), out _);
                Ui.Anchor((RectTransform)cta.transform, new Vector2(0.74f, 0.2f), new Vector2(0.98f, 0.8f));
                Ui.Hit(box, "Hit", () => Runner.Run(Net.Click(ad))).transform.SetAsFirstSibling();
                bg.transform.SetAsFirstSibling();
            }

            Ui.AdLabel(box);
            Ui.AboutLink(box, () => Net.OpenAbout(ad), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-2, 2), 8, 62, 12);
            return go;
        }
    }

    internal static class UnitCheck
    {
        static readonly System.Text.RegularExpressions.Regex UnitRe = new System.Text.RegularExpressions.Regex(@"^(qpub-\d{16})/\d{10}$");

        public static bool Valid(string unit)
        {
            var m = UnitRe.Match(unit ?? "");
            if (!m.Success) { QuearnAds.Warn("Unit id \"" + unit + "\" is not valid. It looks like qpub-4821930475610283/1938475602."); return false; }
            if (QuearnAds.PublisherId.Length > 0 && m.Groups[1].Value != QuearnAds.PublisherId)
                QuearnAds.Warn("Unit " + unit + " belongs to a different publisher than " + QuearnAds.PublisherId + ".");
            return true;
        }
    }
}
