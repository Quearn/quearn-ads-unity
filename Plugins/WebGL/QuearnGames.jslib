// Quearn Ads for Unity (WebGL): hands ads to https://quearn.com/net/v1/games.js and reports back with SendMessage.
// Written in ES5 on purpose: Unity's build minifier does not read newer syntax in .jslib files.
mergeInto(LibraryManager.library, {
  QuearnGames_Init: function (publisherPtr, test, reduceMotion, goPtr) {
    var q = (window.__quearnUnity = window.__quearnUnity || { queue: [], loading: false, inited: false, consent: null });
    q.pub = UTF8ToString(publisherPtr);
    q.go = UTF8ToString(goPtr);
    q.test = !!test;
    q.rm = !!reduceMotion;
    q.send = function (method, msg) {
      try {
        if (typeof SendMessage === "function") SendMessage(q.go, method, msg);
        else if (typeof Module !== "undefined" && Module.SendMessage) Module.SendMessage(q.go, method, msg);
        else if (window.unityInstance) window.unityInstance.SendMessage(q.go, method, msg);
      } catch (e) {}
    };
    q.flush = function (ok) {
      var list = q.queue;
      q.queue = [];
      for (var i = 0; i < list.length; i++) list[i](ok && !!window.QuearnGames);
    };
    q.ready = function (cb) {
      if (window.QuearnGames) return cb(true);
      q.queue.push(cb);
      if (q.loading) return;
      q.loading = true;
      var existing = document.querySelector('script[src*="/net/v1/games.js"]');
      if (existing) {
        var tries = 0;
        var timer = setInterval(function () {
          tries++;
          if (window.QuearnGames || tries > 100) {
            clearInterval(timer);
            q.loading = false;
            q.flush(!!window.QuearnGames);
          }
        }, 100);
        return;
      }
      var s = document.createElement("script");
      s.src = "https://quearn.com/net/v1/games.js";
      s.async = true;
      s.onload = function () { q.loading = false; q.flush(true); };
      s.onerror = function () { q.loading = false; q.flush(false); };
      document.head.appendChild(s);
    };
    q.init = function () {
      if (q.inited || !window.QuearnGames) return;
      var opts = {
        publisher: q.pub,
        test: q.test,
        reduceMotion: q.rm,
        beforeAd: function () { q.send("OnPause", ""); },
        afterAd: function () { q.send("OnResume", ""); }
      };
      if (q.consent) opts.consent = q.consent;
      if (window.QuearnGames.init(opts)) q.inited = true;
    };
    q.ready(function (ok) { if (ok) q.init(); });
  },

  QuearnGames_SetConsent: function (jsonPtr) {
    var q = window.__quearnUnity;
    if (!q) return;
    try { q.consent = JSON.parse(UTF8ToString(jsonPtr)); } catch (e) { return; }
    if (q.inited && window.QuearnGames && window.QuearnGames.setConsent) window.QuearnGames.setConsent(q.consent);
  },

  QuearnGames_Show: function (kindPtr, unitPtr, id) {
    var q = window.__quearnUnity;
    if (!q) return;
    var kind = UTF8ToString(kindPtr);
    var unit = UTF8ToString(unitPtr);
    function done(res, fallback) {
      res = res || {};
      q.send("OnDone", JSON.stringify({ id: id, shown: !!res.shown, rewarded: !!res.rewarded, reason: res.reason || fallback || "" }));
    }
    q.ready(function (ok) {
      if (!ok) return done(null, "script_blocked");
      q.init();
      var opts = {
        unit: unit,
        onReward: function (r) {
          q.send("OnReward", JSON.stringify({ id: id, amount: (r && r.amount) | 0, label: (r && r.label) || "", seconds: (r && r.seconds) | 0 }));
        },
        onClose: function () {}
      };
      var p;
      try {
        p = kind === "rewarded" ? window.QuearnGames.showRewarded(opts) : window.QuearnGames.showInterstitial(opts);
      } catch (e) { return done(null, "internal_error"); }
      Promise.resolve(p).then(function (res) { done(res); }, function () { done(null, "internal_error"); });
    });
  },

  QuearnGames_ShowBanner: function (unitPtr, sizePtr, positionPtr, id) {
    var q = window.__quearnUnity;
    if (!q) return;
    var unit = UTF8ToString(unitPtr);
    var size = UTF8ToString(sizePtr);
    var position = UTF8ToString(positionPtr);
    function done(res, fallback) {
      res = res || {};
      q.send("OnDone", JSON.stringify({ id: id, shown: !!res.shown, rewarded: false, reason: res.reason || fallback || "" }));
    }
    q.ready(function (ok) {
      if (!ok) return done(null, "script_blocked");
      q.init();
      var p;
      try { p = window.QuearnGames.showBanner({ unit: unit, size: size, position: position }); }
      catch (e) { return done(null, "internal_error"); }
      Promise.resolve(p).then(function (res) { done(res); }, function () { done(null, "internal_error"); });
    });
  },

  QuearnGames_HideBanner: function () {
    try { if (window.QuearnGames) window.QuearnGames.hideBanner(); } catch (e) {}
  }
});
