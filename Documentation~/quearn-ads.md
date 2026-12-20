# Quearn Ads for Unity: reference

## Classes (namespace `Quearn.Ads`)

| Call | What it does |
|---|---|
| `QuearnAds.Initialize(publisherId = null, testMode = null, reduceMotion = null)` | Starts the SDK. No id: uses the settings asset. Returns false for a bad id. |
| `QuearnAds.SetConsent(gdpr, tcf, usp, storage, adsAllowed)` | Passes your player's choices on. |
| `QuearnAds.TestModeOverride`, `ReduceMotion`, `ChildDirected` | Switches. |
| `QuearnAds.BeforeAd`, `AfterAd` | Your own pause and resume for full-screen ads. |
| `QuearnUnit.Select(android:, ios:, webgl:)` | The unit id for the platform the game runs on. |
| `QuearnBanner.Show(unit, size, position, onShown, onFailed)` / `ShowAsync` / `Hide()` | One banner, top or bottom. |
| `QuearnInterstitial.Show(unit, onClosed, onFailed)` / `ShowAsync` | Full-screen ad at a natural pause. |
| `QuearnRewarded.Show(unit, onReward, onClosed, onFailed)` / `ShowAsync` | Rewarded video. |

`ShowAsync` returns `Task<QuearnShowResult>` with `Shown`, `Rewarded`, `Reward` (`Amount`, `Label`, `Seconds`) and
`Reason`.

## Reasons

`no_fill` (nothing right now), `capped` (too soon after the last interstitial), `slow_down`, `network_error`,
`media_failed` (the picture could not be read), `not_initialized`, `unknown_unit`, `busy` (another full-screen ad is up),
`unit_paused`, `property_pending` (not approved yet: only test ads work), `wrong_app` (the bundle id does not match the
property), `wrong_format` (for example a rewarded unit used with `QuearnInterstitial`), `blocked`, `network_off`.

## Ownership check

Add your publisher line to the `app-ads.txt` file on your developer website (the one listed in your store page), then
press Verify in your publisher account. Games on WebGL verify through the website the game runs on.
