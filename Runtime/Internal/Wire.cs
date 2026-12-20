using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Quearn.Ads.Internal
{
    /// <summary>One ad as the serve endpoint describes it (docs: publisher-network-contract §5.1).</summary>
    internal sealed class Ad
    {
        public string Id = "", Token = "", Format = "", Headline = "", Body = "", Cta = "", AdvertiserName = "";
        public string MediaUrl = "", MediaMime = "", PosterUrl = "", Click = "", About = "https://quearn.com/advertise/";
        public int MediaW, MediaH, SizeW, SizeH, MinGapSec;
        public float ViewableArea = 0.5f;
        public int ViewableMs = 1000;
        public bool HasReward;
        public int RewardSeconds, RewardAmount;
        public string RewardLabel = "";
        public bool Test;

        public bool IsVideo => MediaMime.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || Format == "video";

        public static Ad Parse(Dictionary<string, object> d)
        {
            if (d == null) return null;
            var a = new Ad
            {
                Id = MiniJson.Str(d, "id"),
                Token = MiniJson.Str(d, "token"),
                Format = MiniJson.Str(d, "format"),
                Headline = MiniJson.Str(d, "headline"),
                Body = MiniJson.Str(d, "body"),
                Cta = MiniJson.Str(d, "cta"),
                PosterUrl = MiniJson.Str(d, "poster"),
                Click = MiniJson.Str(d, "click"),
                Test = MiniJson.Bool(d, "test"),
                MinGapSec = (int)MiniJson.Num(d, "minGapSec"),
            };
            var about = MiniJson.Str(d, "about");
            if (about.StartsWith("https://")) a.About = about;
            a.AdvertiserName = MiniJson.Str(MiniJson.Obj(d, "advertiser"), "name");
            var media = MiniJson.Obj(d, "media");
            if (media != null)
            {
                a.MediaUrl = MiniJson.Str(media, "url");
                a.MediaMime = MiniJson.Str(media, "mime");
                a.MediaW = (int)MiniJson.Num(media, "w");
                a.MediaH = (int)MiniJson.Num(media, "h");
            }
            var size = MiniJson.Obj(d, "size");
            if (size != null) { a.SizeW = (int)MiniJson.Num(size, "w"); a.SizeH = (int)MiniJson.Num(size, "h"); }
            var v = MiniJson.Obj(d, "viewable");
            if (v != null) { a.ViewableArea = (float)MiniJson.Num(v, "area", 0.5); a.ViewableMs = (int)MiniJson.Num(v, "ms", 1000); }
            var r = MiniJson.Obj(d, "reward");
            if (r != null)
            {
                a.HasReward = true;
                a.RewardSeconds = Math.Max(1, (int)MiniJson.Num(r, "seconds", 5));
                a.RewardAmount = (int)MiniJson.Num(r, "amount", 1);
                a.RewardLabel = MiniJson.Str(r, "label");
            }
            if (a.Token.Length == 0 || a.Click.Length == 0) return null;
            if (!IsHttps(a.MediaUrl)) a.MediaUrl = "";
            if (!IsHttps(a.PosterUrl)) a.PosterUrl = "";
            return a;
        }

        public static bool IsHttps(string url) => !string.IsNullOrEmpty(url) && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The User-Agent every request sends. Unity's default one contains "libcurl" and is refused by the server.</summary>
    internal static class UserAgent
    {
        // Same list the server uses (apps/web/src/lib/network/signals.ts), so a device model can never trip it.
        static readonly Regex Banned = new Regex(
            @"curl|wget|python|scrapy|httpclient|go-http|java/|libwww|node-fetch|axios|undici|headless|phantom|selenium|puppeteer|playwright|lighthouse|bot\b|crawl|spider",
            RegexOptions.IgnoreCase);

        static string cached;

        public static string Value => cached ?? (cached = Build());

        static string Build()
        {
            string suffix = " QuearnSDK/" + QuearnAds.SdkVersion + " (Unity)";
            string agent;
            if (Platform.Current == "ios")
            {
                string os = "17_5";
                string model = "iPhone";
#if UNITY_IOS && !UNITY_EDITOR
                var m = Regex.Match(SystemInfo.operatingSystem ?? "", @"(\d+)(?:\.(\d+))?");
                if (m.Success) os = m.Groups[1].Value + "_" + (m.Groups[2].Success ? m.Groups[2].Value : "0");
                if ((SystemInfo.deviceModel ?? "").StartsWith("iPad", StringComparison.OrdinalIgnoreCase)) model = "iPad";
#endif
                string cpu = model == "iPad" ? "CPU OS " : "CPU iPhone OS ";
                agent = "Mozilla/5.0 (" + model + "; " + cpu + os + " like Mac OS X)";
            }
            else
            {
                string ver = "14";
                string device = "Pixel 8";
#if UNITY_ANDROID && !UNITY_EDITOR
                var m = Regex.Match(SystemInfo.operatingSystem ?? "", @"Android OS (\d+(?:\.\d+)?)");
                if (m.Success) ver = m.Groups[1].Value;
                string raw = Regex.Replace(SystemInfo.deviceModel ?? "", @"[^A-Za-z0-9 _\-]", "").Trim();
                device = raw.Length >= 2 && !Banned.IsMatch(raw) ? raw : "Android Device";
#endif
                agent = "Mozilla/5.0 (Linux; Android " + ver + "; " + device + ")";
            }
            return agent + suffix;
        }
    }

    /// <summary>The store platform the requests claim: android or ios (the Editor follows the build target).</summary>
    internal static class Platform
    {
        public static string Current
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorUserBuildSettings.activeBuildTarget == UnityEditor.BuildTarget.iOS ? "ios" : "android";
#elif UNITY_IOS
                return "ios";
#else
                return "android";
#endif
            }
        }

        public static string Bundle => Application.identifier;
    }

    internal static class Num
    {
        public static string I(int n) => n.ToString(CultureInfo.InvariantCulture);
    }
}
