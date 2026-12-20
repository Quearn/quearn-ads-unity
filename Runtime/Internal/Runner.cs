using System;
using System.Collections;
using UnityEngine;

namespace Quearn.Ads.Internal
{
    /// <summary>A hidden object that runs the coroutines (requests, timers, refresh) and survives scene loads.</summary>
    internal sealed class Runner : MonoBehaviour
    {
        static Runner instance;

        public static Runner Ensure()
        {
            if (instance != null) return instance;
            var go = new GameObject("QuearnAds") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) DontDestroyOnLoad(go);
            instance = go.AddComponent<Runner>();
            return instance;
        }

        public static Coroutine Run(IEnumerator routine) => Ensure().StartCoroutine(routine);

        public static void Stop(Coroutine c)
        {
            if (c != null && instance != null) instance.StopCoroutine(c);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
