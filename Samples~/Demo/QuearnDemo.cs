using Quearn.Ads;
using UnityEngine;

// Drop this on any GameObject. It draws three buttons with OnGUI, so the scene needs nothing else.
// Replace the ids with yours (publisher account → Ad units). In the Editor and in Development Builds you get test ads.
public sealed class QuearnDemo : MonoBehaviour
{
    [SerializeField] string publisherId = "qpub-4821930475610283";
    [SerializeField] string androidUnit = "qpub-4821930475610283/1938475602";
    [SerializeField] string iosUnit = "";
    [SerializeField] string webglUnit = "";

    int coins;
    string status = "";

    string Unit => QuearnUnit.Select(android: androidUnit, ios: iosUnit, webgl: webglUnit);

    void Start()
    {
        QuearnAds.Initialize(publisherId);
    }

    void OnGUI()
    {
        GUI.matrix = Matrix4x4.Scale(Vector3.one * Mathf.Max(1f, Screen.dpi / 160f));
        GUILayout.BeginArea(new Rect(20, 20, 300, 400));
        GUILayout.Label("Coins: " + coins + "   " + status);
        if (GUILayout.Button("Show banner", GUILayout.Height(40))) QuearnBanner.Show(Unit, QuearnAdSize.Banner320x50, QuearnBannerPosition.Bottom, onFailed: r => status = "banner: " + r);
        if (GUILayout.Button("Hide banner", GUILayout.Height(40))) QuearnBanner.Hide();
        if (GUILayout.Button("Interstitial", GUILayout.Height(40))) QuearnInterstitial.Show(Unit, onClosed: () => status = "interstitial closed", onFailed: r => status = "interstitial: " + r);
        if (GUILayout.Button("Rewarded (+10 coins)", GUILayout.Height(40)))
            QuearnRewarded.Show(Unit, onReward: r => coins += 10, onClosed: () => status = "rewarded closed", onFailed: r => status = "rewarded: " + r);
        GUILayout.EndArea();
    }
}
