using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Quearn.Ads.Internal
{
    internal sealed class ServeResult
    {
        public Ad Ad;
        public string Reason = "";
        public int RetryAfter;
    }

    internal sealed class EventAnswer
    {
        public bool Ok;
        public bool Rewarded;
        public string Url = "";
    }

    internal static class Net
    {
        const string Base = "https://quearn.com/api/net/v1/";
        const int TimeoutSec = 10;

        static float slowUntil;

        static UnityWebRequest Post(string url, string json)
        {
            var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            var upload = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "text/plain;charset=UTF-8" };
            req.uploadHandler = upload;
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "text/plain;charset=UTF-8");
            // The default Unity agent contains "libcurl" and is refused; send a full device agent on serve and on every event.
            req.SetRequestHeader("User-Agent", UserAgent.Value);
            req.timeout = TimeoutSec;
            return req;
        }

        static string ServeBody(string unit, string size, int width, int height, ICollection<string> exclude)
        {
            var sb = new StringBuilder(256);
            sb.Append("{\"unit\":\"").Append(MiniJson.Esc(unit)).Append('"');
            sb.Append(",\"platform\":\"").Append(Platform.Current).Append('"');
            sb.Append(",\"sdk\":\"").Append(QuearnAds.SdkName).Append('"');
            sb.Append(",\"bundle\":\"").Append(MiniJson.Esc(Platform.Bundle)).Append('"');
            if (!string.IsNullOrEmpty(size)) sb.Append(",\"size\":\"").Append(size).Append('"');
            if (width > 0 && height > 0) sb.Append(",\"width\":").Append(Num.I(width)).Append(",\"height\":").Append(Num.I(height));
            string viewer = QuearnAds.ViewerId();
            if (viewer != null) sb.Append(",\"viewer\":\"").Append(viewer).Append('"');
            var c = QuearnAds.Consent;
            sb.Append(",\"consent\":{");
            bool first = true;
            void Sep() { if (!first) sb.Append(','); first = false; }
            if (c.Gdpr.HasValue) { Sep(); sb.Append("\"gdpr\":").Append(c.Gdpr.Value ? "true" : "false"); }
            if (!string.IsNullOrEmpty(c.Tcf)) { Sep(); sb.Append("\"tcf\":\"").Append(MiniJson.Esc(c.Tcf)).Append('"'); }
            if (!string.IsNullOrEmpty(c.Usp)) { Sep(); sb.Append("\"usp\":\"").Append(MiniJson.Esc(c.Usp)).Append('"'); }
            if (c.Storage.HasValue) { Sep(); sb.Append("\"storage\":").Append(c.Storage.Value ? "true" : "false"); }
            sb.Append('}');
            if (exclude != null && exclude.Count > 0)
            {
                sb.Append(",\"exclude\":[");
                int n = 0;
                foreach (var id in exclude)
                {
                    if (n >= 12) break;
                    if (n++ > 0) sb.Append(',');
                    sb.Append('"').Append(MiniJson.Esc(id)).Append('"');
                }
                sb.Append(']');
            }
            string tag = LangTag(Application.systemLanguage);
            if (tag != null) sb.Append(",\"lang\":\"").Append(tag).Append('"');
            sb.Append(",\"test\":").Append(QuearnAds.TestMode ? "true" : "false");
            sb.Append('}');
            return sb.ToString();
        }

        static string LangTag(SystemLanguage l)
        {
            switch (l)
            {
                case SystemLanguage.English: return "en";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Vietnamese: return "vi";
                default: return null;
            }
        }

        public static IEnumerator Serve(string unit, string size, int width, int height, ICollection<string> exclude, Action<ServeResult> done)
        {
            var result = new ServeResult();
            if (!QuearnAds.Consent.AdsAllowed) { result.Reason = "ads_not_allowed"; done(result); yield break; }
            if (Time.realtimeSinceStartup < slowUntil)
            {
                result.Reason = "slow_down";
                result.RetryAfter = Mathf.CeilToInt(slowUntil - Time.realtimeSinceStartup);
                done(result);
                yield break;
            }
            using (var req = Post(Base + "serve/", ServeBody(unit, size, width, height, exclude)))
            {
                yield return req.SendWebRequest();
                var body = req.downloadHandler != null ? MiniJson.ParseObject(req.downloadHandler.text) : null;
                if (req.responseCode == 429)
                {
                    int wait = body != null ? (int)MiniJson.Num(body, "retryAfter", 30) : 30;
                    slowUntil = Time.realtimeSinceStartup + Mathf.Max(5, wait);
                    result.Reason = "slow_down";
                    result.RetryAfter = Mathf.Max(5, wait);
                }
                else if (body == null || req.result == UnityWebRequest.Result.ConnectionError)
                {
                    result.Reason = "network_error";
                }
                else
                {
                    result.Ad = Ad.Parse(MiniJson.Obj(body, "ad"));
                    if (result.Ad == null) result.Reason = MiniJson.Str(body, "reason", "no_fill");
                }
            }
            done(result);
        }

        /// <summary>Sends one event. <paramref name="done"/> may be null (impression and viewable need no answer).</summary>
        public static IEnumerator Event(Ad ad, string type, int ms, Action<EventAnswer> done)
        {
            var answer = new EventAnswer();
            string json = "{\"token\":\"" + MiniJson.Esc(ad.Token) + "\",\"type\":\"" + type + "\"" + (ms > 0 ? ",\"ms\":" + Num.I(ms) : "") + "}";
            using (var req = Post(Base + "event/", json))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var body = MiniJson.ParseObject(req.downloadHandler.text);
                    answer.Ok = MiniJson.Bool(body, "ok");
                    answer.Rewarded = MiniJson.Bool(body, "rewarded");
                    answer.Url = MiniJson.Str(body, "url");
                }
            }
            done?.Invoke(answer);
        }

        public static void Fire(Ad ad, string type, int ms = 0) => Runner.Run(Event(ad, type, ms, null));

        /// <summary>Downloads a picture. Calls back with null when it cannot be decoded (Unity reads PNG and JPEG).</summary>
        public static IEnumerator Texture(string url, Action<Texture2D> done)
        {
            if (!Ad.IsHttps(url)) { done(null); yield break; }
            using (var req = UnityWebRequestTexture.GetTexture(url, true))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                Texture2D tex = null;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try { tex = DownloadHandlerTexture.GetContent(req); } catch (Exception) { tex = null; }
                }
                done(tex);
            }
        }

        /// <summary>
        /// Opens the destination: sends the click event and opens the returned url; if that answer takes longer than
        /// 2.5 s, opens the click link instead (it redirects to the same page).
        /// </summary>
        public static IEnumerator Click(Ad ad)
        {
            bool answered = false;
            string url = "";
            Runner.Run(Event(ad, "click", 0, a => { answered = true; url = a.Url; }));
            float until = Time.realtimeSinceStartup + 2.5f;
            while (!answered && Time.realtimeSinceStartup < until) yield return null;
            string target = Ad.IsHttps(url) || (url ?? "").StartsWith("http://") ? url : ad.Click;
            if (Ad.IsHttps(target) || target.StartsWith("http://")) Application.OpenURL(target);
        }

        public static void OpenAbout(Ad ad)
        {
            if (Ad.IsHttps(ad.About)) Application.OpenURL(ad.About);
        }
    }
}
