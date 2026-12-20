using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Quearn.Ads.Internal
{
    /// <summary>Keeps a rect on the screen's safe area (notches, rounded corners) and follows rotation.</summary>
    internal sealed class SafeAreaFitter : MonoBehaviour
    {
        Rect last = new Rect(-1, -1, -1, -1);
        int w, h;

        void Update()
        {
            var sa = Screen.safeArea;
            if (sa == last && w == Screen.width && h == Screen.height) return;
            last = sa; w = Screen.width; h = Screen.height;
            if (w <= 0 || h <= 0) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
            rt.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }

    /// <summary>Builds the overlay in code (no prefabs): one canvas per ad, sized in dp.</summary>
    internal static class Ui
    {
        public static readonly Color Ink = new Color(0.07f, 0.08f, 0.1f, 1f);
        public static readonly Color Paper = new Color(0.97f, 0.97f, 0.98f, 1f);
        public static readonly Color Accent = new Color(0.106f, 0.424f, 0.702f, 1f);
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.62f);

        static Font font;

        public static Font DefaultFont
        {
            get
            {
                if (font != null) return font;
#if UNITY_2022_2_OR_NEWER
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
                return font;
            }
        }

        public static float DpScale()
        {
            float dpi = Screen.dpi;
            if (dpi <= 0f) dpi = 160f;
            return Mathf.Clamp(dpi / 160f, 1f, 4f);
        }

        public static GameObject NewCanvas(string name, int order, out RectTransform full, out RectTransform safe, out CanvasGroup group)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.hideFlags = HideFlags.DontSave;
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = DpScale();
            group = go.GetComponent<CanvasGroup>();
            full = (RectTransform)go.transform;
            safe = Child(full, "Safe");
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            return go;
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("QuearnEventSystem", typeof(EventSystem));
            go.hideFlags = HideFlags.DontSave;
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
            // Projects on the new Input System need its UI module; the classic one throws there.
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var newModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newModule != null) { go.AddComponent(newModule); return; }
#endif
            go.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Image Box(Transform parent, string name, Color color, bool raycast)
        {
            var rt = Child(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static RawImage Picture(Transform parent, string name, bool raycast)
        {
            var rt = Child(parent, name);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.color = Color.white;
            raw.raycastTarget = raycast;
            return raw;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor anchor, FontStyle style = FontStyle.Normal)
        {
            var rt = Child(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = text ?? "";
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A flat button with a label. The label is returned through <paramref name="label"/>.</summary>
        public static Button MakeButton(Transform parent, string name, string text, int size, Color bg, Color fg, UnityAction onClick, out Text label)
        {
            var img = Box(parent, name, bg, true);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            label = Label(img.transform, "Text", text, size, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform);
            return btn;
        }

        /// <summary>A transparent button laid over a picture, so a tap anywhere on it counts as a click.</summary>
        public static Button Hit(Transform parent, string name, UnityAction onClick)
        {
            var img = Box(parent, name, new Color(0, 0, 0, 0), true);
            Stretch(img.rectTransform);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            return btn;
        }

        /// <summary>The small "Ad" label every ad carries.</summary>
        public static void AdLabel(Transform parent)
        {
            var pill = Box(parent, "AdLabel", new Color(0f, 0f, 0f, 0.55f), false);
            var rt = pill.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(24, 13);
            rt.anchoredPosition = new Vector2(2, -2);
            var t = Label(rt, "Text", "Ad", 9, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
        }

        /// <summary>The "Ads by Quearn" link; <paramref name="onClick"/> opens the about page.</summary>
        public static void AboutLink(Transform parent, UnityAction onClick, Vector2 anchor, Vector2 pivot, Vector2 offset, int fontSize, float width, float height)
        {
            var btn = MakeButton(parent, "About", "Ads by Quearn", fontSize, new Color(0f, 0f, 0f, 0.55f), Color.white, onClick, out var label);
            label.fontStyle = FontStyle.Normal;
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = offset;
        }

        /// <summary>Fades a canvas in over 0.2 s, or shows it at once when Reduce motion is on.</summary>
        public static IEnumerator FadeIn(CanvasGroup g)
        {
            if (QuearnAds.ReduceMotion)
            {
                g.alpha = 1f;
                yield break;
            }
            float t = 0f;
            g.alpha = 0f;
            while (t < 0.2f)
            {
                t += Time.unscaledDeltaTime;
                if (g == null) yield break;
                g.alpha = Mathf.Clamp01(t / 0.2f);
                yield return null;
            }
            if (g != null) g.alpha = 1f;
        }

        public static void Destroy(GameObject go)
        {
            if (go != null) UnityEngine.Object.Destroy(go);
        }
    }
}
