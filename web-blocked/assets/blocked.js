/* Reads ?site=<domain>&deep_reset=1 safely using textContent only (zero innerHTML). */
(function () {
  "use strict";

  var params = new URLSearchParams(window.location.search);
  var rawSite = (params.get("site") || "unknown").trim();
  var site = rawSite.slice(0, 128) || "unknown";
  var deepReset = params.get("deep_reset") !== "0";

  var statusEl = document.getElementById("blocked-status");
  if (statusEl) {
    statusEl.textContent = deepReset
      ? "Blocked: " + site + " \u2014 Deep Focus Timer reset to 00:00"
      : "Blocked: " + site;
  }

  var roasts = [
    "Spandan is watching your Deep Focus timer burn to 00:00...",
    "Nice try. Spandan wrote this bolt to stay locked.",
    "Go back to studying before Spandan resets your streak again."
  ];

  var roastEl = document.getElementById("roast-message");
  var index = 0;

  if (roastEl) {
    roastEl.textContent = roasts[0];
    window.setInterval(function () {
      index = (index + 1) % roasts.length;
      roastEl.textContent = roasts[index];
    }, 4000);
  }
})();
