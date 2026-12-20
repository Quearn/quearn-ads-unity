using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Quearn.Ads.Editor
{
    /// <summary>Quearn → Ads Settings: writes Assets/Resources/QuearnAdsSettings.asset.</summary>
    public sealed class QuearnAdsSettingsWindow : EditorWindow
    {
        const string AssetFolder = "Assets/Resources";
        const string AssetPath = AssetFolder + "/" + QuearnSettings.ResourceName + ".asset";
        static readonly Regex PublisherRe = new Regex(@"^qpub-\d{16}$");

        const string MarkPath = "Packages/com.quearn.ads/Editor/QuearnMark.png";
        QuearnSettings settings;
        SerializedObject so;
        Texture2D mark;

        [MenuItem("Quearn/Ads Settings")]
        public static void Open()
        {
            var w = GetWindow<QuearnAdsSettingsWindow>(true, "Quearn Ads Settings", true);
            w.minSize = new Vector2(380, 300);
            w.Show();
        }

        void OnEnable()
        {
            mark = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkPath);
            settings = AssetDatabase.LoadAssetAtPath<QuearnSettings>(AssetPath);
            if (settings != null) so = new SerializedObject(settings);
        }

        void OnGUI()
        {
            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (mark != null) GUILayout.Label(mark, GUILayout.Width(40), GUILayout.Height(40));
                var title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16, alignment = TextAnchor.MiddleLeft };
                EditorGUILayout.LabelField("Quearn Ads", title, GUILayout.Height(40));
            }
            EditorGUILayout.HelpBox("Your publisher id is in your publisher account under Settings. Ad unit ids are passed in code (QuearnUnit.Select).", MessageType.None);

            if (settings == null)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("No settings file yet.");
                if (GUILayout.Button("Create settings file", GUILayout.Height(28))) Create();
                return;
            }

            so.Update();
            var id = so.FindProperty("publisherId");
            EditorGUILayout.PropertyField(id, new GUIContent("Publisher id", "Looks like qpub-4821930475610283"));
            string trimmed = (id.stringValue ?? "").Trim();
            if (trimmed.Length > 0 && !PublisherRe.IsMatch(trimmed))
                EditorGUILayout.HelpBox("That does not look like a publisher id. It is \"qpub-\" followed by 16 digits.", MessageType.Warning);
            else if (trimmed.Length == 0)
                EditorGUILayout.HelpBox("Add your publisher id, or call QuearnAds.Initialize(\"qpub-…\") from code.", MessageType.Info);

            EditorGUILayout.PropertyField(so.FindProperty("testMode"), new GUIContent("Test mode", "Always ask for test ads. They are also used in the Editor and in Development Builds, and are never counted or paid."));
            EditorGUILayout.PropertyField(so.FindProperty("reduceMotion"), new GUIContent("Reduce motion", "No fade animations on ads. Quearn's own switch; it does not read the device setting."));
            EditorGUILayout.PropertyField(so.FindProperty("childDirected"), new GUIContent("Made for children", "No viewer id is kept or sent."));
            EditorGUILayout.PropertyField(so.FindProperty("interstitialGapSeconds"), new GUIContent("Interstitial gap (s)", "Least seconds between two interstitials. 60 or more."));
            if (so.FindProperty("interstitialGapSeconds").intValue < 60) so.FindProperty("interstitialGapSeconds").intValue = 60;

            if (so.ApplyModifiedProperties())
            {
                id.stringValue = trimmed;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(settings);
            }

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Open publisher account")) Application.OpenURL("https://quearn.com/advertise/publishers/");
                if (GUILayout.Button("Setup guide")) Application.OpenURL("https://quearn.com/advertise/publishers/integrations/unity/");
            }
            EditorGUILayout.Space(4);
            if (GUILayout.Button("Save")) AssetDatabase.SaveAssets();
        }

        void Create()
        {
            if (!Directory.Exists(AssetFolder)) Directory.CreateDirectory(AssetFolder);
            var s = ScriptableObject.CreateInstance<QuearnSettings>();
            AssetDatabase.CreateAsset(s, AssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            settings = s;
            so = new SerializedObject(settings);
            EditorGUIUtility.PingObject(settings);
        }
    }
}
