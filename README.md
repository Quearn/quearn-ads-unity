<p align="center"><a href="https://quearn.com/advertise/publishers/"><img src="https://quearn.com/quearn-logo.png" width="180" alt="Quearn"></a></p>

<p align="center"><strong>Ads for your Unity game, from the Quearn publisher network.</strong></p>

# Quearn Ads for Unity

Banner, interstitial and rewarded ads from the Quearn publisher network. Android, iOS and WebGL. Unity 2021.3 or newer.

## Install

Window → Package Manager → **+** → **Add package from git URL…** → paste

```
https://github.com/Quearn/quearn-ads-unity.git#1.0.1
```

or add this line to `dependencies` in your project's `Packages/manifest.json`:

```json
"com.quearn.ads": "https://github.com/Quearn/quearn-ads-unity.git#1.0.1"
```

(Unity needs Git installed for this.) Without Git: download the source zip of the latest release from
https://github.com/Quearn/quearn-ads-unity/releases, unzip it somewhere permanent and choose **Add package from disk…**
(pick its `package.json`).

The demo script is under Package Manager → Quearn Ads → **Samples** → **Import**.

## Set up

1. Menu **Quearn → Ads Settings**, press *Create settings file*, paste your publisher id (`qpub-…`).
2. Make one ad unit per store platform in your publisher account (an app on both stores has two units).
3. Call the API:

```csharp
using Quearn.Ads;

QuearnAds.Initialize();   // or QuearnAds.Initialize("qpub-4821930475610283")
string unit = QuearnUnit.Select(android: "qpub-…/…", ios: "qpub-…/…", webgl: "qpub-…/…");

QuearnBanner.Show(unit, QuearnAdSize.Banner320x50, QuearnBannerPosition.Bottom);
QuearnBanner.Hide();
QuearnInterstitial.Show(unit, onClosed: () => NextLevel());
QuearnRewarded.Show(unit, onReward: r => AddCoins(r.Amount), onClosed: () => BackToMenu());

// async versions
var result = await QuearnRewarded.ShowAsync(unit);
if (result.Rewarded) AddCoins(result.Reward.Amount);
```

`onClosed` runs every time, with or without an ad, so the game never gets stuck. A reward is given only after
quearn.com confirms it (`onReward` runs once; `result.Rewarded` is true).

## Test ads

Test ads are used in the Editor and in Development Builds, never counted or paid, and are the only ads a property gets
before it is approved. Override with `QuearnAds.TestModeOverride = true/false`. In the Editor, `QuearnUnit.Select`
returns the Android id (the iOS id when the build target is iOS).

## Pausing your game

Full-screen ads set `Time.timeScale = 0` and `AudioListener.pause = true`, and put them back afterwards. To pause your own way,
assign both hooks:

```csharp
QuearnAds.BeforeAd = () => myGame.Pause();
QuearnAds.AfterAd  = () => myGame.Resume();
```

## Settings and privacy

- `QuearnAds.SetConsent(gdpr: true, tcf: "…", usp: "1YNN", storage: false, adsAllowed: true)`
- `QuearnAds.ChildDirected = true` for games made for children: no viewer id is kept or sent.
- Quearn ads are contextual: no cookies, no advertising ids. A random per-install viewer id is kept in PlayerPrefs
  unless storage is refused or the game is child-directed.
- `QuearnAds.ReduceMotion` (or the checkbox in the settings window) turns off ad animations. It never reads the
  device setting.

## Platforms

- **Android and iOS**: the package talks to quearn.com with UnityWebRequest and draws ads on a uGUI overlay canvas
  built in code (no prefabs). It sends its own User-Agent (`… QuearnSDK/1.0.1 (Unity)`). Pictures must be PNG or JPEG;
  other types are skipped.
- **WebGL**: calls `https://quearn.com/net/v1/games.js` (loaded for you) through `Plugins/WebGL/QuearnGames.jslib`.
  The page needs to be served from the domain of your web property.

## Limits

No-fill is not asked again for 30 s. Banners refresh at most every 60 s, only while shown. Two interstitials are at
least 60 s apart. Interstitials can be closed after 5 s. Rewarded ads ask "Leave without your reward?" on an early close.

Docs: https://quearn.com/advertise/publishers/integrations/unity/

## Licence

MIT. See [LICENSE.md](LICENSE.md).
