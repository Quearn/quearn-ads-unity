#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Quearn.Ads.Internal
{
    /// <summary>WebGL builds hand ads to https://quearn.com/net/v1/games.js through Plugins/WebGL/QuearnGames.jslib.</summary>
    internal sealed class WebGLBridge : MonoBehaviour
    {
        const string ObjectName = "QuearnWebGLBridge";

        [DllImport("__Internal")] static extern void QuearnGames_Init(string publisher, int test, int reduceMotion, string gameObjectName);
        [DllImport("__Internal")] static extern void QuearnGames_SetConsent(string json);
        [DllImport("__Internal")] static extern void QuearnGames_Show(string kind, string unit, int requestId);
        [DllImport("__Internal")] static extern void QuearnGames_ShowBanner(string unit, string size, string position, int requestId);
        [DllImport("__Internal")] static extern void QuearnGames_HideBanner();

        sealed class Pending
        {
            public Action<QuearnReward> OnReward;
            public Action<QuearnShowResult> Done;
            public QuearnReward Reward;
            public bool GotReward;
        }

        static WebGLBridge instance;
        static int nextId;
        static readonly Dictionary<int, Pending> Waiting = new Dictionary<int, Pending>();

        static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            instance = go.AddComponent<WebGLBridge>();
        }

        public static void Init(string publisher, bool test, bool reduceMotion)
        {
            Ensure();
            QuearnGames_Init(publisher, test ? 1 : 0, reduceMotion ? 1 : 0, ObjectName);
        }

        public static void SetConsent(Consent c)
        {
            var sb = new StringBuilder("{");
            sb.Append("\"ads\":").Append(c.AdsAllowed ? "true" : "false");
            if (c.Gdpr.HasValue) sb.Append(",\"gdpr\":").Append(c.Gdpr.Value ? "true" : "false");
            if (!string.IsNullOrEmpty(c.Tcf)) sb.Append(",\"tcf\":\"").Append(MiniJson.Esc(c.Tcf)).Append('"');
            if (!string.IsNullOrEmpty(c.Usp)) sb.Append(",\"usp\":\"").Append(MiniJson.Esc(c.Usp)).Append('"');
            if (c.Storage.HasValue) sb.Append(",\"storage\":").Append(c.Storage.Value ? "true" : "false");
            sb.Append('}');
            QuearnGames_SetConsent(sb.ToString());
        }

        public static void Show(string kind, string unit, Action<QuearnReward> onReward, Action<QuearnShowResult> done)
        {
            if (!QuearnAds.EnsureInitialized()) { done?.Invoke(new QuearnShowResult { Reason = "not_initialized" }); return; }
            Ensure();
            int id = ++nextId;
            Waiting[id] = new Pending { OnReward = onReward, Done = done };
            QuearnGames_Show(kind, unit, id);
        }

        public static void ShowBanner(string unit, string size, QuearnBannerPosition position, Action<QuearnShowResult> done)
        {
            if (!QuearnAds.EnsureInitialized()) { done?.Invoke(new QuearnShowResult { Reason = "not_initialized" }); return; }
            Ensure();
            int id = ++nextId;
            Waiting[id] = new Pending { Done = done };
            QuearnGames_ShowBanner(unit, size, position == QuearnBannerPosition.Top ? "top" : "bottom", id);
        }

        public static void HideBanner()
        {
            if (instance != null) QuearnGames_HideBanner();
        }

        // Called from the .jslib through SendMessage.
        public void OnReward(string json)
        {
            var d = MiniJson.ParseObject(json);
            if (d == null || !Waiting.TryGetValue((int)MiniJson.Num(d, "id"), out var p)) return;
            p.Reward = new QuearnReward((int)MiniJson.Num(d, "amount"), MiniJson.Str(d, "label"), (int)MiniJson.Num(d, "seconds"));
            p.GotReward = true;
            try { p.OnReward?.Invoke(p.Reward); } catch (Exception e) { Debug.LogException(e); }
        }

        public void OnDone(string json)
        {
            var d = MiniJson.ParseObject(json);
            if (d == null) return;
            int id = (int)MiniJson.Num(d, "id");
            if (!Waiting.TryGetValue(id, out var p)) return;
            Waiting.Remove(id);
            var r = new QuearnShowResult
            {
                Shown = MiniJson.Bool(d, "shown"),
                Rewarded = MiniJson.Bool(d, "rewarded") && p.GotReward,
                Reward = p.Reward,
                Reason = MiniJson.Str(d, "reason"),
            };
            try { p.Done?.Invoke(r); } catch (Exception e) { Debug.LogException(e); }
        }

        public void OnPause(string _) { QuearnAds.BeginFullScreen(); }
        public void OnResume(string _) { QuearnAds.EndFullScreen(); }
    }
}
#endif
